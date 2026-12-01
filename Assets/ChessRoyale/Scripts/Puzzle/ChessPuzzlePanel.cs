using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.UI;

namespace ChessRoyale.Puzzle
{
    // The floating puzzle HUD: title, what to do, feedback, and Hint / Restart / Next / Menu buttons.
    // Built in code and kept off to the player's left so the board stays clear, like the other panels.
    public sealed class ChessPuzzlePanel : MonoBehaviour
    {
        private const float PanelDistance = 2.0f;
        private const float SideOffset = -0.95f;

        private static readonly Color ButtonColor = new Color(0.1f, 0.28f, 0.55f, 1f);
        private static readonly Color GoodColor = new Color(0.45f, 0.95f, 0.55f, 1f);
        private static readonly Color BadColor = new Color(1f, 0.55f, 0.45f, 1f);

        private Text titleText;
        private Text goalText;
        private Text statusText;
        private Text streakText;
        private GameObject nextButton;
        private Camera followedCamera;

        public static ChessPuzzlePanel Create(Action hint, Action restart, Action next, Action menu)
        {
            GameObject root = new GameObject("Daily Puzzle Panel", typeof(RectTransform));
            ChessPuzzlePanel panel = root.AddComponent<ChessPuzzlePanel>();
            panel.Build(hint, restart, next, menu);
            return panel;
        }

        public void SetHeader(string title, string goal)
        {
            titleText.text = title;
            goalText.text = goal;
        }

        public void SetStatus(string message, bool? good = null)
        {
            statusText.text = message;
            statusText.color = good == null ? Color.white : good.Value ? GoodColor : BadColor;
        }

        public void SetStreak(string text)
        {
            streakText.text = text;
        }

        public void ShowNext(bool visible)
        {
            nextButton.SetActive(visible);
        }

        private void LateUpdate()
        {
            Camera camera = Camera.main;
            if (camera == null)
                return;

            Transform head = camera.transform;
            Vector3 flatForward = Vector3.ProjectOnPlane(head.forward, Vector3.up).normalized;
            if (flatForward.sqrMagnitude < 0.01f)
                flatForward = head.forward;
            Vector3 flatRight = Vector3.Cross(Vector3.up, flatForward);

            Vector3 target = head.position + flatForward * PanelDistance + flatRight * SideOffset + Vector3.down * 0.15f;
            Vector3 faceDirection = target - head.position;
            bool drifted = followedCamera != camera
                || Vector3.Distance(transform.position, target) > 0.5f
                || Vector3.Angle(transform.forward, faceDirection) > 25f;
            if (!drifted)
                return;

            followedCamera = camera;
            transform.position = target;
            transform.rotation = Quaternion.LookRotation(faceDirection, Vector3.up);
        }

        private void Build(Action hint, Action restart, Action next, Action menu)
        {
            EnsureEventSystem();

            Canvas canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 30;
            gameObject.AddComponent<CanvasScaler>();
            gameObject.AddComponent<TrackedDeviceGraphicRaycaster>();

            RectTransform rect = GetComponent<RectTransform>();
            rect.sizeDelta = new Vector2(760f, 760f);
            rect.localScale = Vector3.one * 0.0012f;

            Image background = gameObject.AddComponent<Image>();
            background.color = new Color(0.1f, 0.03f, 0.04f, 0.92f);

            titleText = CreateText("DAILY PUZZLE", new Vector2(0f, 310f), new Vector2(700f, 70f), 42);
            titleText.color = new Color(0.95f, 0.76f, 0.4f, 1f);
            goalText = CreateText(string.Empty, new Vector2(0f, 235f), new Vector2(700f, 70f), 28);
            statusText = CreateText(string.Empty, new Vector2(0f, 110f), new Vector2(700f, 150f), 32);
            streakText = CreateText(string.Empty, new Vector2(0f, -10f), new Vector2(700f, 50f), 26);
            streakText.color = new Color(0.95f, 0.76f, 0.4f, 1f);

            CreateButton("HINT", new Vector2(-190f, -120f), new Vector2(320f, 84f), hint);
            CreateButton("RESTART", new Vector2(190f, -120f), new Vector2(320f, 84f), restart);
            nextButton = CreateButton("NEXT PUZZLE", new Vector2(0f, -235f), new Vector2(520f, 90f), next).gameObject;
            nextButton.GetComponent<Image>().color = new Color(0.12f, 0.5f, 0.24f, 1f);
            nextButton.SetActive(false);
            CreateButton("MAIN MENU", new Vector2(0f, -335f), new Vector2(360f, 70f), menu);
        }

        private Text CreateText(string value, Vector2 position, Vector2 size, int fontSize)
        {
            return CreateText(transform, value, position, size, fontSize);
        }

        private static Text CreateText(Transform parent, string value, Vector2 position, Vector2 size, int fontSize)
        {
            GameObject textObject = new GameObject("Label", typeof(RectTransform));
            textObject.transform.SetParent(parent, false);
            RectTransform rect = textObject.GetComponent<RectTransform>();
            rect.sizeDelta = size;
            rect.anchoredPosition = position;
            Text text = textObject.AddComponent<Text>();
            text.text = value;
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = fontSize;
            text.fontStyle = FontStyle.Bold;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = Color.white;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            return text;
        }

        private Button CreateButton(string label, Vector2 position, Vector2 size, Action action)
        {
            GameObject buttonObject = new GameObject(label, typeof(RectTransform));
            buttonObject.transform.SetParent(transform, false);
            RectTransform rect = buttonObject.GetComponent<RectTransform>();
            rect.sizeDelta = size;
            rect.anchoredPosition = position;
            Image image = buttonObject.AddComponent<Image>();
            image.color = ButtonColor;
            Button button = buttonObject.AddComponent<Button>();
            button.onClick.AddListener(() => action());
            CreateText(buttonObject.transform, label, Vector2.zero, size, 28);
            return button;
        }

        private static void EnsureEventSystem()
        {
            if (EventSystem.current != null)
                return;

            GameObject eventSystem = new GameObject("EventSystem");
            eventSystem.AddComponent<EventSystem>();
            eventSystem.AddComponent<XRUIInputModule>();
        }
    }
}
