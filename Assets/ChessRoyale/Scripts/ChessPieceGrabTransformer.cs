using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Attachment;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Transformers;

namespace ChessRoyale
{
    // Resolve far dragging from the physical ray, never from an attachment point that can move itself.
    public sealed class ChessPieceGrabTransformer : XRGeneralGrabTransformer
    {
        private ChessPieceInteractable piece;
        private Transform miniatureBoard;
        private float miniatureSurface;
        private bool aimInitialized;
        private Vector3 initialAim;
        private Vector3 initialPiecePosition;
        private Vector3 lastSafePosition;
        private Vector3 smoothedPosition;
        private Plane dragPlane;
        private float initialRayDistance;
        private bool previousBoardMode;
        private int lastSmoothFrame = -1;
        private int lastStickFrame = -1;
        private IXRSelectInteractor selectingInteractor;
        private bool farGrab;
        private bool acceptedRayKnown;
        private Vector3 acceptedRayPosition;
        private Quaternion acceptedRayRotation;
        private int lastWeightFrame = -1;
        private Vector3 weightedPosition;
        private Vector3 miniatureAim;
        private const float MiniatureDragGain = 0.8f;
        private const float MiniatureResponse = 20f;
        private const float MiniatureDeadZone = 0.0015f;
        private const float ImmersiveDragGain = 0.65f;
        private const float ImmersiveResponse = 18f;
        private const float FullSizeStickSpeed = 4.5f;
        private const float MiniatureStickSpeed = 0.20f;

        internal void ConfigureMiniature(Transform board, float surface)
        {
            miniatureBoard = board;
            miniatureSurface = surface;
        }

        public override void OnGrab(XRGrabInteractable grabInteractable)
        {
            base.OnGrab(grabInteractable);
            aimInitialized = false;
            selectingInteractor = null;
            acceptedRayKnown = false;
            smoothedPosition = grabInteractable.transform.position;
            lastSmoothFrame = -1;
            lastStickFrame = -1;
            lastSafePosition = grabInteractable.transform.position;
            weightedPosition = lastSafePosition;
            lastWeightFrame = -1;
        }

        public override void OnLink(XRGrabInteractable grabInteractable)
        {
            base.OnLink(grabInteractable);
            piece = grabInteractable.GetComponent<ChessPieceInteractable>();
            allowOneHandedScaling = false;
            allowTwoHandedScaling = false;
        }

        public override void Process(XRGrabInteractable grabInteractable,
            XRInteractionUpdateOrder.UpdatePhase updatePhase, ref Pose targetPose, ref Vector3 localScale)
        {
            if (piece == null && miniatureBoard == null)
                return;

            Transform rayOrigin = GetRayOrigin(grabInteractable);
            if (miniatureBoard != null)
            {
                if (rayOrigin == null)
                    base.Process(grabInteractable, updatePhase, ref targetPose, ref localScale);

                UpdateMiniaturePose(rayOrigin, grabInteractable.transform.position, ref targetPose);
                return;
            }

            ProcessFullSizeGrab(grabInteractable, updatePhase, rayOrigin, ref targetPose, ref localScale);
        }

        private Transform GetRayOrigin(XRGrabInteractable grabInteractable)
        {
            Transform rayOrigin = null;
            if (grabInteractable.interactorsSelecting.Count > 0)
            {
                var interactor = grabInteractable.interactorsSelecting[0];
                if (!ReferenceEquals(selectingInteractor, interactor))
                {
                    selectingInteractor = interactor;
                    aimInitialized = false;
                    acceptedRayKnown = false;
                    if (interactor is NearFarInteractor nf)
                    {
                        farGrab = nf.interactionAttachController.hasOffset ||
                            nf.selectionRegion.Value == NearFarInteractor.Region.Far;
                    }
                    else
                        farGrab = interactor is XRRayInteractor;
                }
                // Lock the source for this selection. An attachment anchor changing its offset
                // must never switch a held chess piece back into velocity-driven XR movement.
                if (farGrab && interactor is NearFarInteractor nearFar)
                    rayOrigin = nearFar.farInteractionCaster?.castOrigin;
                else if (farGrab && interactor is XRRayInteractor rayInteractor)
                    rayOrigin = rayInteractor.rayOriginTransform;
            }
            return rayOrigin;
        }

