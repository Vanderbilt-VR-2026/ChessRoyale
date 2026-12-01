using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class MainMenu : MonoBehaviour
{
    public static bool LaunchMultiplayer { get; private set; }

    // True when the daily puzzle was chosen: the game scene then sets up a puzzle instead of a normal game.
    public static bool LaunchPuzzle { get; private set; }

    private void Start()
    {
        EnsurePuzzleButton();
    }

    public void StartSinglePlayer()
    {
        LaunchMultiplayer = false;
        LaunchPuzzle = false;
        SceneManager.LoadScene("ChessRoyaleVR");
    }

    public void StartMultiplayer()
    {
        LaunchMultiplayer = true;
        LaunchPuzzle = false;
        SceneManager.LoadScene("ChessRoyaleVR");
    }

    public void StartDailyPuzzle()
    {
        LaunchMultiplayer = false;
        LaunchPuzzle = true;
        SceneManager.LoadScene("ChessRoyaleVR");
    }

    public void StartGame()
    {
        StartSinglePlayer();
    }

    public void QuitGame()
    {
        Application.Quit();
    }

    // Adds a "Daily Puzzle" button by copying the Multiplayer button, so the menu scene itself needs no edit.
    // If the scene has no such button (for example the new homepage replaced it), nothing happens.
    private void EnsurePuzzleButton()
    {
        if (GameObject.Find("DailyPuzzleButton") != null)
            return;

        GameObject source = GameObject.Find("MultiplayerButton");
        if (source == null)
            return;

        GameObject copy = Instantiate(source, source.transform.parent);
        copy.name = "DailyPuzzleButton";

        RectTransform rect = copy.GetComponent<RectTransform>();
        rect.anchoredPosition = source.GetComponent<RectTransform>().anchoredPosition + new Vector2(0f, -120f);

        // The copied button still carries the Multiplayer click from the scene; replace all its listeners.
        Button button = copy.GetComponent<Button>();
        if (button != null)
        {
            button.onClick = new Button.ButtonClickedEvent();
            button.onClick.AddListener(StartDailyPuzzle);
        }

        TMP_Text label = copy.GetComponentInChildren<TMP_Text>();
        if (label != null)
            label.text = "Daily Puzzle";

        // Make room: the Quit button moves down one row.
        GameObject quit = GameObject.Find("QuitButton");
        if (quit != null)
            quit.GetComponent<RectTransform>().anchoredPosition += new Vector2(0f, -120f);
    }
}
