using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

public class GameOverPromptScript : MonoBehaviour
{
    [SerializeField]
    private TextMeshProUGUI _scoreText;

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

    public void SetScore(int score)
    {
        _scoreText.text = score.ToString();
    }
}
