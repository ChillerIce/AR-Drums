using TMPro;
using UnityEngine;

public class SwitchButton : MonoBehaviour
{
    [SerializeField] GameState gameState;
    [SerializeField] TextMeshProUGUI buttonText;

    void Start()
    {
        GameStateEnum currentState = gameState.GetGameState();

        if (currentState == GameStateEnum.Playing)
        {
            buttonText.text = "Switch to Edit Mode";
        }
        else if (currentState == GameStateEnum.Edit)
        {
            buttonText.text = "Switch to Play Mode";
        }
    }
    public void Switch()
    {
        GameStateEnum currentState = gameState.GetGameState();

        if (currentState == GameStateEnum.Playing)
        {
            buttonText.text = "Switch to Play Mode";
            gameState.SetGameState(GameStateEnum.Edit);
        }
        else if (currentState == GameStateEnum.Edit)
        {
            buttonText.text = "Switch to Edit Mode";
            gameState.SetGameState(GameStateEnum.Playing);
        }

    }
}
