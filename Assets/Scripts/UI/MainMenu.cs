using UnityEngine;

public class MainMenu : MonoBehaviour
{
    public void GoToRhythmMode()
    {
        gameObject.SetActive(false);
        // Load the RhythmMode scene
        UnityEngine.SceneManagement.SceneManager.LoadScene("Rhythm Mode");
    }

    public void GoToFreeStyleMode()
    {
        gameObject.SetActive(false);
        // Load the ARMode scene
        UnityEngine.SceneManagement.SceneManager.LoadScene("Free Style Mode");
    }
}