        private void UpdateMiniaturePose(Transform rayOrigin, Vector3 piecePosition, ref Pose targetPose)
        {
            if (rayOrigin != null)
            {
                Ray ray = new Ray(rayOrigin.position, rayOrigin.forward);
                if (!aimInitialized)
                {
                    initialPiecePosition = piecePosition;
                    initialRayDistance = Mathf.Max(0.05f, Vector3.Dot(piecePosition - ray.origin, ray.direction));
                    initialAim = ray.GetPoint(initialRayDistance);
                    miniatureAim = initialAim;
                    float incidence = Vector3.Dot(miniatureBoard.up, ray.direction);
                    // A shallow intersection amplifies controller noise on the tiny squares.
                    Vector3 normal = miniatureBoard.up - ray.direction * Mathf.Max(0f, incidence + 0.55f);
                    dragPlane = new Plane(normal, initialAim);
                    aimInitialized = true;
                }

                // Keep the last valid aim when the ray leaves the plane instead of jumping
                // between two projections with different depths.
                if (dragPlane.Raycast(ray, out float distance) && distance <= 4f)
                    miniatureAim = ray.GetPoint(distance);
                NudgeDragAnchor(rayOrigin, MiniatureStickSpeed);
                targetPose.position = initialPiecePosition + (miniatureAim - initialAim) * MiniatureDragGain;
            }

            Vector3 local = miniatureBoard.InverseTransformPoint(targetPose.position);
            local.y = rayOrigin != null ? miniatureSurface + 0.025f
                : Mathf.Clamp(local.y, miniatureSurface + 0.012f, miniatureSurface + 0.14f);
            if (lastSmoothFrame != Time.frameCount)
            {
                Vector3 previous = miniatureBoard.InverseTransformPoint(smoothedPosition);
                Vector3 delta = local - previous;
                Vector2 planarDelta = new Vector2(delta.x, delta.z);
                float distance = planarDelta.magnitude;
                float movement = distance > MiniatureDeadZone ? 1f - MiniatureDeadZone / distance : 0f;
                delta.x *= movement;
                delta.z *= movement;
                float blend = 1f - Mathf.Exp(-MiniatureResponse * Time.unscaledDeltaTime);
                smoothedPosition = miniatureBoard.TransformPoint(previous + delta * blend);
                lastSmoothFrame = Time.frameCount;
            }
            targetPose.position = smoothedPosition;
        }

