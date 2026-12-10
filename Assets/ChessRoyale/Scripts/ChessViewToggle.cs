using ChessRoyale.Networking;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.UI;

namespace ChessRoyale
{
    [DisallowMultipleComponent]
    public sealed class ChessViewToggle : MonoBehaviour
    {
        public enum ViewMode { Table, Board }

        private const string ChessSceneName = "ChessRoyaleVR";

        private const float PanelDistance = 1.6f;
        private const float PanelRight = 0.64f;
        private const float PanelDown = 0.24f;

        private static readonly Color PanelColor = ChessUITheme.Surface;
        private static readonly Color HintColor = ChessUITheme.DarkBrown;
        private InputAction toggleAction;
        private ChessFusionLobbyUI lobbyMenu;
        private Canvas canvas;
        private TrackedDeviceGraphicRaycaster raycaster;
        private Text viewButtonLabel;
        private GameObject returnShortcutHint;

        private Vector3 savedRigPosition;
        private Quaternion savedRigRotation;

        private bool panelPlaced;
        private bool panelFollowing;
        private bool available = true;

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
            if (SceneManager.GetActiveScene().name != ChessSceneName)
                return;
            if (FindAnyObjectByType<ChessViewToggle>() != null)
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
            EnsureEventSystem();
            BuildPanel();
            UpdateVisibility();
        }

        private void OnEnable()
        {
            toggleAction = new InputAction("Toggle Table and Board", InputActionType.Button);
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

        // The toggle only belongs to a game in progress. Online that means connected, both seats
        // filled, this player seated, and no lobby menu (create / join / rematch) on screen.
        // Single-player setup and results are not part of an active match.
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

            available = value;
            UpdateVisibility();
        }

        private void ReturnToTable(XROrigin origin)
        {
            if (origin != null)
                ChessFusionRoomManager.PlaceRig(origin, savedRigPosition, savedRigRotation);

            Mode = ViewMode.Table;
            panelPlaced = false;
        }

        private void UpdateVisibility()
        {
            bool running = IsGameRunning();
            if (!running && Mode == ViewMode.Board)
                ReturnToTable(FindAnyObjectByType<XROrigin>());

            bool onBoard = Mode == ViewMode.Board;
            string label = onBoard ? "BACK TO TABLE" : "STEP ON BOARD";
            if (viewButtonLabel.text != label)
                viewButtonLabel.text = label;
            returnShortcutHint.SetActive(!onBoard);
            raycaster.enabled = running;
            if (canvas.enabled == running)
                return;

            canvas.enabled = running;
            panelPlaced = false;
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

            UpdateVisibility();
        }

        private void EnterBoard(XROrigin origin)
        {
            ChessGameController game = ChessGameController.Instance;
            if (game == null || !ChessBoardSquare.TryGetBoardBounds(out Bounds bounds))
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

        private void LateUpdate()
        {
            UpdateVisibility();
            if (canvas.enabled)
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

            // Snap after a view change or a large teleport.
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

        private void BuildPanel()
        {
            canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 40;
            gameObject.AddComponent<CanvasScaler>();
            raycaster = gameObject.AddComponent<TrackedDeviceGraphicRaycaster>();

            RectTransform rect = GetComponent<RectTransform>();
            rect.sizeDelta = new Vector2(360f, 130f);
            rect.localScale = Vector3.one * 0.001f;

            RectTransform button = CreateBox(transform, "Step on Board", new Vector2(0f, 28f),
                new Vector2(350f, 65f), PanelColor);
            button.GetComponent<Image>().raycastTarget = true;
            button.gameObject.AddComponent<Button>().onClick.AddListener(Toggle);
            viewButtonLabel = CreateText(button, "STEP ON BOARD", 25, FontStyle.Bold);
            RectTransform hint = CreateBox(transform, "Return Hint", new Vector2(0f, -30f),
                new Vector2(350f, 38f), HintColor);
            returnShortcutHint = hint.gameObject;
            CreateText(hint, "Press Y to return to the table", 20, FontStyle.Normal);
            ChessUITheme.ApplyPanel(gameObject);
        }

        private static RectTransform CreateBox(Transform parent, string name, Vector2 position, Vector2 size, Color color)
        {
            GameObject box = new GameObject(name, typeof(RectTransform));
            box.transform.SetParent(parent, false);
            RectTransform rect = box.GetComponent<RectTransform>();
            rect.sizeDelta = size;
            rect.anchoredPosition = position;
            Image image = box.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return rect;
        }

        private static Text CreateText(RectTransform parent, string value, int fontSize, FontStyle style)
        {
            GameObject textObject = new GameObject("Label", typeof(RectTransform));
            textObject.transform.SetParent(parent, false);
            RectTransform rect = textObject.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            Text text = textObject.AddComponent<Text>();
            text.text = value;
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = fontSize;
            text.fontStyle = style;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = Color.white;
            text.raycastTarget = false;
            return text;
        }

        private static void EnsureEventSystem()
        {
            if (EventSystem.current != null || FindAnyObjectByType<EventSystem>() != null)
                return;

            GameObject eventSystem = new GameObject("EventSystem");
            eventSystem.AddComponent<EventSystem>();
            eventSystem.AddComponent<XRUIInputModule>();
        }
    }
}
