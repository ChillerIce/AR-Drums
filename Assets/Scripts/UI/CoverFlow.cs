using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

//This entire script was AI generated with some tweaks https://claude.ai/chat/fd070fd1-ee1e-44e5-b525-8d1737dd2dbe
public class CoverFlow : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    [Header("Info UI")]
    [SerializeField] TextMeshProUGUI itemName;

    [Header("Data")]
    [SerializeField] RectTransform[] items;

    [Header("Layout")]
    [SerializeField] float centerGap = 180f;   // distance from center item to its neighbours
    [SerializeField] float spacing = 120f;      // distance between side items
    [SerializeField] float sideDepth = 200f;   // how far back side items sit (Z)

    [Header("Motion")]
    [SerializeField] float smoothTime = 0.12f;
    [SerializeField] float dragSensitivity = 0.01f; // index units per pixel

    float position;   // continuous "index" the carousel is currently at
    float velocity;
    int targetIndex;
    bool dragging;

    public int CurrentIndex => targetIndex;

    void Start()
    {
        position = targetIndex;
        itemName.text = items[targetIndex].name;
        Layout();
    }

    void Update()
    {
        if (!dragging)
        {
            position = Mathf.SmoothDamp(position, targetIndex, ref velocity, smoothTime);
            itemName.color = Color.Lerp(itemName.color, Color.black, 5f * Time.deltaTime);
        }
        else
        {
            itemName.color = Color.Lerp(itemName.color, Color.clear, 10f * Time.deltaTime);
        }
        itemName.text = items[targetIndex].name;
        Layout();
    }

    void Layout()
    {
        for (int i = 0; i < items.Length; i++)
        {
            float d = i - position;                 // signed distance from center
            float clamped = Mathf.Clamp(d, -1f, 1f);
            float abs = Mathf.Abs(d);
            float side = Mathf.Sign(d);

            float x = clamped * centerGap + side * Mathf.Max(0f, abs - 1f) * spacing;
            float z = Mathf.Clamp01(abs) * sideDepth;

            var rt = items[i];
            rt.anchoredPosition3D = new Vector3(x, 0f, z);
        }

        // Center item draws on top: sort siblings by distance, farthest first
        var order = items.Select((rt, i) => (rt, dist: Mathf.Abs(i - position)))
                         .OrderByDescending(t => t.dist).ToArray();
        for (int i = 0; i < order.Length; i++)
            order[i].rt.SetSiblingIndex(i);
    }

    // --- Public API (hook to buttons, keyboard, etc.) ---
    public void Next() => SetIndex(targetIndex + 1);
    public void Previous() => SetIndex(targetIndex - 1);
    public void SetIndex(int i) => targetIndex = Mathf.Clamp(i, 0, items.Length - 1);

    // --- Drag / swipe ---
    public void OnBeginDrag(PointerEventData e) => dragging = true;

    public void OnDrag(PointerEventData e)
    {
        position = Mathf.Clamp(position - e.delta.x * dragSensitivity, 0, items.Length - 1);
    }

    public void OnEndDrag(PointerEventData e)
    {
        dragging = false;
        velocity = 0f;
        targetIndex = Mathf.RoundToInt(position);
    }
}