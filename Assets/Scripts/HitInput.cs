using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;

public class HitInput : MonoBehaviour
{
    private void OnEnable()
    {
        EnhancedTouchSupport.Enable();
    }

    private void OnDisable()
    {
        EnhancedTouchSupport.Disable();
    }

    void Update()
    {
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
            HandleHit(screenPos);
        }


    }

    void HandleHit(Vector2 screenPos)
    {
        Ray ray = Camera.main.ScreenPointToRay(screenPos);
        RaycastHit hit;

        if (Physics.Raycast(ray, out hit))
        {
            Debug.Log($"Raycasting from screen position {screenPos} into the scene. {hit.collider.name}");
            DrumBase drum = hit.collider.GetComponentInParent<DrumBase>();
            if (drum != null)
            {
                float velocity = 1.0f; // Placeholder for actual velocity calculation
                drum.Hit(velocity);
            }
        }
    }
}
