using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using UnityEngine.XR.ARFoundation;
using UnityEngine.EventSystems;
using TMPro;

public class ARPlaceDrum : MonoBehaviour
{
    [SerializeField] private ARRaycastManager raycastManager;
    [SerializeField] private GameObject drumSelectionMenu;
    [SerializeField] private GameObject placementUI;
    [SerializeField] private TextMeshProUGUI placementText;

    Vector2 lastTouchPos;
    bool isPlacing = false;
    bool isPlaceable = false;
    bool isEditing = false;                 // true when previewedObject is an already-placed drum
    Vector3 originalPosition;               // for restoring on cancel
    Quaternion originalRotation;
    GameObject previewedObject;
    List<GameObject> placedObjects = new List<GameObject>();

    private void OnEnable() { EnhancedTouchSupport.Enable(); }
    private void OnDisable() { EnhancedTouchSupport.Disable(); }

    void Update()
    {
        if (!raycastManager) return;

        bool pressed = false;
        Vector2 screenPos = default;

        if (Touchscreen.current != null)
        {
            var primary = Touchscreen.current.primaryTouch;
            if (primary.press.wasPressedThisFrame)
            {
                pressed = true;
                screenPos = primary.position.ReadValue();
            }
        }
        else if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
        {
            pressed = true;
            screenPos = Mouse.current.position.ReadValue();
        }

        if (!pressed) return;
        if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return;

        // Tapping the world while the menu is open just dismisses it
        if (drumSelectionMenu.activeSelf)
        {
            drumSelectionMenu.SetActive(false);
            return;
        }

        isPlacing = true;
        lastTouchPos = screenPos;

        if (previewedObject == null)
            CheckHitObject(screenPos);          // tap a placed drum to edit, or empty space for the menu
        else
            RelocatePreviewObject(screenPos);
    }

    void OpenSelectionMenu()
    {
        placementText.text = "";
        drumSelectionMenu.SetActive(true);
    }

    public void SelectDrum(GameObject drumPrefab)
    {
        if (previewedObject != null) return;

        if (PreviewObject(lastTouchPos, drumPrefab))
            drumSelectionMenu.SetActive(false);
        else
            placementText.text = "No surface found here, tap on a detected plane";
    }

    void CheckHitObject(Vector2 touchPosition)
    {
        Ray ray = Camera.main.ScreenPointToRay(touchPosition);
        RaycastHit[] hits = Physics.RaycastAll(ray);
        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

        // Look through everything the ray hit, so AR plane colliders don't block drum selection
        foreach (var hit in hits)
        {
            DrumBase drum = hit.collider.GetComponentInParent<DrumBase>();
            if (drum != null)
            {
                BeginEditing(drum.gameObject);
                return;
            }
        }

        OpenSelectionMenu();
    }

    void BeginEditing(GameObject drum)
    {
        isEditing = true;
        previewedObject = drum;
        originalPosition = drum.transform.position;
        originalRotation = drum.transform.rotation;

        placedObjects.Remove(drum);             // so it doesn't collide with itself
        placementUI.SetActive(true);
        CheckPlacementValidity();
    }

    void CheckPlacementValidity()
    {
        if (previewedObject == null) return;

        Collider previewCollider = previewedObject.GetComponentInChildren<Collider>();
        if (previewCollider == null) return;

        Renderer previewRenderer = previewedObject.GetComponentInChildren<Renderer>();
        if (previewRenderer == null) return;

        Physics.SyncTransforms();

        isPlaceable = true;
        Color previewColor = new Color(0f, 1f, 0f, 0.5f);
        placementText.text = "";

        foreach (var placedObject in placedObjects)
        {
            Collider placedCollider = placedObject.GetComponentInChildren<Collider>();
            if (placedCollider != null && previewCollider.bounds.Intersects(placedCollider.bounds))
            {
                isPlaceable = false;
                previewColor = new Color(1f, 0f, 0f, 0.5f);
                placementText.text = "Cannot place here!";
                break;
            }
        }
        previewRenderer.material.color = previewColor;
    }

    bool PreviewObject(Vector2 touchPosition, GameObject drumPrefab)
    {
        var rayHits = new List<ARRaycastHit>();
        raycastManager.Raycast(touchPosition, rayHits);

        if (rayHits.Count == 0) return false;

        isEditing = false;
        placementUI.SetActive(true);
        previewedObject = Instantiate(drumPrefab, rayHits[0].pose.position, rayHits[0].pose.rotation);
        CheckPlacementValidity();
        return true;
    }

    void RelocatePreviewObject(Vector2 touchPosition)
    {
        var rayHits = new List<ARRaycastHit>();
        raycastManager.Raycast(touchPosition, rayHits);

        if (rayHits.Count > 0 && previewedObject != null)
        {
            placementUI.SetActive(true);
            previewedObject.transform.SetPositionAndRotation(rayHits[0].pose.position, rayHits[0].pose.rotation);
            CheckPlacementValidity();
        }
    }

    public void CancelPreviewObject()
    {
        if (previewedObject)
        {
            if (isEditing)
            {
                // Put the existing drum back where it was
                previewedObject.transform.SetPositionAndRotation(originalPosition, originalRotation);
                SetColor(previewedObject, Color.white);
                placedObjects.Add(previewedObject);
            }
            else
            {
                Destroy(previewedObject);
            }
            previewedObject = null;
        }
        isEditing = false;
        placementText.text = "";
        StartCoroutine(SetIsPlacingToFalse());
    }

    public void DeletePreviewObject()
    {
        if (previewedObject == null) return;

        // Only meaningful when editing a placed drum, but also works as "discard" for a new preview
        placedObjects.Remove(previewedObject);   // harmless no-op if it isn't in the list (it was removed in BeginEditing)
        Destroy(previewedObject);
        previewedObject = null;

        isEditing = false;
        isPlaceable = false;
        placementText.text = "";
        StartCoroutine(SetIsPlacingToFalse());
    }

    public void ConfirmPlacement()
    {
        if (previewedObject && isPlaceable)
        {
            SetColor(previewedObject, Color.white);
            placedObjects.Add(previewedObject);
            previewedObject = null;
            isEditing = false;
            placementText.text = "";
            StartCoroutine(SetIsPlacingToFalse());
        }
        else
        {
            placementText.text = "Cannot place here!";
        }
    }

    void SetColor(GameObject obj, Color color)
    {
        Renderer r = obj.GetComponentInChildren<Renderer>();
        if (r != null) r.material.color = color;
    }

    IEnumerator SetIsPlacingToFalse()
    {
        placementUI.SetActive(false);
        yield return new WaitForSeconds(0.25f);
        isPlacing = false;
    }
}