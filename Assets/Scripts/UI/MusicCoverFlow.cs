using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;

//This entire script was AI Generated but I made some tweaks as well https://claude.ai/chat/8e4bd50c-4205-3a18-867f-27b1b16aec6e 
public class MusicCoverFlow : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    [Header("Data")]
    [SerializeField] MusicData[] tracks;
    [SerializeField] MusicObject itemPrefab;
    [SerializeField] RectTransform container;   // parent for spawned items

    [Header("Info UI")]
    [SerializeField] CanvasGroup infoGroup;     // wraps the three texts so they fade together
    [SerializeField] TextMeshProUGUI titleText;
    [SerializeField] TextMeshProUGUI artistText;
    [SerializeField] TextMeshProUGUI bpmText;
    [SerializeField] TextMeshProUGUI durationText;
    [SerializeField] TextMeshProUGUI difficultyText;

    [Header("Layout")]
    [SerializeField] float centerGap = 180f;
    [SerializeField] float spacing = 120f;
    [SerializeField] float sideDepth = 200f;

    [Header("Motion")]
    [SerializeField] float smoothTime = 0.12f;
    [SerializeField] float dragSensitivity = 0.01f;

    public UnityEvent<MusicData> onTrackChanged;

    RectTransform[] items;
    float position;
    float velocity;
    int targetIndex;
    bool dragging;

    public int CurrentIndex => targetIndex;
    public MusicData CurrentTrack => tracks[targetIndex];

    void Start()
    {
        items = new RectTransform[tracks.Length];
        for (int i = 0; i < tracks.Length; i++)
        {
            var item = Instantiate(itemPrefab, container);
            item.Setup(tracks[i]);
            items[i] = item.GetComponent<RectTransform>();
        }

        position = targetIndex;
        RefreshInfo();
        Layout();
    }

    void Update()
    {
        if (!dragging)
        {
            position = Mathf.SmoothDamp(position, targetIndex, ref velocity, smoothTime);
            infoGroup.alpha = Mathf.Lerp(infoGroup.alpha, 1f, 5f * Time.deltaTime);
        }
        else
        {
            infoGroup.alpha = Mathf.Lerp(infoGroup.alpha, 0f, 10f * Time.deltaTime);
        }
        Layout();
    }

    void RefreshInfo()
    {
        var t = tracks[targetIndex];
        titleText.text = t.musicName;
        artistText.text = t.artistName;
        bpmText.text = $"{t.bpm} BPM";
        durationText.text = $"{t.duration / 60:G2}:{t.duration % 60:G2}";
        difficultyText.text = t.difficulty.ToString();
        onTrackChanged?.Invoke(t);
    }

    void Layout()
    {
        for (int i = 0; i < items.Length; i++)
        {
            float d = i - position;
            float clamped = Mathf.Clamp(d, -1f, 1f);
            float abs = Mathf.Abs(d);
            float side = Mathf.Sign(d);

            float x = clamped * centerGap + side * Mathf.Max(0f, abs - 1f) * spacing;
            float z = Mathf.Clamp01(abs) * sideDepth;

            items[i].anchoredPosition3D = new Vector3(x, 0f, z);
            items[i].localScale = Vector3.one * Mathf.Lerp(0.8f, 1f, 1f - Mathf.Clamp01(abs));
        }

        var order = items.Select((rt, i) => (rt, dist: Mathf.Abs(i - position)))
                         .OrderByDescending(t => t.dist).ToArray();
        for (int i = 0; i < order.Length; i++)
            order[i].rt.SetSiblingIndex(i);
    }

    // --- Public API ---
    public void Next() => SetIndex(targetIndex + 1);
    public void Previous() => SetIndex(targetIndex - 1);

    public void SetIndex(int i)
    {
        int clamped = Mathf.Clamp(i, 0, tracks.Length - 1);
        if (clamped == targetIndex) return;
        targetIndex = clamped;
        RefreshInfo();
    }

    // --- Drag / swipe ---
    public void OnBeginDrag(PointerEventData e) => dragging = true;

    public void OnDrag(PointerEventData e)
    {
        position = Mathf.Clamp(position - e.delta.x * dragSensitivity, 0, tracks.Length - 1);
    }

    public void OnEndDrag(PointerEventData e)
    {
        dragging = false;
        velocity = 0f;
        SetIndex(Mathf.RoundToInt(position));
    }
}