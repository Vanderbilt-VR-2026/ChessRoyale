using System.Collections.Generic;
using UnityEngine;

namespace ChessRoyale
{
    // Uses one imported model per role for both sides, including pawn promotions.
    internal static class ChessPalaceVisuals
    {
        private const string ResourceFolder = "PalaceChess/";
        private static readonly string[] PartSuffixes = { "", "Sword", "SwingArm" };
        private static readonly string[] PartNames = { "Palace Body", "Palace Sword", "Palace SwingArm" };
        private static readonly Dictionary<(ChessPieceType, ChessPieceColor, string), Material[]> Palettes = new();

        internal static bool TryReplace(
            Transform root, ChessPieceType type, ChessPieceColor color,
            Renderer[] originals, out Renderer[] replacement, float worldHeight = 0f)
        {
            replacement = null;
            if (originals.Length == 0)
                return false;

            var parts = new MeshFilter[PartSuffixes.Length];
            var palettes = new Material[parts.Length][];
            Bounds current = default;
            for (int i = 0; i < parts.Length; i++)
            {
                string suffix = PartSuffixes[i];
                GameObject model = Resources.Load<GameObject>(ResourceFolder + type + suffix);
                MeshFilter part = model != null ? model.GetComponentInChildren<MeshFilter>() : null;
                if (part == null || part.sharedMesh == null || !part.TryGetComponent(out MeshRenderer renderer) ||
                    !TryGetPalette(type, color, suffix, renderer, out palettes[i]))
                    return false;

                parts[i] = part;
                Bounds bounds = part.sharedMesh.bounds;
                if (i == 0)
                    current = bounds;
                else
                    current.Encapsulate(bounds);
            }

            // Some promotion options are inactive at load, so compute their bounds
            // from the source mesh and transforms instead of querying Renderer.bounds.
            Bounds previous = default;
            bool foundMesh = false;
            foreach (Renderer original in originals)
            {
                if (!original.TryGetComponent(out MeshFilter source) || source.sharedMesh == null)
                    continue;

                Bounds bounds = source.sharedMesh.bounds;
                Matrix4x4 toRoot = root.worldToLocalMatrix * source.transform.localToWorldMatrix;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 point = new(
                        (i & 1) == 0 ? bounds.min.x : bounds.max.x,
                        (i & 2) == 0 ? bounds.min.y : bounds.max.y,
                        (i & 4) == 0 ? bounds.min.z : bounds.max.z);
                    point = toRoot.MultiplyPoint3x4(point);
                    if (foundMesh)
                        previous.Encapsulate(point);
                    else
                        previous = new Bounds(point, Vector3.zero);
                    foundMesh = true;
                }
            }

            if (!foundMesh || previous.size.y <= 0f || current.size.y <= 0f)
                return false;

            float targetHeight = worldHeight > 0f
                ? worldHeight / Mathf.Max(0.0001f, Mathf.Abs(root.lossyScale.y))
                : previous.size.y;
            float scale = targetHeight / current.size.y;
            GameObject visual = new("Palace " + type);
            visual.transform.SetParent(root, false);
            visual.transform.localScale = Vector3.one * scale;
            visual.transform.localPosition = new Vector3(
                previous.center.x - current.center.x * scale,
                previous.min.y - current.min.y * scale,
                previous.center.z - current.center.z * scale);
            replacement = new Renderer[parts.Length];
            for (int i = 0; i < parts.Length; i++)
            {
                MeshFilter source = parts[i];
                GameObject part = new(PartNames[i]);
                part.transform.SetParent(visual.transform, false);
                part.AddComponent<MeshFilter>().sharedMesh = source.sharedMesh;
                MeshRenderer renderer = part.AddComponent<MeshRenderer>();
                renderer.sharedMaterials = palettes[i];
                replacement[i] = renderer;
            }

            foreach (Renderer original in originals)
                original.enabled = false;
            return true;
        }

        private static bool TryGetPalette(
            ChessPieceType type, ChessPieceColor color, string part, MeshRenderer renderer, out Material[] palette)
        {
            if (Palettes.TryGetValue((type, color, part), out palette))
                return true;

            // The reference materials provide explicit URP Lit shader and player build references.
            Material stone = Resources.Load<Material>(ResourceFolder +
                (color == ChessPieceColor.White ? "Ivory" : "Slate"));
            Material trim = Resources.Load<Material>(ResourceFolder +
                (color == ChessPieceColor.White ? "IvoryTrim" : "SlateTrim"));
            Material brass = Resources.Load<Material>(ResourceFolder + "Brass");
            Material detail = Resources.Load<Material>(ResourceFolder + "Detail");
            if (stone == null || trim == null || brass == null || detail == null)
                return false;

            Material[] imported = renderer.sharedMaterials;
            palette = new Material[imported.Length];
            for (int i = 0; i < imported.Length; i++)
            {
                palette[i] = imported[i]?.name switch
                {
                    "PalaceStone" => stone,
                    "PalaceTrim" => trim,
                    "PalaceBrass" => brass,
                    "PalaceDetail" => detail,
                    _ => null
                };
                if (palette[i] == null)
                    return false;
            }

            Palettes.Add((type, color, part), palette);
            return true;
        }
    }
}
