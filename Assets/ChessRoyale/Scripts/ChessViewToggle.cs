using ChessRoyale.Networking;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace ChessRoyale
{
    /// <summary>
    /// Switches between the miniature table and the full-size board. The Y button on the left
    /// controller (B in the editor) is the only persistent control; messages disappear after use.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ChessViewToggle : MonoBehaviour
    {
        public enum ViewMode { Table, Board }

        private const string ChessSceneName = "ChessRoyaleVR";
        private const float PanelDistance = 1.6f;
        private const float PanelRight = 0.5f;
        private const float PanelDown = 0.42f;

        private InputAction toggleAction;
        private ChessFusionLobbyUI lobbyMenu;
        private Canvas canvas;
        private CanvasGroup canvasGroup;
        private Text notificationText;
        private Vector3 savedRigPosition;
        private Quaternion savedRigRotation;
        private bool panelPlaced;
        private bool panelFollowing;
        private bool available = true;
        private bool wasRunning;
        private float messageFadeStart;
        private float messageUntil;

        public static ChessViewToggle Instance { get; private set; }
        public ViewMode Mode { get; private set; } = ViewMode.Table;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            SceneManager.sceneLoaded += (_, _) => EnsureToggle();
            EnsureToggle();
        }

        private static void EnsureToggle()
        {
            if (SceneManager.GetActiveScene().name != ChessSceneName || FindAnyObjectByType<ChessViewToggle>() != null)
                return;

            new GameObject("Chess View Toggle").AddComponent<ChessViewToggle>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            BuildPanel();
            UpdateVisibility();
        }

        private void OnEnable()
        {
            toggleAction = new InputAction("Toggle Miniature and Board", InputActionType.Button);
            toggleAction.AddBinding("<XRController>{LeftHand}/secondaryButton");
            toggleAction.AddBinding("<Keyboard>/b");
            toggleAction.performed += OnTogglePressed;
            toggleAction.Enable();
        }

        private void OnDisable()
        {
            if (toggleAction == null)
                return;

            toggleAction.performed -= OnTogglePressed;
            toggleAction.Disable();
            toggleAction.Dispose();
            toggleAction = null;
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        private void OnTogglePressed(InputAction.CallbackContext context)
        {
            if (IsGameRunning())
                Toggle();
        }

        internal bool IsGameRunning()
        {
            if (!available)
                return false;

            ChessGameController game = ChessGameController.Instance;
            if (game == null || game.Outcome != ChessGameOutcome.InProgress)
                return false;
            if (!MainMenu.LaunchMultiplayer)
                return ChessSinglePlayerSettings.GameStarted;

            ChessFusionRoomManager room = ChessFusionRoomManager.Instance;
            ChessFusionLobbyState lobby = ChessFusionLobbyState.Instance;
            if (room == null || !room.IsConnected || lobby == null || !lobby.MatchReady || lobby.LocalSeat == ChessSeat.None)
                return false;

            if (lobbyMenu == null)
                lobbyMenu = FindAnyObjectByType<ChessFusionLobbyUI>();
            Canvas menuCanvas = lobbyMenu != null ? lobbyMenu.GetComponent<Canvas>() : null;
            return menuCanvas == null || !menuCanvas.enabled;
        }

        public void SetAvailable(bool value)
        {
            if (available == value)
                return;

            if (!value && Mode == ViewMode.Board)
                ReturnToTable();
            available = value;
            UpdateVisibility();
        }

        private void UpdateVisibility()
        {
            bool running = IsGameRunning();
            if (!running && Mode == ViewMode.Board)
                ReturnToTable();

            if (running && !wasRunning)
                ShowNotification("PRESS Y TO STEP ON BOARD", 4f);
            else if (!running && wasRunning)
                messageUntil = 0f;
            wasRunning = running;

            bool show = running && Time.unscaledTime < messageUntil;
            if (canvas != null)
                canvas.enabled = show;
            if (canvasGroup != null && show)
            {
                canvasGroup.alpha = Time.unscaledTime < messageFadeStart
                    ? 1f
                    : Mathf.InverseLerp(messageUntil, messageFadeStart, Time.unscaledTime);
            }
        }

        private void Toggle()
        {
            XROrigin origin = FindAnyObjectByType<XROrigin>();
            if (origin == null || !IsGameRunning())
                return;

            if (Mode == ViewMode.Table)
                EnterBoard(origin);
            else
                ReturnToTable(origin);

            ShowNotification(Mode == ViewMode.Board ? "FULL BOARD" : "MINI TABLE", 1.5f);
        }

        private void EnterBoard(XROrigin origin)
        {
            if (!ChessBoardSquare.TryGetBoardBounds(out Bounds bounds))
                return;

            savedRigPosition = origin.transform.position;
            savedRigRotation = origin.transform.rotation;
            Vector3 landing = new Vector3(bounds.center.x, bounds.max.y + 0.02f, bounds.center.z);
            Quaternion rotation = LocalPlayerColor() == ChessPieceColor.Black
                ? Quaternion.Euler(0f, 180f, 0f)
                : Quaternion.identity;
            ChessFusionRoomManager.PlaceRig(origin, landing, rotation, faceTable: true);
            Mode = ViewMode.Board;
            panelPlaced = false;
        }

        private void ReturnToTable()
        {
            ReturnToTable(FindAnyObjectByType<XROrigin>());
        }

        private void ReturnToTable(XROrigin origin)
        {
            if (origin != null)
                ChessFusionRoomManager.PlaceRig(origin, savedRigPosition, savedRigRotation);
            Mode = ViewMode.Table;
            panelPlaced = false;
        }

        private void LateUpdate()
        {
            UpdateVisibility();
            if (canvas != null && canvas.enabled)
                FollowCamera();
        }

        internal static ChessPieceColor LocalPlayerColor()
        {
            if (!MainMenu.LaunchMultiplayer)
                return ChessSinglePlayerSettings.HumanColor;

            ChessFusionLobbyState lobby = ChessFusionLobbyState.Instance;
            return lobby != null && lobby.LocalSeat == ChessSeat.Black ? ChessPieceColor.Black : ChessPieceColor.White;
        }

        private void FollowCamera()
        {
            Camera camera = Camera.main;
            if (camera == null || canvas == null)
                return;

            Transform head = camera.transform;
            Vector3 goal = head.position + head.forward * PanelDistance + head.right * PanelRight - head.up * PanelDown;
            Quaternion goalRotation = Quaternion.LookRotation(goal - head.position, head.up);
            float distance = Vector3.Distance(transform.position, goal);
            if (!panelPlaced || distance > 3f)
            {
                transform.SetPositionAndRotation(goal, goalRotation);
                panelPlaced = true;
                panelFollowing = false;
                return;
            }

            if (distance > 0.35f || Quaternion.Angle(transform.rotation, goalRotation) > 25f)
                panelFollowing = true;
            if (!panelFollowing)
                return;

            float blend = 1f - Mathf.Exp(-8f * Time.unscaledDeltaTime);
            transform.SetPositionAndRotation(
                Vector3.Lerp(transform.position, goal, blend),
                Quaternion.Slerp(transform.rotation, goalRotation, blend));
            if (Vector3.Distance(transform.position, goal) < 0.01f)
                panelFollowing = false;
        }

        private void ShowNotification(string message, float duration)
        {
            if (notificationText == null)
                return;

            notificationText.text = message;
            messageUntil = Time.unscaledTime + duration;
            messageFadeStart = messageUntil - Mathf.Min(0.35f, duration * 0.25f);
            panelPlaced = false;
        }

        private void BuildPanel()
        {
            canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 40;
            gameObject.AddComponent<CanvasScaler>();
            canvasGroup = gameObject.AddComponent<CanvasGroup>();
            canvasGroup.interactable = false;
            canvasGroup.blocksRaycasts = false;

            RectTransform rect = GetComponent<RectTransform>();
            rect.sizeDelta = new Vector2(460f, 100f);
            rect.localScale = Vector3.one * 0.001f;
            RectTransform notice = CreateBox(transform, "View Notification", rect.sizeDelta);
            notificationText = CreateText(notice, 27);
            ChessUITheme.ApplyPanel(gameObject);
            ChessUITheme.Border(notice.GetComponent<Image>());
        }

        private static RectTransform CreateBox(Transform parent, string name, Vector2 size)
        {
            GameObject box = new GameObject(name, typeof(RectTransform));
            box.transform.SetParent(parent, false);
            RectTransform rect = box.GetComponent<RectTransform>();
            rect.sizeDelta = size;
            Image image = box.AddComponent<Image>();
            image.color = ChessUITheme.Surface;
            image.raycastTarget = false;
            return rect;
        }

        private static Text CreateText(RectTransform parent, int fontSize)
        {
            GameObject textObject = new GameObject("Label", typeof(RectTransform));
            textObject.transform.SetParent(parent, false);
            RectTransform rect = textObject.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            Text text = textObject.AddComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = fontSize;
            text.fontStyle = FontStyle.Bold;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = Color.white;
            text.raycastTarget = false;
            return text;
        }
    }
}
