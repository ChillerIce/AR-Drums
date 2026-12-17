using System.Collections;
using System.Collections.Generic;
using Unity.Mathematics;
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
    GameObject previewedObject;
    List<GameObject> placedObjects = new List<GameObject>();

    private void OnEnable()
    {
        EnhancedTouchSupport.Enable();
    }

    private void OnDisable()
    {
        EnhancedTouchSupport.Disable();
    }

    // Update is called once per frame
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

        if (pressed)
        {
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return; // Ignore if pointer is over UI
            isPlacing = true;
            lastTouchPos = screenPos;

            if (previewedObject == null)
            {
                OpenSelectionMenu();
            }
            else
            {
                RelocatePreviewObject(screenPos);
            }
        }
    }

    void OpenSelectionMenu()
    {
        drumSelectionMenu.SetActive(true);
    }

    public void SelectDrum(GameObject drumPrefab)
    {
        if (previewedObject != null)
        {
            Destroy(previewedObject);
        }
        PreviewObject(lastTouchPos, drumPrefab);
        drumSelectionMenu.SetActive(false);
    }
    void CheckPlacementValidity()
    {
        if (previewedObject == null) return;

        Collider previewCollider = previewedObject.GetComponentInChildren<Collider>();
        if (previewCollider == null) return;

        Renderer previewRenderer = previewedObject.GetComponentInChildren<Renderer>();
        if (previewRenderer == null) return;

        Physics.SyncTransforms(); // Ensure colliders are updated before checking for intersections

        isPlaceable = true; // Assume placeable until checked
        Color previewColor = new Color(0f, 1f, 0f, 0.5f); // Green for placeable
        placementText.text = "";

        foreach (var placedObject in placedObjects)
        {
            Collider placedCollider = placedObject.GetComponentInChildren<Collider>();
            if (placedCollider != null && previewCollider.bounds.Intersects(placedCollider.bounds))
            {
                isPlaceable = false;
                previewColor = new Color(1f, 0f, 0f, 0.5f); // Red for not placeable
                placementText.text = "Cannot place here!";
                break; // No need to check further if there's an intersection
            }
        }
        previewRenderer.material.color = previewColor;

    }
    void PreviewObject(Vector2 touchPosition, GameObject drumPrefab)
    {
        var rayHits = new List<ARRaycastHit>();
        raycastManager.Raycast(touchPosition, rayHits);

        if (rayHits.Count > 0)
        {
            placementUI.SetActive(true);
            Debug.Log($"Hit {rayHits[0].hitType} at {rayHits[0].pose.position}");
            Vector3 hitPosePosition = rayHits[0].pose.position;
            Quaternion hitPoseRotation = rayHits[0].pose.rotation;
            previewedObject = Instantiate(drumPrefab, hitPosePosition, hitPoseRotation);
            Renderer renderer = previewedObject.GetComponentInChildren<Renderer>();

            if (renderer != null)
            {
                Color previewColor;
                previewColor = new Color(0f, 1f, 0f, 0.5f); // Adjust color to be semi-transparent
                renderer.material.color = previewColor;
                isPlaceable = true; // Assume placeable until checked
            }

            CheckPlacementValidity(); // Check for intersections with placed objects
        }


    }

    void RelocatePreviewObject(Vector2 touchPosition)
    {
        var rayHits = new List<ARRaycastHit>();
        raycastManager.Raycast(touchPosition, rayHits);

        if (rayHits.Count > 0 && previewedObject != null)
        {
            Vector3 hitPosePosition = rayHits[0].pose.position;
            Quaternion hitPoseRotation = rayHits[0].pose.rotation;
            previewedObject.transform.SetPositionAndRotation(hitPosePosition, hitPoseRotation);

            CheckPlacementValidity(); // Check for intersections with placed objects
        }
    }

    public void CancelPreviewObject()
    {
        if (previewedObject)
        {
            Destroy(previewedObject);
            previewedObject = null;
        }
        StartCoroutine(SetIsPlacingToFalse());
    }

    public void ConfirmPlacement()
    {
        if (previewedObject && isPlaceable)
        {
            Renderer renderer = previewedObject.GetComponentInChildren<Renderer>();
            Color originalColor = new Color(1f, 1f, 1f, 1f); // Original color (white)
            renderer.material.color = originalColor;

            placedObjects.Add(previewedObject);
            previewedObject = null;

            StartCoroutine(SetIsPlacingToFalse());
        }
        else
        {
            placementText.text = "Cannot place here!";
        }


    }
    IEnumerator SetIsPlacingToFalse()
    {
        placementUI.SetActive(false);
        yield return new WaitForSeconds(0.25f);
        isPlacing = false;
    }
}
