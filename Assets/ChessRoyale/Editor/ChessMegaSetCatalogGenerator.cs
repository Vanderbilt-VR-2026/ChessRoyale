using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace ChessRoyale.Editor
{
    [InitializeOnLoad]
    public static class ChessMegaSetCatalogGenerator
    {
        private const string PackRoot = "Assets/Chess MEGA-pack/prefabs/pieces/LowPoly1";
        private const string CatalogPath = "Assets/ChessRoyale/Resources/LocalChessPieceVisualCatalog.asset";
        private const string WhiteMaterialPath = "Assets/ChessRoyale/Materials/RoyalWhite.mat";
        private const string BlackMaterialPath = "Assets/ChessRoyale/Materials/RoyalBlack.mat";

        static ChessMegaSetCatalogGenerator()
        {
            EditorApplication.delayCall += GenerateIfAvailable;
        }

        [MenuItem("Tools/Chess Royale/Refresh Local Chess Piece Visuals")]
        public static void GenerateIfAvailable()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                return;

            var entries = new List<ChessPieceVisualCatalog.Entry>();
            foreach (ChessPieceColor color in System.Enum.GetValues(typeof(ChessPieceColor)))
            {
                foreach (ChessPieceType type in System.Enum.GetValues(typeof(ChessPieceType)))
                {
                    string piece = type.ToString().ToLowerInvariant();
                    // The pack's unnumbered prefabs use Dark Wood; " 1" uses Light Oak.
                    string colorSuffix = color == ChessPieceColor.White ? " 1" : string.Empty;
                    string path = $"{PackRoot}/{piece}LowPoly1{colorSuffix}.prefab";
                    GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                    if (prefab == null)
                    {
                        Debug.LogWarning($"Chess Royale: local piece visual was not found at {path}");
                        return;
                    }

                    entries.Add(new ChessPieceVisualCatalog.Entry
                    {
                        color = color,
                        type = type,
                        prefab = prefab,
                    });
                }
            }

            ChessPieceVisualCatalog catalog = AssetDatabase.LoadAssetAtPath<ChessPieceVisualCatalog>(CatalogPath);
            if (catalog == null)
            {
                catalog = ScriptableObject.CreateInstance<ChessPieceVisualCatalog>();
                AssetDatabase.CreateAsset(catalog, CatalogPath);
            }

            Material whiteMaterial = AssetDatabase.LoadAssetAtPath<Material>(WhiteMaterialPath);
            Material blackMaterial = AssetDatabase.LoadAssetAtPath<Material>(BlackMaterialPath);
            if (whiteMaterial == null || blackMaterial == null)
            {
                Debug.LogWarning("Chess Royale: piece materials are missing, so the local Mega Set catalog was not refreshed.");
                return;
            }

            catalog.Configure(entries.ToArray(), whiteMaterial, blackMaterial);
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();
            Debug.Log("Chess Royale: refreshed local Chess Mega Set visuals (LowPoly1, Light Oak vs Dark Wood).");
        }
    }
}
