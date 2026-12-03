using System.Collections.Generic;
using UnityEngine;
using ChessRoyale.Networking;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace ChessRoyale
{
    public enum ChessPieceColor
    {
        White,
        Black,
    }

    public enum ChessPieceType
    {
        Pawn,
        Knight,
        Bishop,
        Rook,
        Queen,
        King,
    }

    [RequireComponent(typeof(Rigidbody), typeof(XRGrabInteractable))]
    public sealed class ChessPieceInteractable : MonoBehaviour
    {
        private const float MaximumSquareDropDistance = 1.45f;
        private const float BoardElevationTolerance = 0.01f;
        private static readonly HashSet<ChessPieceInteractable> ActivePieces = new HashSet<ChessPieceInteractable>();

        // True while a puzzle position is being set up: pieces that are not part of it just vanish
        // instead of playing a capture effect each (about twenty at once would be noisy and costly on Quest).
        public static bool SuppressCaptureEffects { get; set; }

        [SerializeField] private ChessPieceColor pieceColor;
        [SerializeField] private ChessPieceType pieceType;
        [SerializeField] private ChessBoardSquare currentSquare;
        [SerializeField] private bool hasMoved;
        [SerializeField, Min(0f)] private float maximumHeldLift = 1f;

        private XRGrabInteractable grabInteractable;
        private Rigidbody body;
        private Vector3 startingPosition;
        private Quaternion startingRotation;
        private ChessBoardSquare startingSquare;
        private ChessBoardSquare grabOriginSquare;
        private ChessPieceType startingPieceType;
        private Renderer[] startingRenderers;
        private Transform promotionModelsRoot;
        private bool usesOptionalVisuals;
        private float baseOffset;
        private bool moveAllowed;
        private bool captured;
        private bool holdDropPresentation;
        private bool boardSettlementPending;
        private bool smoothing;
        private ChessBoardSquare predictedSquare;
        private Vector3 smoothTarget;
        private Bounds boardBounds;
        private bool hasBoardBounds;
        private ChessCaptureEffect captureEffect;

        public ChessPieceColor PieceColor => pieceColor;
        public ChessPieceType PieceType => pieceType;
        public ChessPieceType StartingPieceType => startingPieceType;
        public ChessBoardSquare CurrentSquare => currentSquare;
        public ChessBoardSquare StartingSquare => startingSquare;
        public bool HasMoved => hasMoved;
        public bool IsCaptured => captured;
        public byte PieceId { get; private set; } = byte.MaxValue;
        public Transform SelectingTransform { get; private set; }
        public bool IsLocallySelected => grabInteractable != null && grabInteractable.isSelected;

        public void Initialize(ChessPieceColor color, ChessPieceType type)
        {
            pieceColor = color;
            pieceType = type;
        }

        private void Awake()
        {
            usesOptionalVisuals = ChessPieceVisualCatalog.TryApply(this, pieceColor, pieceType);
            grabInteractable = GetComponent<XRGrabInteractable>();
            body = GetComponent<Rigidbody>();
            startingPosition = transform.position;
            startingRotation = transform.rotation;
            startingPieceType = pieceType;
            promotionModelsRoot = transform.Find("Promotion Models");
            startingRenderers = GetComponentsInChildren<Renderer>();
            if (!usesOptionalVisuals)
                InstallPalaceVisuals();
            baseOffset = CalculateBaseOffset();

            body.isKinematic = true;
            body.useGravity = false;
            body.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            // Apply board limits to XR's target pose, including its before-render update.
            grabInteractable.addDefaultGrabTransformers = false;
            ChessPieceGrabTransformer transformer = GetComponent<ChessPieceGrabTransformer>();
            if (transformer == null)
                transformer = gameObject.AddComponent<ChessPieceGrabTransformer>();
            grabInteractable.AddSingleGrabTransformer(transformer);
            grabInteractable.AddMultipleGrabTransformer(transformer);
            grabInteractable.movementType = XRBaseInteractable.MovementType.Instantaneous;
            grabInteractable.attachEaseInTime = 0.03f;
            grabInteractable.smoothPosition = false;
            UpdateColliderToVisibleModel();
            grabInteractable.trackRotation = false;
            grabInteractable.throwOnDetach = false;
            if (GetComponent<ChessChaosPieceFeedback>() == null)
                gameObject.AddComponent<ChessChaosPieceFeedback>();
        }

        private void InstallPalaceVisuals()
        {
            if (ChessPalaceVisuals.TryReplace(transform, pieceType, pieceColor, startingRenderers,
                out Renderer[] palaceRenderers, FullSizeVisualHeight(pieceType)))
                startingRenderers = palaceRenderers;

            if (promotionModelsRoot == null)
                return;

            foreach (Transform option in promotionModelsRoot)
            {
                if (System.Enum.TryParse(option.name, true, out ChessPieceType promotion))
                    ChessPalaceVisuals.TryReplace(option, promotion, pieceColor,
                        option.GetComponentsInChildren<Renderer>(true), out _, FullSizeVisualHeight(promotion));
            }
        }

        // The placeholder meshes vary in height across roles and colors. Fit the royals
        // to the same board-scale heights regardless of which visual set is installed.
        internal static float FullSizeVisualHeight(ChessPieceType type) => type switch
        {
            ChessPieceType.King => 2.85f,
            ChessPieceType.Queen => 2.55f,
            _ => 0f,
        };

        private void Start()
        {
            startingSquare = ChessBoardSquare.FindClosest(startingPosition, MaximumSquareDropDistance);
            currentSquare = startingSquare;
            AssignStableId();
            ChessGameController.Instance?.RegisterPiece(this, startingSquare);
        }

        private void OnEnable()
        {
            ActivePieces.Add(this);
            if (grabInteractable == null)
                return;
            grabInteractable.selectEntered.AddListener(OnGrabbed);
            grabInteractable.selectExited.AddListener(OnReleased);
            grabInteractable.hoverEntered.AddListener(OnHoverEntered);
            grabInteractable.hoverExited.AddListener(OnHoverExited);
        }

        private void OnDisable()
        {
            if (grabInteractable != null && grabInteractable.isSelected)
                ChessGameController.Instance?.CancelMove();
            ActivePieces.Remove(this);
            if (grabInteractable == null)
                return;
            grabInteractable.selectEntered.RemoveListener(OnGrabbed);
            grabInteractable.selectExited.RemoveListener(OnReleased);
            grabInteractable.hoverEntered.RemoveListener(OnHoverEntered);
            grabInteractable.hoverExited.RemoveListener(OnHoverExited);
            GetComponent<ChessLastMoveOutline>()?.SetTargeted(false);
        }

        private void OnDestroy()
        {
            ClearCaptureEffect();
        }

        private void ClearCaptureEffect()
        {
            if (captureEffect != null)
                captureEffect.Cancel();
            captureEffect = null;
        }

        private void Update()
        {
            if (transform.position.y < -3f)
                ResetToStart();
        }

        private void LateUpdate()
        {
            if (!captured && hasBoardBounds && grabInteractable != null && grabInteractable.isSelected)
            {
                ConfineToBoard();
                return;
            }

            if (captured || grabInteractable == null || grabInteractable.isSelected)
                return;

            if (holdDropPresentation)
            {
                if (predictedSquare != null)
                    MoveVisual(GetRestingPosition(predictedSquare), 18f);
                return;
            }

            if (smoothing)
            {
                MoveVisual(smoothTarget, 10f);
                if (Vector3.Distance(body.position, smoothTarget) <= 0.01f)
                {
                    body.position = smoothTarget;
                    smoothing = false;
                }
                return;
            }

            if (currentSquare == null)
                return;

            Vector3 restingPosition = GetRestingPosition(currentSquare);
            if (!boardSettlementPending && Mathf.Abs(body.position.y - restingPosition.y) <= BoardElevationTolerance)
                return;

            // XR finishes detach processing late in the frame. Re-applying the board pose here
            // prevents its final hand pose from leaving a released piece above or below the board.
            SnapToSquare(currentSquare);
            boardSettlementPending = false;
        }

        private void OnHoverEntered(HoverEnterEventArgs args) => SetTargetOutline(true);
        private void OnHoverExited(HoverExitEventArgs args) => SetTargetOutline(grabInteractable.isHovered || grabInteractable.isSelected);

        private void SetTargetOutline(bool targeted)
        {
            ChessLastMoveOutline outline = GetComponent<ChessLastMoveOutline>();
            if (targeted && outline == null)
                outline = gameObject.AddComponent<ChessLastMoveOutline>();
            outline?.SetTargeted(targeted);
        }

        private void OnGrabbed(SelectEnterEventArgs args)
        {
            SelectingTransform = args.interactorObject != null ? args.interactorObject.transform : null;
            SetTargetOutline(true);
            grabOriginSquare = currentSquare;
            holdDropPresentation = false;
            hasBoardBounds = ChessBoardSquare.TryGetBoardBounds(out boardBounds);
            ChessNetworkMoveCoordinator coordinator = ChessNetworkMoveCoordinator.Instance;
            if (coordinator != null && coordinator.IsOnline)
                moveAllowed = coordinator.BeginLocalGrab(this, args.interactorObject?.handedness ?? InteractorHandedness.None);
            else
                moveAllowed = ChessGameController.Instance == null || ChessGameController.Instance.BeginMove(this);
            boardSettlementPending = true;
            StopMotion();
            body.rotation = startingRotation;
        }

        private void OnReleased(SelectExitEventArgs args)
        {
            SelectingTransform = null;
            SetTargetOutline(grabInteractable.isHovered);
            if (args.isCanceled)
            {
                moveAllowed = false;
                ChessGameController.Instance?.CancelMove();
                ChessNetworkMoveCoordinator.Instance?.CancelLocalChaosCarry(this);
                if (!captured)
                    SnapBackToCurrentSquare();
                return;
            }

            ConfineToBoard();
            ChessBoardSquare destination = ChessBoardSquare.FindClosest(transform.position, MaximumSquareDropDistance);
            ChessNetworkMoveCoordinator coordinator = ChessNetworkMoveCoordinator.Instance;
            if (coordinator != null && coordinator.IsOnline)
            {
                if (!moveAllowed || destination == null)
                    PlayRejectedSound(destination);
                coordinator.SubmitReleasedMove(this, grabOriginSquare, destination, moveAllowed);
                return;
            }

            ChessGameController game = ChessGameController.Instance;
            if (!moveAllowed || destination == null)
            {
                PlayRejectedSound(destination);
                game?.CancelMove();
                SnapToSquare(grabOriginSquare ?? currentSquare ?? startingSquare);
                return;
            }

            if (game != null)
            {
                if (!game.TryMove(this, destination))
                {
                    PlayRejectedSound(destination);
                    SnapToSquare(grabOriginSquare ?? currentSquare ?? startingSquare);
                    return;
                }

                game.FinishMovePresentation();
                return;
            }
            else if (IsOccupiedByAnotherPiece(destination))
            {
                SnapToSquare(grabOriginSquare ?? currentSquare ?? startingSquare);
                return;
            }

            hasMoved |= destination != currentSquare;
            SnapToSquare(destination);
            game?.FinishMovePresentation();
        }

        // Putting a piece back on the square it came from is not a mistake, so it stays silent.
        private void PlayRejectedSound(ChessBoardSquare destination)
        {
            if (destination != null && destination == grabOriginSquare)
                return;

            ChessAudio.PlayAt(ChessSfx.Invalid, transform.position);
        }

        // Share the same limits between XR target calculation and release processing.
        internal Vector3 ConstrainHeldPosition(Vector3 position)
        {
            if (!hasBoardBounds)
                hasBoardBounds = ChessBoardSquare.TryGetBoardBounds(out boardBounds);
            if (!hasBoardBounds)
            {
                ChessBoardSquare fallbackSquare = grabOriginSquare ?? currentSquare ?? startingSquare;
                return fallbackSquare != null ? GetRestingPosition(fallbackSquare) : startingPosition;
            }

            float boardHeight = boardBounds.max.y + baseOffset;
            if (!float.IsFinite(position.x) || !float.IsFinite(position.y) || !float.IsFinite(position.z))
            {
                ChessBoardSquare fallback = grabOriginSquare ?? currentSquare ?? startingSquare;
                position = fallback != null ? GetRestingPosition(fallback) : startingPosition;
            }
            return new Vector3(
                Mathf.Clamp(position.x, boardBounds.min.x, boardBounds.max.x),
                Mathf.Clamp(position.y, boardHeight, boardHeight + maximumHeldLift),
                Mathf.Clamp(position.z, boardBounds.min.z, boardBounds.max.z));
        }

        private void ConfineToBoard()
        {
            Vector3 confined = ConstrainHeldPosition(transform.position);
            if (confined == transform.position)
                return;

            transform.position = confined;
            body.position = confined;
        }

        public void ResetToStart()
        {
            ClearCaptureEffect();
            if (!gameObject.activeSelf)
                gameObject.SetActive(true);

            StopMotion();
            hasMoved = false;
            captured = false;
            boardSettlementPending = false;
            smoothing = false;
            predictedSquare = null;
            holdDropPresentation = false;
            RestoreStartingAppearance();
            if (startingSquare != null)
                SnapToSquare(startingSquare);
            else
            {
                body.position = startingPosition;
                body.rotation = startingRotation;
            }
        }

        public void ResetToSquare(ChessBoardSquare square)
        {
            ResetToStart();
            if (square != null)
                SnapToSquare(square);
        }

        public void SetDropHold(bool hold)
        {
            holdDropPresentation = hold;
            if (!hold)
                predictedSquare = null;
        }

        public void PresentPredictedDrop(ChessBoardSquare destination)
        {
            predictedSquare = destination;
            holdDropPresentation = true;
            smoothing = false;
            boardSettlementPending = false;
            if (destination == null)
                return;

            StopMotion();
            body.position = GetRestingPosition(destination);
            body.rotation = startingRotation;
        }

        public void SnapBackToCurrentSquare()
        {
            holdDropPresentation = false;
            predictedSquare = null;
            smoothing = false;
            boardSettlementPending = true;
            SnapToSquare(currentSquare ?? grabOriginSquare ?? startingSquare);
        }

        public void CancelSelectionAndSnapBack()
        {
            if (grabInteractable != null && grabInteractable.isSelected && grabInteractable.interactionManager != null)
                grabInteractable.interactionManager.CancelInteractableSelection((IXRSelectInteractable)grabInteractable);
            if (!captured)
                SnapBackToCurrentSquare();
        }

        public void ApplyAuthoritativeState(ChessBoardSquare square, ChessPieceType type, bool moved, bool isCaptured)
        {
            bool localPrediction = holdDropPresentation;
            holdDropPresentation = false;
            predictedSquare = null;
            smoothing = false;
            boardSettlementPending = true;
            if (isCaptured)
            {
                if (pieceType != startingPieceType && type == startingPieceType)
                    RestoreStartingAppearance();
                hasMoved = moved;
                currentSquare = null;
                if (!captured)
                    Capture(present: false);
                else if (gameObject.activeSelf)
                    gameObject.SetActive(false);
                return;
            }

            if (captured || !gameObject.activeSelf)
            {
                ClearCaptureEffect();
                captured = false;
                gameObject.SetActive(true);
            }

            if (type == startingPieceType)
            {
                if (pieceType != startingPieceType)
                    RestoreStartingAppearance();
            }
            else if (pieceType != type)
            {
                PromoteTo(type);
            }

            hasMoved = moved;
            if (square == null)
                return;
            if (localPrediction)
                SnapToSquare(square);
            else
                BeginSmoothTo(square);
        }

        private void BeginSmoothTo(ChessBoardSquare square)
        {
            Vector3 target = GetRestingPosition(square);
            if (Vector3.Distance(body.position, target) <= 0.02f)
            {
                SnapToSquare(square);
                return;
            }

            currentSquare = square;
            smoothTarget = target;
            smoothing = true;
            boardSettlementPending = false;
            StopMotion();
            body.rotation = startingRotation;
        }

        private void MoveVisual(Vector3 target, float sharpness)
        {
            StopMotion();
            float blend = 1f - Mathf.Exp(-Time.deltaTime * sharpness);
            body.position = Vector3.Lerp(body.position, target, blend);
            body.rotation = startingRotation;
        }

        public void SetTurnEnabled(bool enabled)
        {
            if (grabInteractable != null && !captured)
                grabInteractable.enabled = enabled;
        }

        public ChessCaptureEffect Capture(bool present)
        {
            if (captured)
                return null;

            if (present && !SuppressCaptureEffects)
            {
                Vector3 restingPosition = currentSquare != null ? GetRestingPosition(currentSquare) : transform.position;
                captureEffect = ChessCaptureEffect.Hold(transform, restingPosition);
            }

            if (grabInteractable != null && grabInteractable.isSelected && grabInteractable.interactionManager != null)
                grabInteractable.interactionManager.CancelInteractableSelection((IXRSelectInteractable)grabInteractable);
            captured = true;
            currentSquare = null;
            boardSettlementPending = false;
            StopMotion();
            gameObject.SetActive(false);
            return captureEffect;
        }

        public void MoveToSquare(ChessBoardSquare square, bool markMoved = true)
        {
            if (square == null)
                return;

            if (markMoved && square != currentSquare)
                hasMoved = true;
            SnapToSquare(square);
            boardSettlementPending = true;
        }

        public void PromoteTo(ChessPieceType promotedType)
        {
            if (startingPieceType != ChessPieceType.Pawn || promotedType == ChessPieceType.Pawn || promotedType == ChessPieceType.King)
                return;

            pieceType = promotedType;
            SetPromotionAppearance(promotedType);
            baseOffset = CalculateBaseOffset();
            UpdateColliderToVisibleModel();
            SnapToSquare(currentSquare);
        }

        private bool IsOccupiedByAnotherPiece(ChessBoardSquare square)
        {
            foreach (ChessPieceInteractable piece in ActivePieces)
            {
                if (piece != this && piece.currentSquare == square)
                    return true;
            }

            return false;
        }

        private void AssignStableId()
        {
            if (startingSquare == null)
                return;

            int file = startingSquare.FileIndex;
            if (pieceColor == ChessPieceColor.White)
                PieceId = (byte)(startingSquare.RankIndex == 0 ? file : 8 + file);
            else
                PieceId = (byte)(startingSquare.RankIndex == 7 ? 24 + file : 16 + file);
        }

        private void SnapToSquare(ChessBoardSquare square)
        {
            if (square == null)
                return;

            Vector3 restingPosition = GetRestingPosition(square);
            StopMotion();
            body.position = restingPosition;
            body.rotation = startingRotation;
            currentSquare = square;
        }

        private void StopMotion()
        {
            if (body.isKinematic)
                return;

            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
        }

        private Vector3 GetRestingPosition(ChessBoardSquare square)
        {
            Collider squareCollider = square.GetComponent<Collider>();
            float squareTop = squareCollider != null
                ? squareCollider.bounds.max.y
                : square.Center.y;

            return new Vector3(square.Center.x, squareTop + baseOffset, square.Center.z);
        }

        private void RestoreStartingAppearance()
        {
            pieceType = startingPieceType;
            if (usesOptionalVisuals && ChessPieceVisualCatalog.TryApply(this, pieceColor, startingPieceType))
            {
                baseOffset = CalculateBaseOffset();
                UpdateColliderToVisibleModel();
                return;
            }

            if (startingRenderers != null)
            {
                foreach (Renderer renderer in startingRenderers)
                    renderer.enabled = true;
            }

            if (promotionModelsRoot != null)
                promotionModelsRoot.gameObject.SetActive(false);

            baseOffset = CalculateBaseOffset();
            UpdateColliderToVisibleModel();
        }

        private void SetPromotionAppearance(ChessPieceType promotedType)
        {
            if (usesOptionalVisuals && ChessPieceVisualCatalog.TryApply(this, pieceColor, promotedType))
                return;

            if (promotionModelsRoot == null)
                return;

            foreach (Renderer renderer in startingRenderers)
                renderer.enabled = false;

            promotionModelsRoot.gameObject.SetActive(true);
            foreach (Transform option in promotionModelsRoot)
                option.gameObject.SetActive(string.Equals(option.name, promotedType.ToString(), System.StringComparison.OrdinalIgnoreCase));
        }

        private void UpdateColliderToVisibleModel()
        {
            List<Renderer> renderers = GetVisibleRenderers();
            CapsuleCollider capsule = GetComponent<CapsuleCollider>();
            if (renderers.Count == 0 || capsule == null)
                return;

            Bounds bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Count; i++)
                bounds.Encapsulate(renderers[i].bounds);

            float scale = Mathf.Max(0.0001f, transform.lossyScale.x);
            capsule.center = transform.InverseTransformPoint(bounds.center);
            capsule.height = bounds.size.y / scale;
            capsule.radius = Mathf.Max(bounds.size.x, bounds.size.z) * 0.52f / scale;
        }

        private float CalculateBaseOffset()
        {
            List<Renderer> renderers = GetVisibleRenderers();
            if (renderers.Count == 0)
                return 0f;

            Bounds bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Count; i++)
                bounds.Encapsulate(renderers[i].bounds);

            return transform.position.y - bounds.min.y;
        }

        private List<Renderer> GetVisibleRenderers()
        {
            List<Renderer> visible = new List<Renderer>();
            foreach (Renderer renderer in GetComponentsInChildren<Renderer>())
            {
                if (renderer.enabled)
                    visible.Add(renderer);
            }

            return visible;
        }
    }
}
