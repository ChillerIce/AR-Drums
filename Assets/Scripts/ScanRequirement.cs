using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

// This was entirely AI generated with some tweaks https://claude.ai/chat/699648b4-39a4-3aea-acfc-2ab21fe6ace0
public class ScanRequirement : MonoBehaviour
{
    [SerializeField] ARPlaneManager planeManager;
    [SerializeField] GameObject scanningUI;   // "Move your phone slowly..." panel
    [SerializeField] GameObject switchButton;
    [SerializeField] GameState gameState; // everything that should wait

    [SerializeField] float minScanSeconds = 8f;
    [SerializeField] float minTotalArea = 2f; // square meters

    float elapsed;
    bool ready;

    void Start()
    {
        scanningUI.SetActive(true);
        switchButton.SetActive(false);
        gameState.SetGameState(GameStateEnum.Scanning);
    }

    void Update()
    {
        if (ready) return;
        if (ARSession.state != ARSessionState.SessionTracking) return;

        elapsed += Time.deltaTime;

        float area = 0f;
        foreach (var plane in planeManager.trackables)
            area += plane.size.x * plane.size.y;

        if (elapsed >= minScanSeconds && area >= minTotalArea)
        {
            ready = true;
            scanningUI.SetActive(false);
            switchButton.SetActive(true);
            gameState.SetGameState(GameStateEnum.Edit);
        }
    }
}