        private void ProcessFullSizeGrab(XRGrabInteractable grabInteractable,
            XRInteractionUpdateOrder.UpdatePhase updatePhase, Transform rayOrigin, ref Pose targetPose, ref Vector3 localScale)
        {
            if (rayOrigin == null)
            {
                // Only true near grabs use the general XR transformer.
                base.Process(grabInteractable, updatePhase, ref targetPose, ref localScale);
                aimInitialized = false;
                targetPose.position = piece.ConstrainHeldPosition(targetPose.position);
                targetPose.position = ApplyChaosWeight(targetPose.position);
                lastSafePosition = targetPose.position;
                return;
            }

            // Ignore sub-threshold tracking noise without integrating it into the drag anchor.
            if (!acceptedRayKnown || Vector3.Distance(acceptedRayPosition, rayOrigin.position) > 0.005f ||
                Quaternion.Angle(acceptedRayRotation, rayOrigin.rotation) > 0.25f)
            {
                acceptedRayPosition = rayOrigin.position;
                acceptedRayRotation = rayOrigin.rotation;
                acceptedRayKnown = true;
            }
            Ray ray = new Ray(acceptedRayPosition, acceptedRayRotation * Vector3.forward);
            bool onBoard = ChessViewToggle.Instance != null && ChessViewToggle.Instance.Mode == ChessViewToggle.ViewMode.Board;
            if (!aimInitialized || previousBoardMode != onBoard)
            {
                initialPiecePosition = piece.ConstrainHeldPosition(piece.transform.position);
                initialRayDistance = Mathf.Clamp(Vector3.Dot(initialPiecePosition - ray.origin, ray.direction), 0.25f, 35f);
                initialAim = ray.GetPoint(initialRayDistance);
                // Start the drag surface at the point the ray actually picked, not at the
                // board surface beyond it. Edge/corner pieces can otherwise project off-board.
                Vector3 normal = ray.direction.y < -0.15f ? Vector3.up
                    : Vector3.up - ray.direction * (ray.direction.y + 0.5f);
                dragPlane = new Plane(normal, initialAim);
                lastSafePosition = smoothedPosition = initialPiecePosition;
                lastSmoothFrame = -1;
                previousBoardMode = onBoard;
                aimInitialized = true;
            }

            // Ray aim may leave the board while a piece is held. Only the final piece position
            // is bounded; rejecting the ray itself freezes dragging near edge squares.
            Vector3 aim = dragPlane.Raycast(ray, out float distance) && distance <= 35f
                ? ray.GetPoint(distance) : ray.GetPoint(initialRayDistance);

            NudgeDragAnchor(rayOrigin, FullSizeStickSpeed);
            float gain = onBoard ? 1f : ImmersiveDragGain;
            Vector3 desired = initialPiecePosition + (aim - initialAim) * gain;
            desired.y = initialPiecePosition.y + 0.2f;
            Vector3 bounded = piece.ConstrainHeldPosition(desired);
            // Keep the drag anchor at the boundary rather than accumulating an invisible
            // overshoot that the player would have to undo before the piece moves inward again.
            initialPiecePosition += new Vector3(bounded.x - desired.x, 0f, bounded.z - desired.z);
            desired = bounded;
            if (lastSmoothFrame != Time.frameCount)
            {
                Vector3 next = onBoard ? desired : Vector3.Lerp(smoothedPosition, desired,
                    1f - Mathf.Exp(-ImmersiveResponse * Time.unscaledDeltaTime));
                smoothedPosition = Vector3.MoveTowards(smoothedPosition, next,
                    (onBoard ? 12f : 8f) * Time.unscaledDeltaTime);
                lastSmoothFrame = Time.frameCount;
            }
            lastSafePosition = piece.ConstrainHeldPosition(smoothedPosition);
            lastSafePosition = ApplyChaosWeight(lastSafePosition);
            targetPose.position = lastSafePosition;
        }

        // During a ray grab XRI gives the grabbing hand's stick to its attach controller.
        // Use that input for board-plane movement alongside the physical ray.
        private void NudgeDragAnchor(Transform rayOrigin, float speed)
        {
            if (lastStickFrame == Time.frameCount)
                return;
            lastStickFrame = Time.frameCount;

            if (selectingInteractor is not NearFarInteractor interactor ||
                interactor.interactionAttachController is not InteractionAttachController attach ||
                !attach.useManipulationInput || !attach.manipulationInput.TryReadValue(out Vector2 input))
                return;

            const float deadZone = 0.2f;
            float magnitude = input.magnitude;
            if (magnitude <= deadZone)
                return;

            Camera view = Camera.main;
            Vector3 forward = Vector3.ProjectOnPlane(view != null ? view.transform.forward : rayOrigin.forward, Vector3.up);
            if (forward.sqrMagnitude < 0.001f)
                return;
            forward.Normalize();
            Vector3 right = Vector3.Cross(Vector3.up, forward);
            Vector2 direction = input / magnitude;
            float amount = Mathf.InverseLerp(deadZone, 1f, magnitude);
            initialPiecePosition += (right * direction.x + forward * direction.y) *
                (amount * speed * Time.unscaledDeltaTime);
        }

        private Vector3 ApplyChaosWeight(Vector3 desired)
        {
            ChessGameController game = ChessGameController.Instance;
            if (game == null || !game.IsChaosMode || piece == null)
                return desired;

            if (lastWeightFrame != Time.frameCount)
            {
                float speed = ChessModePolicies.Interaction(game.GameplayMode).MaximumFollowSpeed(piece.PieceType);
                weightedPosition = Vector3.MoveTowards(weightedPosition, desired, speed * Time.unscaledDeltaTime);
                lastWeightFrame = Time.frameCount;
            }
            return piece.ConstrainHeldPosition(weightedPosition);
        }
    }
}
