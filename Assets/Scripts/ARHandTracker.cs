// ARHandTracker.cs
// AR Foundation camera -> MediaPipe HandLandmarker -> pose detection -> cube on pinch.
//
// SETUP (in your AR scene):
//  1. Put this script on any GameObject.
//  2. Needs: XR Origin with AR Camera (ARCameraManager + ARCameraBackground),
//     ARRaycastManager (on the XR Origin), AROcclusionManager (on the AR Camera).
//  3. Put hand_landmarker.task in Assets/StreamingAssets/.
//  4. Do NOT also run the MediaPipe sample runner / HandDataProcessor in this scene.
//
// DEPTH:
//  - ARCore devices with depth support: uses an AR depth raycast at the fingertips.
//  - Otherwise (iOS, or no depth): estimates distance from palm size using the
//    AR camera's real field of view.

using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;
using Mediapipe.Tasks.Vision.HandLandmarker;

public class ARHandTracker : MonoBehaviour
{
    public enum HandPose { None, Fist, OpenPalm, Point, Pinch, Other }

    // ---------- Inspector ----------

    [Header("AR Foundation (auto-found if left empty)")]
    public Camera arCamera;
    public ARCameraBackground cameraBackground;
    public ARRaycastManager raycastManager;
    public AROcclusionManager occlusionManager;

    [Header("MediaPipe")]
    public string modelFileName = "hand_landmarker.task";
    [Tooltip("Long side (pixels) of the image sent to MediaPipe.")]
    public int processLongSide = 640;
    public float maxDetectionsPerSecond = 30f;
    [Tooltip("MediaPipe assumes a mirrored selfie image. The back camera is not mirrored, so keep this ON.")]
    public bool swapHandedness = true;
    public int framesToConfirm = 2;

    [Header("Depth")]
    public bool useArDepth = true;
    public float minDepth = 0.2f;
    public float maxDepth = 3f;
    [Tooltip("Wrist to middle-finger base, in meters. Used when AR depth is unavailable.")]
    public float realPalmSizeMeters = 0.09f;
    public float palmDepthScale = 1f;
    public float fallbackDepth = 0.6f;

    [Header("Cube spawning")]
    public GameObject cubePrefab;            // optional
    public float cubeSize = 0.06f;
    public float spawnCooldown = 0.3f;
    public float cubeLifetime = 0f;          // 0 = never destroy

    [Header("UI (all optional)")]
    public TMP_Text leftHandText;
    public TMP_Text rightHandText;
    public TMP_Text statusText;
    public UnityEngine.UI.RawImage debugPreview;   // shows what MediaPipe sees

    // ---------- Internals ----------

    private struct HandRaw
    {
        public bool present;
        public HandPose pose;
        public Vector2 thumbTip, indexTip, pinchMid;   // normalized, y = 0 at top
        public float palmFrac;                          // palm length / image height
    }

    private class HandState
    {
        public bool present;
        public HandPose pose = HandPose.None;
        public HandPose candidate = HandPose.None;
        public int candidateCount;
        public float smoothPalm;
        public float lastSpawn = -10f;
        public string lastDepthInfo = "-";
    }

    private HandLandmarker landmarker;
    private RenderTexture rt;
    private Texture2D tex;
    private int lastScreenW, lastScreenH;

    private volatile bool busy;
    private float nextCaptureTime;
    private int lastTimestamp = -1;
    private readonly System.Diagnostics.Stopwatch stopwatch = System.Diagnostics.Stopwatch.StartNew();

    private readonly object dataLock = new object();
    private HandRaw[] latest = new HandRaw[2];
    private int resultId;
    private int lastProcessedId;

    // slot 0 = Left, slot 1 = Right
    private readonly HandState[] states = { new HandState(), new HandState() };
    private readonly List<ARRaycastHit> hits = new List<ARRaycastHit>();

    // ---------- Startup ----------

