using UnityEditor;
using UnityEngine;

namespace ChessRoyale.Editor
{
    /// <summary>
    /// Compatibility stub for the retired scene generator.
    ///
    /// The original implementation created a new empty scene and saved it over the
    /// version-controlled ChessRoyaleVR scene. That would now erase the multiplayer,
    /// avatar, game-variant, and Chaos setup, so rebuilding the scene is intentionally
    /// no longer supported.
    /// </summary>
    public static class ChessRoyaleSceneBuilder
    {
        private const string ScenePath = "Assets/ChessRoyale/Scenes/ChessRoyaleVR.unity";

        [MenuItem("Tools/Chess Royale/Build VR Scene (Retired)")]
        public static void BuildScene()
        {
            const string message =
                "The legacy scene builder has been retired because it replaced the current game scene " +
                "with an empty, legacy-generated scene.\n\n" +
                "Open the version-controlled scene instead:\n" + ScenePath + "\n\n" +
                "Use the focused Chess Royale tools only when you intentionally need to update a " +
                "specific subsystem.";

            Debug.LogWarning($"ChessRoyale: {message}");
            EditorUtility.DisplayDialog("VR Scene Builder Retired", message, "OK");
        }
    }
}
