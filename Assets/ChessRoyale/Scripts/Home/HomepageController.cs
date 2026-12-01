using System.Collections;
using TMPro;
using UnityEngine;

namespace ChessRoyale.Home
{
    /// <summary>
    /// Owns the palace homepage: reacts to the chosen piece move and starts the matching mode.
    /// Single player / multiplayer reuse the existing MainMenu entry points so game launch is unchanged.
    /// </summary>
    public sealed class HomepageController : MonoBehaviour
    {
        [SerializeField] private MainMenu menu;
        [SerializeField] private TextMeshPro noticeText;
        [SerializeField] private Renderer[] flashRenderers;
        [SerializeField] private float startDelay = 0.7f;

        private bool committed;
        private float noticeHideTime;

        private void Awake()
        {
            if (menu == null)
                menu = FindAnyObjectByType<MainMenu>();
            if (noticeText != null)
                noticeText.gameObject.SetActive(false);
        }

        private void Update()
        {
            if (noticeText != null && noticeText.gameObject.activeSelf && Time.unscaledTime > noticeHideTime)
                noticeText.gameObject.SetActive(false);
        }

        public void SetHeld(HomepagePiece piece, bool isHeld)
        {
            // Picking a piece up dismisses any offline notice from a previous attempt.
            if (isHeld && noticeText != null)
                noticeText.gameObject.SetActive(false);
        }

        public bool CanChoose(HomepageChoice choice, out string reason)
        {
            reason = null;
            if (committed)
            {
                reason = string.Empty;
                return false;
            }

            if (choice == HomepageChoice.Multiplayer && Application.internetReachability == NetworkReachability.NotReachable)
            {
                reason = "Connect to the internet\nto play multiplayer.";
                return false;
            }

            return true;
        }

        public void ShowNotice(string message)
        {
            if (noticeText == null || string.IsNullOrEmpty(message))
                return;

            noticeText.text = message;
            noticeText.gameObject.SetActive(true);
            noticeHideTime = Time.unscaledTime + 3.5f;
        }

        public void Commit(HomepagePiece piece)
        {
            if (committed)
                return;

            committed = true;
            StartCoroutine(RunChoice(piece.Choice));
        }

        private IEnumerator RunChoice(HomepageChoice choice)
        {
            Debug.Log($"Homepage: chose {choice}");
            // Let the chosen square flare up before the scene changes.
            float elapsed = 0f;
            while (elapsed < startDelay)
            {
                elapsed += Time.deltaTime;
                float flash = Mathf.Clamp01(elapsed / startDelay);
                if (flashRenderers != null)
                {
                    foreach (Renderer r in flashRenderers)
                    {
                        if (r != null)
                            r.transform.localScale = Vector3.one * (1f + flash * 0.25f);
                    }
                }

                yield return null;
            }

            switch (choice)
            {
                case HomepageChoice.SinglePlayer:
                    menu?.StartSinglePlayer();
                    break;
                case HomepageChoice.Multiplayer:
                    menu?.StartMultiplayer();
                    break;
                case HomepageChoice.DailyPuzzle:
                    menu?.StartDailyPuzzle();
                    break;
                case HomepageChoice.Quit:
                    menu?.QuitGame();
#if UNITY_EDITOR
                    UnityEditor.EditorApplication.isPlaying = false;
#endif
                    break;
            }

            // StartMultiplayer can refuse without changing scene; let the player pick again.
            committed = false;
        }

        public void PlayLand(Vector3 position)
        {
            ChessAudio.PlayAt(ChessSfx.Move, position);
        }

        public void PlayInvalid(Vector3 position)
        {
            ChessAudio.PlayAt(ChessSfx.Invalid, position);
        }
    }
}
