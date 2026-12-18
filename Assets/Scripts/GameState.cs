using UnityEngine;

public enum GameStateEnum
{
    Scanning,
    Playing,
    Edit,
    Paused
}
public class GameState : MonoBehaviour
{
    [SerializeField] private GameStateEnum currentGameState;
    [SerializeField] private ScanRequirement scanRequirement;
    [SerializeField] private ARPlaceDrum placeDrum;
    [SerializeField] private HitInput hitInput;

    public void SetGameState(GameStateEnum newState)
    {
        currentGameState = newState;
        UpdateGameState();
    }

    public GameStateEnum GetGameState()
    {
        Debug.Log("Current Game State: " + currentGameState);
        return currentGameState;
    }

    void UpdateGameState()
    {
        scanRequirement.enabled = false;
        placeDrum.enabled = false;
        hitInput.enabled = false;
        switch (currentGameState)
        {

            case GameStateEnum.Scanning:
                // Handle scanning state
                scanRequirement.enabled = true;
                break;
            case GameStateEnum.Playing:
                // Handle playing state
                hitInput.enabled = true;
                break;
            case GameStateEnum.Edit:
                // Handle setting up state
                placeDrum.enabled = true;
                break;
            case GameStateEnum.Paused:
                // Handle paused state
                break;
            default:
                Debug.LogWarning("Unhandled game state: " + currentGameState);
                break;
        }
    }
}
