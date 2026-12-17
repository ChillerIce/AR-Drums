using UnityEngine;

public class TitleScreen : MonoBehaviour
{
    public GameObject MainMenu;
    public void GoToMainMenu()
    {
        gameObject.SetActive(false);
        MainMenu.SetActive(true);
    }
}
