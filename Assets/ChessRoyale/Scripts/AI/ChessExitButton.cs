using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.UI;

namespace ChessRoyale.AI
{
    // Shared side-mounted Exit control for matches. The second press confirms leaving.
    public sealed class ChessExitButton : MonoBehaviour
    {
        private const float Distance = 2.1f;
        private const float RightOffset = 0.85f;
        private const float UpOffset = 0.55f;
        private const float ConfirmSeconds = 3f;

        private Func<bool> shouldShow;
        private Action exit;
        private Canvas canvas;
        private TrackedDeviceGraphicRaycaster raycaster;
        private Image background;
        private Text label;
        private float armedUntil = -1f;
        private bool exitRequested;

        public static ChessExitButton Create(Transform owner, Func<bool> shouldShow, Action exit)
        {
            GameObject root = new GameObject("Match Exit Button", typeof(RectTransform));
            root.transform.SetParent(owner, false);
            ChessExitButton button = root.AddComponent<ChessExitButton>();
            button.shouldShow = shouldShow;
            button.exit = exit;
            button.Build();
            return button;
        }

        private void Build()
        {
            EnsureEventSystem();

            canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 25;
            gameObject.AddComponent<CanvasScaler>();
            raycaster = gameObject.AddComponent<TrackedDeviceGraphicRaycaster>();

            RectTransform rect = GetComponent<RectTransform>();
            rect.sizeDelta = new Vector2(280f, 96f);
            rect.localScale = Vector3.one * 0.0014f;

            background = gameObject.AddComponent<Image>();
            background.color = ChessUITheme.Burgundy;
            ChessUITheme.Border(background);
            Button button = gameObject.AddComponent<Button>();
            button.targetGraphic = background;
            button.onClick.AddListener(OnPressed);

            GameObject textObject = new GameObject("Label", typeof(RectTransform));
            textObject.transform.SetParent(transform, false);
            RectTransform textRect = textObject.GetComponent<RectTransform>();
            textRect.sizeDelta = rect.sizeDelta;
            textRect.anchoredPosition = Vector2.zero;
            label = textObject.AddComponent<Text>();
            label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            label.fontSize = 30;
            label.fontStyle = FontStyle.Bold;
            label.alignment = TextAnchor.MiddleCenter;
            label.color = ChessUITheme.Ivory;
            label.raycastTarget = false;

            SetVisible(false);
        }

        private void OnPressed()
        {
            if (exitRequested || !shouldShow())
                return;

            if (Time.unscaledTime <= armedUntil)
            {
                exitRequested = true;
                exit();
                return;
            }

            armedUntil = Time.unscaledTime + ConfirmSeconds;
        }

        private void SetVisible(bool visible)
        {
            if (canvas != null && canvas.enabled != visible)
            {
                canvas.enabled = visible;
                raycaster.enabled = visible;
            }
        }

        private void LateUpdate()
        {
            bool show = shouldShow();
            bool visible = show && !exitRequested;
            bool justShown = visible && !canvas.enabled;
            SetVisible(visible);
            if (!show)
            {
                armedUntil = -1f;
                exitRequested = false;
                return;
            }
            if (!visible)
                return;

            bool armed = Time.unscaledTime <= armedUntil;
            label.text = armed ? "TAP AGAIN" : "EXIT";
            background.color = armed ? new Color(0.75f, 0.12f, 0.1f, 1f) : ChessUITheme.Burgundy;
            Follow(justShown);
        }

        // Sits at the upper right of the view and eases toward it when the player turns their head.
        private void Follow(bool snap)
        {
            Camera camera = Camera.main;
            if (camera == null)
                return;

            Transform head = camera.transform;
            Vector3 flatForward = Vector3.ProjectOnPlane(head.forward, Vector3.up);
            if (flatForward.sqrMagnitude < 0.01f)
                flatForward = head.forward;
            flatForward.Normalize();
            Vector3 flatRight = Vector3.Cross(Vector3.up, flatForward);

            Vector3 target = head.position + flatForward * Distance + flatRight * RightOffset + Vector3.up * UpOffset;
            transform.position = snap ? target
                : Vector3.Lerp(transform.position, target, 1f - Mathf.Exp(-Time.unscaledDeltaTime * 4f));
            Vector3 toHead = transform.position - head.position;
            if (toHead.sqrMagnitude > 0.001f)
                transform.rotation = Quaternion.LookRotation(toHead, Vector3.up);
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