    private IEnumerator Start()
    {
        if (arCamera == null) arCamera = Camera.main;
        if (cameraBackground == null && arCamera != null)
            cameraBackground = arCamera.GetComponent<ARCameraBackground>();
        if (raycastManager == null)
            raycastManager = FindFirstObjectByType<ARRaycastManager>();
        if (occlusionManager == null && arCamera != null)
            occlusionManager = arCamera.GetComponent<AROcclusionManager>();

        if (occlusionManager != null && useArDepth)
            occlusionManager.requestedEnvironmentDepthMode = EnvironmentDepthMode.Fastest;

        SetStatus("Loading hand model...");

        byte[] modelBytes = null;
        string path = Path.Combine(Application.streamingAssetsPath, modelFileName);

        if (path.Contains("://"))   // Android: file lives inside the APK
        {
            using (var req = UnityWebRequest.Get(path))
            {
                yield return req.SendWebRequest();
                if (req.result != UnityWebRequest.Result.Success)
                {
                    SetStatus("Model load failed: " + req.error);
                    yield break;
                }
                modelBytes = req.downloadHandler.data;
            }
        }
        else
        {
            if (!File.Exists(path))
            {
                SetStatus("Model not found: " + path);
                yield break;
            }
            modelBytes = File.ReadAllBytes(path);
        }

        bool ok = true;
        try { CreateLandmarker(modelBytes); }
        catch (Exception e) { Debug.LogException(e); ok = false; }

        if (!ok)
        {
            SetStatus("Could not create HandLandmarker (see Console)");
            yield break;
        }

        SetStatus("Ready");
    }

    private void CreateLandmarker(byte[] modelBytes)
    {
        var options = new HandLandmarkerOptions(
            baseOptions: new Mediapipe.Tasks.Core.BaseOptions(
                Mediapipe.Tasks.Core.BaseOptions.Delegate.CPU,
                modelAssetBuffer: modelBytes),
            runningMode: Mediapipe.Tasks.Vision.Core.RunningMode.VIDEO,
            numHands: 2);

        landmarker = HandLandmarker.CreateFromOptions(options);
    }

    // ---------- Main loop ----------

    private void Update()
    {
        if (landmarker == null) return;

        TryCaptureAndDetect();

        HandRaw[] snap;
        int id;
        lock (dataLock)
        {
            snap = latest;
            id = resultId;
        }

        if (id != lastProcessedId)
        {
            lastProcessedId = id;
            ProcessHands(snap);
        }

        UpdateTexts();
    }

    // Grab the camera image exactly as shown on screen (already rotated and cropped),
    // then run MediaPipe on a worker thread so the AR view stays smooth.
    private void TryCaptureAndDetect()
    {
        if (busy) return;
        if (Time.unscaledTime < nextCaptureTime) return;
        if (cameraBackground == null || cameraBackground.material == null) return;

        EnsureBuffers();

        Graphics.Blit(null, rt, cameraBackground.material);

        var previous = RenderTexture.active;
        RenderTexture.active = rt;
        tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0, false);
        tex.Apply(false);
        RenderTexture.active = previous;

        if (debugPreview != null) debugPreview.texture = tex;

        nextCaptureTime = Time.unscaledTime + 1f / Mathf.Max(1f, maxDetectionsPerSecond);

        int ts = (int)stopwatch.ElapsedMilliseconds;
        if (ts <= lastTimestamp) ts = lastTimestamp + 1;   // must always increase
        lastTimestamp = ts;

        float aspect = (float)tex.width / tex.height;
        var image = new Mediapipe.Image(tex);

