using System.Collections;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace ChessRoyale.Home
{
    public enum HomepageChoice
    {
        SinglePlayer,
        Multiplayer,
        Quit,
        DailyPuzzle,
    }

    /// <summary>
    /// A chess piece on the homepage board. Moving it onto its glowing target square picks a menu option;
    /// anything else slides it back home. The "Quit" king has no target: dragging it away tips it over.
    /// Works with XR grab (ray or near) and, in the editor without a headset, with HomepageMouseDrag.
    /// </summary>
    [RequireComponent(typeof(Rigidbody), typeof(XRGrabInteractable))]
    public sealed class HomepagePiece : MonoBehaviour
    {
        [SerializeField] private HomepageController controller;
        [SerializeField] private HomepageChoice choice;
        [Tooltip("Square this piece must be dropped on. Leave empty for the Quit piece.")]
        [SerializeField] private Transform destination;
        [SerializeField] private bool hopsToDestination;
        [SerializeField] private float snapRadius = 0.36f;
        [SerializeField] private float tipDragDistance = 0.3f;
        // Whatever the scene saved, the quit king needs a deliberate push so a stray grab cannot close the app.
        private const float MinTipDistance = 0.55f;
        [SerializeField] private Vector2 boardMin;
        [SerializeField] private Vector2 boardMax;

        private XRGrabInteractable grab;
        private Rigidbody body;
        // The board is tilted toward the player, so everything is kept in the board's local space.
        private Vector3 home;
        private Quaternion homeRotation;
        private bool held;
        private bool busy;

        public HomepageChoice Choice => choice;
        public bool IsBusy => busy;

        public void Configure(HomepageController owner, HomepageChoice pieceChoice, Transform target, bool hop, Vector2 min, Vector2 max)
        {
            controller = owner;
            choice = pieceChoice;
            destination = target;
            hopsToDestination = hop;
            boardMin = min;
            boardMax = max;
        }

        private void Awake()
        {
            ChessPieceType type = choice switch
            {
                HomepageChoice.SinglePlayer => ChessPieceType.Knight,
                HomepageChoice.DailyPuzzle => ChessPieceType.Queen,
                _ => ChessPieceType.King,
            };
            ChessPieceColor color = choice == HomepageChoice.Quit ? ChessPieceColor.Black : ChessPieceColor.White;
            ChessPalaceVisuals.TryReplace(transform, type, color, GetComponentsInChildren<Renderer>(), out _);

            grab = GetComponent<XRGrabInteractable>();
            body = GetComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            grab.trackRotation = false;
            grab.throwOnDetach = false;
            home = transform.localPosition;
            homeRotation = transform.localRotation;
        }

        private void OnEnable()
        {
            grab.selectEntered.AddListener(OnGrabbed);
            grab.selectExited.AddListener(OnReleased);
        }

        private void OnDisable()
        {
            grab.selectEntered.RemoveListener(OnGrabbed);
            grab.selectExited.RemoveListener(OnReleased);
        }

        private void LateUpdate()
        {
            if (!held || busy)
                return;

            // A held piece follows the hand but never leaves the board or sinks into it.
            Vector3 p = transform.localPosition;
            p.x = Mathf.Clamp(p.x, boardMin.x, boardMax.x);
            p.z = Mathf.Clamp(p.z, boardMin.y, boardMax.y);
            p.y = Mathf.Max(p.y, home.y);
            transform.localPosition = p;
            transform.localRotation = homeRotation;
        }

        private void OnGrabbed(SelectEnterEventArgs _)
        {
            BeginHold();
        }

        private void OnReleased(SelectExitEventArgs args)
        {
            if (args.isCanceled)
            {
                held = false;
                StartCoroutine(Slide(home, 0.25f, 0f, null));
                return;
            }

            EndHold();
        }

        // Shared by XR grab and the editor mouse fallback.
        public void BeginHold()
        {
            if (busy)
                return;

            held = true;
            controller?.SetHeld(this, true);
        }

        public void MoveHeldTo(Vector3 worldPosition)
        {
            if (!held || busy)
                return;

            transform.position = worldPosition;
        }

        public void EndHold()
        {
            if (!held || busy)
                return;

            held = false;
            controller?.SetHeld(this, false);

            if (choice == HomepageChoice.Quit)
            {
                Vector3 offset = transform.localPosition - home;
                offset.y = 0f;
                if (offset.magnitude >= Mathf.Max(tipDragDistance, MinTipDistance))
                    StartCoroutine(TipOver(offset.normalized));
                else
                    StartCoroutine(Slide(home, 0.25f, 0f, null));
                return;
            }

            Vector3 destinationLocal = destination != null ? transform.parent.InverseTransformPoint(destination.position) : Vector3.zero;
            Vector3 flat = destination != null ? destinationLocal - transform.localPosition : Vector3.one * 99f;
            flat.y = 0f;
            bool onTarget = destination != null && flat.magnitude <= snapRadius;
            if (!onTarget)
            {
                controller?.PlayInvalid(transform.position);
                StartCoroutine(Slide(home, 0.3f, 0f, null));
                return;
            }

            if (controller != null && !controller.CanChoose(choice, out string reason))
            {
                controller.ShowNotice(reason);
                controller.PlayInvalid(transform.position);
                StartCoroutine(Slide(home, 0.4f, 0f, null));
                return;
            }

            Vector3 target = new Vector3(destinationLocal.x, home.y, destinationLocal.z);
            StartCoroutine(Slide(target, hopsToDestination ? 0.7f : 0.45f, hopsToDestination ? 0.45f : 0f, () =>
            {
                controller?.Commit(this);
            }));
        }

        private IEnumerator Slide(Vector3 target, float duration, float arcHeight, System.Action done)
        {
            busy = true;
            Vector3 start = transform.localPosition;
            for (float t = 0f; t < duration; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / duration);
                Vector3 p = Vector3.Lerp(start, target, k);
                p.y += Mathf.Sin(k * Mathf.PI) * arcHeight;
                transform.localPosition = p;
                yield return null;
            }

            transform.localPosition = target;
            transform.localRotation = homeRotation;
            if (arcHeight > 0f)
                controller?.PlayLand(transform.position);
            busy = false;
            done?.Invoke();
        }

        private IEnumerator TipOver(Vector3 localDirection)
        {
            busy = true;
            controller?.PlayLand(transform.position);

            // Work in world space but relative to the (tilted) board: push direction and "up" come from the board.
            Vector3 direction = transform.parent.TransformDirection(localDirection);
            Vector3 boardUp = transform.parent.up;

            // Pivot on the base edge on the side the piece is pushed toward. The capsule collider describes the piece's base.
            CapsuleCollider capsule = GetComponent<CapsuleCollider>();
            Vector3 baseCenter = capsule != null
                ? transform.TransformPoint(capsule.center + Vector3.down * (capsule.height * 0.5f))
                : transform.position;
            float radius = capsule != null ? capsule.radius * transform.lossyScale.x : 0.15f;
            Vector3 pivot = baseCenter + direction * radius * 0.8f;
            Vector3 axis = Vector3.Cross(boardUp, direction);
            float angle = 0f;
            float velocity = 20f;
            while (angle < 90f)
            {
                velocity += 420f * Time.deltaTime;
                float step = Mathf.Min(velocity * Time.deltaTime, 90f - angle);
                transform.RotateAround(pivot, axis, step);
                angle += step;
                yield return null;
            }

            controller?.PlayLand(transform.position);
            yield return new WaitForSeconds(0.35f);
            controller?.Commit(this);
            busy = false;
        }

        // Puts the piece back on its home square (used after an offline refusal).
        public void ReturnHome()
        {
            StopAllCoroutines();
            held = false;
            busy = false;
            transform.localPosition = home;
            transform.localRotation = homeRotation;
        }
    }
}
