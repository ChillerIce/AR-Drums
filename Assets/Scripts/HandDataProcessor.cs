using UnityEngine;
using TMPro;
using Mediapipe.Unity.Sample.HandLandmarkDetection;
using Mediapipe.Tasks.Vision.HandLandmarker;
using System.Collections;

public class HandDataProcessor : MonoBehaviour
{
    public enum HandPose { None, Fist, OpenPalm, Point, Pinch, Other }

    [Header("UI")]
    public TMP_Text hand0Text;
    public TMP_Text hand1Text;

    [Header("Pose settings")]
    public int framesToConfirm = 3;

    [Header("Cube spawning")]
    public Camera targetCamera;              // leave empty to use Camera.main
    public GameObject cubePrefab;            // optional, a primitive cube is used if empty
    public float spawnDistance = 1.0f;       // meters in front of the camera
    public float cubeSize = 0.08f;
    public bool mirrorX = true;              // flip if cubes appear on the wrong side
    public bool flipY = true;                // flip if cubes appear upside down
    public float spawnCooldown = 0.25f;

    [Header("Depth")]
    public float imageAspect = 1.777f;        // camera image width / height
    public float cameraVerticalFov = 45f;     // vertical FOV of the real camera
    public float realPalmSizeMeters = 0.09f;  // wrist to middle finger base
    public float depthScale = 1f;             // calibration multiplier
    public float minDepth = 0.2f;
    public float maxDepth = 3f;

    private float palm0, palm1;               // written on MediaPipe thread
    private float smoothPalm0, smoothPalm1;   // main thread only

    // Written on the MediaPipe thread, read on the main thread
    private Vector3 wrist0, wrist1;
    private Vector2 pinch0, pinch1;          // normalized (0-1) pinch point
    private string label0 = "?", label1 = "?";
    private HandPose rawPose0, rawPose1;
    private volatile bool hasHand0, hasHand1;

    // Main thread only
    private HandPose pose0 = HandPose.None, pose1 = HandPose.None;
    private HandPose cand0 = HandPose.None, cand1 = HandPose.None;
    private int count0, count1;
    private float lastSpawn0, lastSpawn1;

    void OnEnable()
    {
        StartCoroutine(Register());
    }

    IEnumerator Register()
    {
        yield return null;

        if (HandLandmarkerRunner.Instance != null)
        {
            HandLandmarkerRunner.Instance.OnResult += ProcessHandData;
        }
    }

    void OnDisable()
    {
        if (HandLandmarkerRunner.Instance != null)
        {
            HandLandmarkerRunner.Instance.OnResult -= ProcessHandData;
        }
    }

    // MediaPipe thread - NO Unity API calls here (plain math is fine)
    private void ProcessHandData(HandLandmarkerResult result)
    {
        int count = result.handLandmarks == null ? 0 : result.handLandmarks.Count;

        if (count > 0)
        {
            var pts = ToPoints(result.handLandmarks[0].landmarks);
            wrist0 = pts[0];
            rawPose0 = Classify(pts);
            pinch0 = PinchPoint(pts);
            label0 = GetLabel(result, 0);
            palm0 = PalmSize(pts, imageAspect);
        }
        hasHand0 = count > 0;

        if (count > 1)
        {
            var pts = ToPoints(result.handLandmarks[1].landmarks);
            wrist1 = pts[0];
            rawPose1 = Classify(pts);
            pinch1 = PinchPoint(pts);
            label1 = GetLabel(result, 1);
            palm1 = PalmSize(pts, imageAspect);
        }
        hasHand1 = count > 1;
    }

    // Palm size as a fraction of image height (landmarks 0 and 9)
    private static float PalmSize(Vector3[] p, float aspect)
    {
        float dx = (p[0].x - p[9].x) * aspect;
        float dy = p[0].y - p[9].y;
        return Mathf.Sqrt(dx * dx + dy * dy);
    }

    private float EstimateDepth(float palmSize)
    {
        if (palmSize < 0.001f) return spawnDistance;

        float fov = cameraVerticalFov * Mathf.Deg2Rad;
        float d = realPalmSizeMeters / (2f * Mathf.Tan(fov * 0.5f) * palmSize);
        return Mathf.Clamp(d * depthScale, minDepth, maxDepth);
    }

