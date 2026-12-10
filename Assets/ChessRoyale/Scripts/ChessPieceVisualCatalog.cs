using System;
using UnityEngine;

namespace ChessRoyale
{
    /// <summary>
    /// Optional local visual library generated when the separately licensed Chess Mega Set exists.
    /// Clean checkouts without the Asset Store package continue using the tracked fallback shapes.
    /// </summary>
    public sealed class ChessPieceVisualCatalog : ScriptableObject
    {
        private const string ResourceName = "LocalChessPieceVisualCatalog";
        private const string VisualName = "Mega Set Visual";

        [Serializable]
        public struct Entry
        {
            public ChessPieceColor color;
            public ChessPieceType type;
            public GameObject prefab;
        }

        [SerializeField] private Entry[] entries = Array.Empty<Entry>();
        [SerializeField] private Material whiteMaterial;
        [SerializeField] private Material blackMaterial;

        private static ChessPieceVisualCatalog instance;

        public static bool TryApply(ChessPieceInteractable piece, ChessPieceColor color, ChessPieceType type)
        {
            if (piece == null)
                return false;

            if (instance == null)
                instance = Resources.Load<ChessPieceVisualCatalog>(ResourceName);
            GameObject source = instance != null ? instance.Find(color, type) : null;
            if (source == null || !TryGetTargetBounds(piece.transform, type, out Bounds target))
                return false;

            Transform oldVisual = piece.transform.Find(VisualName);
            if (oldVisual != null)
            {
                oldVisual.gameObject.SetActive(false);
                Destroy(oldVisual.gameObject);
            }

            DisableLegacyRenderers(piece.transform);
            GameObject visual = Instantiate(source, piece.transform);
            visual.name = VisualName;
            visual.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);

            foreach (Collider collider in visual.GetComponentsInChildren<Collider>(true))
                collider.enabled = false;
            foreach (Rigidbody body in visual.GetComponentsInChildren<Rigidbody>(true))
            {
                body.isKinematic = true;
                body.detectCollisions = false;
            }

            Renderer[] renderers = visual.GetComponentsInChildren<Renderer>(true);
            Material pieceMaterial = color == ChessPieceColor.White
                ? instance.whiteMaterial
                : instance.blackMaterial;
            if (pieceMaterial != null)
            {
                foreach (Renderer renderer in renderers)
                    renderer.sharedMaterial = pieceMaterial;
            }

            if (!TryGetBounds(renderers, out Bounds sourceBounds) || sourceBounds.size.y <= 0.0001f)
            {
                Destroy(visual);
                return false;
            }

            float scale = target.size.y / sourceBounds.size.y * VisualScale(type);
            visual.transform.localScale *= scale;
            if (!TryGetBounds(renderers, out sourceBounds))
                return false;

            Vector3 correction = new Vector3(
                target.center.x - sourceBounds.center.x,
                target.min.y - sourceBounds.min.y,
                target.center.z - sourceBounds.center.z);
            visual.transform.position += correction;
            return true;
        }

        private static float VisualScale(ChessPieceType type)
        {
            return type switch
            {
                ChessPieceType.Queen => 1.3f,
                ChessPieceType.King => 1.4f,
                _ => 1f,
            };
        }

        public void Configure(Entry[] value, Material white, Material black)
        {
            entries = value ?? Array.Empty<Entry>();
            whiteMaterial = white;
            blackMaterial = black;
        }

        private GameObject Find(ChessPieceColor color, ChessPieceType type)
        {
            foreach (Entry entry in entries)
            {
                if (entry.color == color && entry.type == type)
                    return entry.prefab;
            }

            return null;
        }

        private static bool TryGetTargetBounds(Transform root, ChessPieceType type, out Bounds bounds)
        {
            Transform promotionRoot = root.Find("Promotion Models");
            if (promotionRoot != null)
            {
                foreach (Transform option in promotionRoot)
                {
                    if (string.Equals(option.name, type.ToString(), StringComparison.OrdinalIgnoreCase)
                        && TryGetBounds(option.GetComponentsInChildren<Renderer>(true), out bounds))
                        return true;
                }
            }

            Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
            Renderer[] legacy = Array.FindAll(renderers, renderer =>
                renderer != null
                && (promotionRoot == null || !renderer.transform.IsChildOf(promotionRoot))
                && !IsMegaVisual(renderer.transform, root));
            return TryGetBounds(legacy, out bounds);
        }

        private static void DisableLegacyRenderers(Transform root)
        {
            Transform promotionRoot = root.Find("Promotion Models");
            if (promotionRoot != null)
                promotionRoot.gameObject.SetActive(false);

            foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                if (renderer != null && !IsMegaVisual(renderer.transform, root))
                    renderer.enabled = false;
            }
        }

        private static bool IsMegaVisual(Transform candidate, Transform root)
        {
            Transform current = candidate;
            while (current != null && current != root)
            {
                if (current.name == VisualName)
                    return true;
                current = current.parent;
            }

            return false;
        }

        private static bool TryGetBounds(Renderer[] renderers, out Bounds bounds)
        {
            bounds = default;
            bool found = false;
            foreach (Renderer renderer in renderers)
            {
                if (renderer == null)
                    continue;
                if (!found)
                {
                    bounds = renderer.bounds;
                    found = true;
                }
                else
                {
                    bounds.Encapsulate(renderer.bounds);
                }
            }

            return found;
        }
    }
}
