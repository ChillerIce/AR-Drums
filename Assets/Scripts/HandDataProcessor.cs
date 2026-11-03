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

    // Written on the MediaPipe thread, read on the main thread
    private Vector3 wrist0, wrist1;
    private string label0 = "?", label1 = "?";
    private HandPose rawPose0, rawPose1;
    private volatile bool hasHand0, hasHand1;

    // Main thread only (debounced result)
    private HandPose pose0 = HandPose.None, pose1 = HandPose.None;
    private HandPose cand0 = HandPose.None, cand1 = HandPose.None;
    private int count0, count1;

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
            var lms = result.handLandmarks[0].landmarks;
            wrist0 = new Vector3(lms[0].x, lms[0].y, lms[0].z);
            rawPose0 = Classify(ToPoints(lms));
            label0 = GetLabel(result, 0);
        }
        hasHand0 = count > 0;

        if (count > 1)
        {
            var lms = result.handLandmarks[1].landmarks;
            wrist1 = new Vector3(lms[0].x, lms[0].y, lms[0].z);
            rawPose1 = Classify(ToPoints(lms));
            label1 = GetLabel(result, 1);
        }
        hasHand1 = count > 1;
    }

    private static Vector3[] ToPoints(System.Collections.Generic.IList<Mediapipe.Tasks.Components.Containers.NormalizedLandmark> lms)
    {
        var pts = new Vector3[lms.Count];
        for (int i = 0; i < lms.Count; i++)
            pts[i] = new Vector3(lms[i].x, lms[i].y, lms[i].z);
        return pts;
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

    // ---------- Pose detection (pure math on points) ----------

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

    // Only accept a new pose after it is seen for several frames in a row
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

    // Unity main thread - SAFE
    void Update()
    {
        pose0 = hasHand0
            ? Debounce(rawPose0, pose0, ref cand0, ref count0, framesToConfirm)
            : HandPose.None;

        pose1 = hasHand1
            ? Debounce(rawPose1, pose1, ref cand1, ref count1, framesToConfirm)
            : HandPose.None;

        hand0Text.text = hasHand0
            ? $"Hand 0 ({label0})\nPose: {pose0}\nX: {wrist0.x:F3}\nY: {wrist0.y:F3}\nZ: {wrist0.z:F3}"
            : "Hand 0: not detected";

        hand1Text.text = hasHand1
            ? $"Hand 1 ({label1})\nPose: {pose1}\nX: {wrist1.x:F3}\nY: {wrist1.y:F3}\nZ: {wrist1.z:F3}"
            : "Hand 1: not detected";
    }
}