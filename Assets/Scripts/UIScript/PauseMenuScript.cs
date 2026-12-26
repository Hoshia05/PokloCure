using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class PauseMenuScript : MonoBehaviour
{

    public void ResumeButton()
    {
        StageManager.Instance.PauseMenu();
    }

    public void TitleScreenButton()
    {
        Time.timeScale = 1;
        GameManager.Instance.MoveToCharacterSelectionScreen();
    }

    public void QuitGameButton()
    {
#if UNITY_WEBGL
        TitleScreenButton();
#else
        Time.timeScale = 1;
        GameManager.Instance.QuitGame();
#endif
    }

}
