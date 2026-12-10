using System.Collections.Generic;
using UnityEngine;

namespace ChessRoyale
{
    // The actor is independent of the chess piece, whose logical move has already been accepted.
    public sealed class ChessCaptureAttack : MonoBehaviour
    {
        private const float Arrival = 0.42f;
        private const float Windup = 0.70f;
        private const float Contact = 0.99f;
        private const float Duration = 1.25f;

        private readonly List<Renderer> hiddenRenderers = new List<Renderer>();
        private ChessCaptureEffect victim;
        private Transform fighter;
        private Transform sword;
        private Transform swingArm;
        private Vector3 armRestPosition;
        private Quaternion armRestRotation;
        private Vector3 shoulder;
        private Vector3 palm;
        private Vector3 swordRestPosition;
        private Quaternion swordRestRotation;
        private Vector3 swordGrip;
        private Vector3 impactPoint;
        private Quaternion restingRotation;
        private Vector3 origin;
        private Vector3 approach;
        private Vector3 destination;
        private Vector3 direction;
        private float height;
        private float feetOffset;
        private float elapsed;

        public float TimeUntilImpact => Mathf.Max(0f, Contact - elapsed);

        public static ChessCaptureAttack Play(Transform parent, ChessPieceInteractable attacker,
            ChessBoardSquare target, ChessBoardSquare landing, ChessCaptureEffect victim)
        {
            if (attacker.CurrentSquare == null || target == null || landing == null || victim == null)
                return null;

            Transform equippedSword = null;
            foreach (MeshRenderer renderer in attacker.GetComponentsInChildren<MeshRenderer>())
            {
                if (renderer.enabled && renderer.name == "Palace Sword")
                {
                    equippedSword = renderer.transform;
                    break;
                }
            }

            if (equippedSword == null)
                return null;

            var host = new GameObject("Chess Capture Attack");
            host.transform.SetParent(parent, false);
            host.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            var attack = host.AddComponent<ChessCaptureAttack>();
            if (!attack.InitializeSword(attacker, target, landing, equippedSword, victim.ImpactPoint))
            {
                attack.Finish();
                return null;
            }

            attack.victim = victim;
            attack.PoseSword();
            return attack;
        }

        private bool InitializeSword(ChessPieceInteractable attacker, ChessBoardSquare target,
            ChessBoardSquare landing, Transform equippedSword, Vector3 targetCenter)
        {
            Transform model = equippedSword.parent;
            Bounds bounds = equippedSword.GetComponent<Renderer>().bounds;
            foreach (Renderer renderer in model.GetComponentsInChildren<Renderer>())
                bounds.Encapsulate(renderer.bounds);

            origin = BoardSurface(attacker.CurrentSquare);
            Vector3 targetPosition = BoardSurface(target);
            destination = BoardSurface(landing);
            Vector3 travel = Vector3.ProjectOnPlane(targetPosition - origin, Vector3.up);
            if (bounds.size.y < 0.01f || travel.sqrMagnitude < 0.0001f)
                return false;

            impactPoint = targetCenter;
            height = bounds.size.y;
            direction = travel.normalized;
            restingRotation = model.rotation;
            feetOffset = model.position.y - bounds.min.y;
            Vector3 centerOffset = model.position - new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
            Vector3 horizontalOffset = Vector3.ProjectOnPlane(centerOffset, Vector3.up);
            origin += horizontalOffset;
            destination += horizontalOffset;

            fighter = Instantiate(model.gameObject, transform).transform;
            fighter.SetPositionAndRotation(model.position, model.rotation);
            fighter.localScale = model.lossyScale / transform.lossyScale.x;
            sword = fighter.Find("Palace Sword");
            swingArm = fighter.Find("Palace SwingArm");
            Bounds armBounds = swingArm.GetComponent<MeshFilter>().sharedMesh.bounds;
            armRestPosition = swingArm.localPosition;
            armRestRotation = swingArm.localRotation;
            // In each exported arm the sleeve is upper/rear and the mitten is lower/front.
            float side = Mathf.Sign(armBounds.center.x);
            shoulder = new Vector3(armBounds.center.x + side * armBounds.extents.x * 0.38f,
                armBounds.max.y - armBounds.size.y * 0.22f, armBounds.min.z + armBounds.size.z * 0.29f);
            palm = new Vector3(armBounds.center.x - side * armBounds.extents.x * 0.48f,
                armBounds.min.y + armBounds.size.y * 0.26f, armBounds.max.z - armBounds.size.z * 0.18f);
            swordRestPosition = sword.localPosition;
            swordRestRotation = sword.localRotation;
            Bounds swordBounds = sword.GetComponent<MeshFilter>().sharedMesh.bounds;
            swordGrip = swordBounds.center;
            swordGrip.y = swordBounds.max.y - swordBounds.size.y * 0.14f;
            float reach = swordBounds.size.y * sword.lossyScale.y * 0.76f + height * 0.17f;
            approach = targetPosition - direction * Mathf.Min(travel.magnitude * 0.65f, reach);

            HideRenderers(attacker);
            return true;
        }