    private static Vector3[] ToPoints(System.Collections.Generic.IList<Mediapipe.Tasks.Components.Containers.NormalizedLandmark> lms)
    {
        var pts = new Vector3[lms.Count];
        for (int i = 0; i < lms.Count; i++)
            pts[i] = new Vector3(lms[i].x, lms[i].y, lms[i].z);
        return pts;
    }

    // Midpoint between thumb tip (4) and index fingertip (8)
    private static Vector2 PinchPoint(Vector3[] p)
    {
        return new Vector2((p[4].x + p[8].x) * 0.5f, (p[4].y + p[8].y) * 0.5f);
    }

    private string GetLabel(HandLandmarkerResult result, int i)
    {
        if (result.handedness != null && result.handedness.Count > i
            && result.handedness[i].categories.Count > 0)
        {
            return result.handedness[i].categories[0].categoryName;
        }
        return "?";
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

    private static HandPose Debounce(HandPose raw, HandPose current,
                                     ref HandPose candidate, ref int counter, int needed)
    {
        if (raw == current)
        {
            candidate = raw;
            counter = 0;
            return current;
        }

        if (raw == candidate) counter++;
        else { candidate = raw; counter = 1; }

        if (counter >= needed)
        {
            counter = 0;
            return raw;
        }
        return current;
    }

    // ---------- Cube spawning (main thread) ----------

    private void SpawnCubeAt(Vector2 normalized, float palmSize)
    {
        Camera cam = targetCamera != null ? targetCamera : Camera.main;
        if (cam == null)
        {
            Debug.LogWarning("No camera found.");
            return;
        }

        float vx = mirrorX ? 1f - normalized.x : normalized.x;
        float vy = flipY ? 1f - normalized.y : normalized.y;
        float depth = EstimateDepth(palmSize);

        Vector3 worldPos = cam.ViewportToWorldPoint(new Vector3(vx, vy, depth));

        GameObject cube = cubePrefab != null
            ? Instantiate(cubePrefab, worldPos, Quaternion.identity)
            : GameObject.CreatePrimitive(PrimitiveType.Cube);

        cube.transform.position = worldPos;
        cube.transform.localScale = Vector3.one * cubeSize;
    }

    void Update()
    {
        HandPose prev0 = pose0;
        HandPose prev1 = pose1;

        pose0 = hasHand0
            ? Debounce(rawPose0, pose0, ref cand0, ref count0, framesToConfirm)
            : HandPose.None;

        pose1 = hasHand1
            ? Debounce(rawPose1, pose1, ref cand1, ref count1, framesToConfirm)
            : HandPose.None;

        smoothPalm0 = hasHand0 ? (smoothPalm0 <= 0f ? palm0 : Mathf.Lerp(smoothPalm0, palm0, 0.3f)) : 0f;
        smoothPalm1 = hasHand1 ? (smoothPalm1 <= 0f ? palm1 : Mathf.Lerp(smoothPalm1, palm1, 0.3f)) : 0f;

        // Spawn only on the frame a pinch begins
        if (pose0 == HandPose.Pinch && prev0 != HandPose.Pinch && Time.time - lastSpawn0 > spawnCooldown)
        {
            SpawnCubeAt(pinch0, smoothPalm0);
            lastSpawn0 = Time.time;
        }
        if (pose1 == HandPose.Pinch && prev1 != HandPose.Pinch && Time.time - lastSpawn1 > spawnCooldown)
        {
            SpawnCubeAt(pinch1, smoothPalm1);
            lastSpawn1 = Time.time;
        }

        hand0Text.text = hasHand0
            ? $"Hand 0 ({label0})\nPose: {pose0}\nX: {wrist0.x:F3}\nY: {wrist0.y:F3}\nZ: {wrist0.z:F3}"
            : "Hand 0: not detected";

        hand1Text.text = hasHand1
            ? $"Hand 1 ({label1})\nPose: {pose1}\nX: {wrist1.x:F3}\nY: {wrist1.y:F3}\nZ: {wrist1.z:F3}"
            : "Hand 1: not detected";
    }
}