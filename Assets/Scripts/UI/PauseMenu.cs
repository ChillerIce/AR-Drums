using UnityEngine;

public class PauseMenu : MonoBehaviour
{
    [SerializeField] private GameObject pauseMenuUI;
    [SerializeField] private GameState gameState;
    public static bool isPaused { get; private set; }
    GameStateEnum previousGameState;
    public void Pause()
    {
        gameObject.SetActive(true);
        Time.timeScale = 0f;
        isPaused = true;
        previousGameState = gameState.GetGameState();
        gameState.SetGameState(GameStateEnum.Paused);
    }

    public void Resume()
    {
        gameObject.SetActive(false);
        Time.timeScale = 1f;
        isPaused = false;
        gameState.SetGameState(previousGameState);
    }

    public void SetUpDrums()
    {
        Time.timeScale = 1f;
        isPaused = false;
        gameObject.SetActive(false);
        gameState.SetGameState(GameStateEnum.Edit);
    }
    public void GoToMainMenu()
    {
        Time.timeScale = 1f;
        UnityEngine.SceneManagement.SceneManager.LoadScene("AR Drums");
    }
}