        private void HideRenderers(ChessPieceInteractable attacker)
        {
            // Include inactive promotion models so an immediate promotion cannot reveal a second actor.
            foreach (Renderer renderer in attacker.GetComponentsInChildren<Renderer>(true))
            {
                if (renderer.forceRenderingOff)
                    continue;
                renderer.forceRenderingOff = true;
                hiddenRenderers.Add(renderer);
            }
        }

        private static Vector3 BoardSurface(ChessBoardSquare square)
        {
            Vector3 center = square.Center;
            center.y = square.GetComponent<Collider>().bounds.max.y;
            return center;
        }

        private void Update()
        {
            elapsed += Time.deltaTime;
            PoseSword();
            if (elapsed >= Contact && victim != null)
            {
                victim.Impact(direction, true);
                victim = null;
            }

            if (elapsed >= Duration)
                Finish();
        }

        private void PoseSword()
        {
            float step = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, Arrival, elapsed));
            float raise = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(Arrival * 0.5f, Windup, elapsed));
            float strike = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(Windup, Contact, elapsed));
            float settle = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(Contact, Duration, elapsed));
            Quaternion facing = Quaternion.LookRotation(direction);
            Vector3 position = Vector3.Lerp(Vector3.Lerp(origin, approach, step), destination, settle);
            float lift = Mathf.Sin(step * Mathf.PI) * height * 0.12f;
            fighter.SetPositionAndRotation(position + Vector3.up * (feetOffset + lift),
                Quaternion.Slerp(restingRotation, facing, Mathf.Clamp01(step * 2f)));
            fighter.rotation = Quaternion.Slerp(
                fighter.rotation * Quaternion.Euler(Mathf.Lerp(-7f * raise, 12f, strike), 0f, 0f),
                restingRotation, settle);

            sword.localPosition = swordRestPosition;
            sword.localRotation = swordRestRotation;
            Vector3 hip = sword.TransformPoint(swordGrip);
            swingArm.localPosition = armRestPosition;
            swingArm.localRotation = armRestRotation;
            Vector3 shoulderWorld = swingArm.TransformPoint(shoulder);
            Vector3 restArm = swingArm.TransformPoint(palm) - shoulderWorld;
            Vector3 raisedArm = (Vector3.up * 0.72f + direction * 0.38f).normalized;
            Vector3 forwardArm = (direction - Vector3.up * 0.16f).normalized;
            Vector3 armDirection = Vector3.Slerp(Vector3.Slerp(restArm.normalized, raisedArm, raise),
                forwardArm, strike);
            armDirection = Vector3.Slerp(armDirection, restArm.normalized, settle);
            swingArm.rotation = Quaternion.FromToRotation(restArm, armDirection) * swingArm.rotation;
            swingArm.position += shoulderWorld - swingArm.TransformPoint(shoulder);
            Vector3 grip = Vector3.Lerp(hip, swingArm.TransformPoint(palm),
                Mathf.Max(raise, strike) * (1f - settle));
            Vector3 restingBlade = sword.TransformDirection(Vector3.down);
            Vector3 raisedBlade = (Vector3.up - direction * 0.75f).normalized;
            Vector3 swing = Vector3.Slerp(Vector3.Slerp(restingBlade, raisedBlade, raise),
                (impactPoint - grip).normalized, strike);
            swing = Vector3.Slerp(swing, restingBlade, settle);
            sword.rotation = Quaternion.FromToRotation(restingBlade, swing) * sword.rotation;
            sword.position += grip - sword.TransformPoint(swordGrip);
        }

        public void Finish(bool completeImpact = true)
        {
            if (victim != null)
            {
                if (completeImpact)
                    victim.Impact(direction, true);
                else
                    victim.Cancel();
            }
            victim = null;
            RestoreRenderers();
            gameObject.SetActive(false);
            Destroy(gameObject);
        }

        private void RestoreRenderers()
        {
            foreach (Renderer renderer in hiddenRenderers)
            {
                if (renderer != null)
                    renderer.forceRenderingOff = false;
            }
            hiddenRenderers.Clear();
        }

        private void OnDestroy()
        {
            RestoreRenderers();
            if (victim != null)
                victim.Cancel();
        }
    }
}