        busy = true;
        Task.Run(() => DetectWorker(image, ts, aspect));
    }

    private void EnsureBuffers()
    {
        int sw = Screen.width, sh = Screen.height;
        if (rt != null && sw == lastScreenW && sh == lastScreenH) return;

        lastScreenW = sw;
        lastScreenH = sh;

        int w, h;
        if (sh >= sw)
        {
            h = processLongSide;
            w = Mathf.RoundToInt(processLongSide * (float)sw / sh);
        }
        else
        {
            w = processLongSide;
            h = Mathf.RoundToInt(processLongSide * (float)sh / sw);
        }
        w = Mathf.Max(64, w & ~1);
        h = Mathf.Max(64, h & ~1);

        if (tex != null) Destroy(tex);
        if (rt != null) { rt.Release(); Destroy(rt); }

        rt = new RenderTexture(w, h, 0, RenderTextureFormat.ARGB32);
        tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
    }

    // ---------- Worker thread (NO Unity API here, except logging) ----------

    private void DetectWorker(Mediapipe.Image image, int timestampMs, float aspect)
    {
        try
        {
            var result = landmarker.DetectForVideo(image, timestampMs);
            ParseResult(result, aspect);
        }
        catch (Exception e)
        {
            Debug.LogException(e);
        }
        finally
        {
            image.Dispose();
            busy = false;
        }
    }

    private void ParseResult(HandLandmarkerResult result, float aspect)
    {
        var temp = new HandRaw[2];
        int count = result.handLandmarks == null ? 0 : result.handLandmarks.Count;

        for (int i = 0; i < count && i < 2; i++)
        {
            var lms = result.handLandmarks[i].landmarks;
            if (lms == null || lms.Count < 21) continue;

            var p = new Vector3[21];
            for (int j = 0; j < 21; j++)
                p[j] = new Vector3(lms[j].x, lms[j].y, lms[j].z);

            var raw = new HandRaw
            {
                present = true,
                pose = Classify(p),
                thumbTip = new Vector2(p[4].x, p[4].y),
                indexTip = new Vector2(p[8].x, p[8].y),
                pinchMid = new Vector2((p[4].x + p[8].x) * 0.5f, (p[4].y + p[8].y) * 0.5f),
                palmFrac = new Vector2((p[0].x - p[9].x) * aspect, p[0].y - p[9].y).magnitude
            };

            temp[SlotFor(result, i)] = raw;
        }

        lock (dataLock)
        {
            latest = temp;
            resultId++;
        }
    }

    // Use the Left/Right label so each hand keeps its own state even if MediaPipe reorders them.
    private int SlotFor(HandLandmarkerResult result, int i)
    {
        string label = null;
        if (result.handedness != null && result.handedness.Count > i &&
            result.handedness[i].categories != null && result.handedness[i].categories.Count > 0)
        {
            label = result.handedness[i].categories[0].categoryName;
        }

        if (label == null) return i;

        bool isLeft = label == "Left";
        if (swapHandedness) isLeft = !isLeft;
        return isLeft ? 0 : 1;
    }

    // ---------- Pose detection ----------

    private static bool FingerExtended(Vector3[] p, int tip, int joint)
    {
        return Vector3.Distance(p[0], p[tip]) > Vector3.Distance(p[0], p[joint]) * 1.1f;
    }

    private static HandPose Classify(Vector3[] p)
    {
        bool index = FingerExtended(p, 8, 6);
        bool middle = FingerExtended(p, 12, 10);
        bool ring = FingerExtended(p, 16, 14);
        bool pinky = FingerExtended(p, 20, 18);

        float palmSize = Vector3.Distance(p[0], p[9]);
        bool pinching = Vector3.Distance(p[4], p[8]) < palmSize * 0.3f;

        if (pinching) return HandPose.Pinch;
        if (index && middle && ring && pinky) return HandPose.OpenPalm;
        if (!index && !middle && !ring && !pinky) return HandPose.Fist;
        if (index && !middle && !ring && !pinky) return HandPose.Point;
        return HandPose.Other;
    }

    private HandPose Debounce(HandPose raw, HandState st)
    {
        if (raw == st.pose)
        {
            st.candidate = raw;
            st.candidateCount = 0;
            return st.pose;
        }

        if (raw == st.candidate) st.candidateCount++;
        else { st.candidate = raw; st.candidateCount = 1; }

        if (st.candidateCount >= framesToConfirm)
        {
            st.candidateCount = 0;
            return raw;
        }
        return st.pose;
    }

    // ---------- Main thread: react to new results ----------

    private void ProcessHands(HandRaw[] snap)
    {
        for (int s = 0; s < 2; s++)
        {
            var st = states[s];
            var raw = snap[s];
            HandPose previous = st.pose;

            st.present = raw.present;

            if (!raw.present)
            {
                st.pose = HandPose.None;
                st.candidate = HandPose.None;
                st.candidateCount = 0;
                st.smoothPalm = 0f;
                continue;
            }

            st.smoothPalm = st.smoothPalm <= 0f
                ? raw.palmFrac
                : Mathf.Lerp(st.smoothPalm, raw.palmFrac, 0.4f);

            st.pose = Debounce(raw.pose, st);

            // Spawn once, on the moment a pinch begins
            if (st.pose == HandPose.Pinch && previous != HandPose.Pinch &&
                Time.time - st.lastSpawn > spawnCooldown)
            {
                SpawnCubeFor(st, raw);
                st.lastSpawn = Time.time;
            }
        }
    }

    // ---------- Depth + spawning ----------

    private Vector2 ToScreen(Vector2 normalized)
    {
        // MediaPipe y is top-down, Unity screen y is bottom-up
        return new Vector2(normalized.x * Screen.width, (1f - normalized.y) * Screen.height);
    }

    private bool TryArDepth(HandRaw raw, out float distance)
    {
        distance = 0f;
        if (!useArDepth || raycastManager == null || arCamera == null) return false;

        // Sample the pinch point and both fingertips and keep the closest hit,
        // because the pinch point itself may show the background behind your fingers.
        Vector2[] samples =
        {
            ToScreen(raw.pinchMid),
            ToScreen(raw.thumbTip),
            ToScreen(raw.indexTip)
        };

        float best = float.MaxValue;
        bool any = false;

        foreach (var s in samples)
        {
            hits.Clear();
            if (raycastManager.Raycast(s, hits, TrackableType.Depth) && hits.Count > 0)
            {
                float d = Vector3.Distance(arCamera.transform.position, hits[0].pose.position);
                if (d < best) { best = d; any = true; }
            }
        }

        if (!any) return false;

        distance = Mathf.Clamp(best, minDepth, maxDepth);
        return true;
    }

    // Distance along the camera's forward axis, from how big the palm looks.
    private float EstimateZ(float palmFrac)
    {
        if (palmFrac < 0.005f || arCamera == null) return fallbackDepth;

        // projectionMatrix.m11 = 1 / tan(verticalFov / 2), set by AR Foundation to match the real camera
        float z = realPalmSizeMeters * arCamera.projectionMatrix.m11 / (2f * palmFrac);
        return Mathf.Clamp(z * palmDepthScale, minDepth, maxDepth);
    }

    private void SpawnCubeFor(HandState st, HandRaw raw)
    {
        if (arCamera == null) return;

        Vector2 pinchScreen = ToScreen(raw.pinchMid);
        Vector3 pos;

        if (TryArDepth(raw, out float dist))
        {
            pos = arCamera.ScreenPointToRay(pinchScreen).GetPoint(dist);
            st.lastDepthInfo = $"AR depth {dist:F2} m";
        }
        else
        {
            float z = EstimateZ(st.smoothPalm);
            pos = arCamera.ScreenToWorldPoint(new Vector3(pinchScreen.x, pinchScreen.y, z));
            st.lastDepthInfo = $"palm size {z:F2} m";
        }

        GameObject cube = cubePrefab != null
            ? Instantiate(cubePrefab, pos, Quaternion.identity)
            : GameObject.CreatePrimitive(PrimitiveType.Cube);

        cube.transform.position = pos;
        cube.transform.localScale = Vector3.one * cubeSize;

        if (cubeLifetime > 0f) Destroy(cube, cubeLifetime);
    }

    // ---------- UI ----------

    private void SetStatus(string message)
    {
        Debug.Log("[ARHandTracker] " + message);
        if (statusText != null) statusText.text = message;
    }

    private void UpdateTexts()
    {
        UpdateHandText(leftHandText, "Left", states[0]);
        UpdateHandText(rightHandText, "Right", states[1]);
    }

    private static void UpdateHandText(TMP_Text label, string name, HandState st)
    {
        if (label == null) return;

        label.text = st.present
            ? $"{name} hand\nPose: {st.pose}\nLast cube: {st.lastDepthInfo}"
            : $"{name} hand: not detected";
    }

    // ---------- Cleanup ----------

    private void OnDestroy()
    {
        var timer = System.Diagnostics.Stopwatch.StartNew();
        while (busy && timer.ElapsedMilliseconds < 1000)
            System.Threading.Thread.Sleep(5);

        if (!busy && landmarker != null) landmarker.Close();

        if (tex != null) Destroy(tex);
        if (rt != null) { rt.Release(); Destroy(rt); }
    }
}