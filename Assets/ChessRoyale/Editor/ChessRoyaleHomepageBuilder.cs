using System.IO;
using ChessRoyale.Home;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Unity.XR.CoreUtils;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace ChessRoyale.Editor
{
    /// <summary>
    /// Builds the palace homepage into MainMenu.unity: crimson hall, columns, arched window with light shafts,
    /// candles, chandelier, a chessboard on a plinth and three pieces that pick the game mode when moved.
    /// Everything lives under one root, uses asset materials (so shaders ship in the build) and only primitives
    /// plus a few generated textures. Run: Tools > Chess Royale > Build Homepage (Palace Menu).
    /// </summary>
    public static class ChessRoyaleHomepageBuilder
    {
        private const string ScenePath = "Assets/ChessRoyale/Scenes/MainMenu.unity";
        private const string RootName = "Homepage Palace";
        private const string MaterialDir = "Assets/ChessRoyale/Materials/Home";
        private const string TextureDir = "Assets/ChessRoyale/Textures/Home";
        private const string PieceDir = "Assets/Chess MEGA-pack/prefabs/pieces/LowPoly1";

        // Board: 8x8 squares, front edge nearest the player. File 0 is the player's left.
        private const float Square = 0.6f;
        private const float BoardTop = 0.7f;
        private const float BoardFrontZ = 1.3f;
        private const float WallZ = 9f;
        private const float HallHalfWidth = 9.5f;
        private const float HallHeight = 8f;

        private static readonly Color Gold = new Color(0.93f, 0.74f, 0.38f);
        private static readonly Color GoldDeep = new Color(0.78f, 0.52f, 0.2f);
        private static readonly Color Cream = new Color(0.93f, 0.86f, 0.72f);

        private static Material wallMat, floorMat, goldMat, columnMat, columnGrooveMat, darkWoodMat, ceilingMat;
        private static Material boardLightMat, boardDarkMat, ivoryMat, walnutMat, waxMat, flameMat, windowMat, bannerMat;
        private static Material glowMat, shaftMat, squareGlowMat, pillMat;
        private static Texture2D glowTex, shaftTex, squareTex, pillTex, wallTex;

        [MenuItem("Tools/Chess Royale/Build Homepage (Palace Menu)")]
        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("ChessRoyale: leave Play mode before building the homepage.");
                return;
            }

            Scene scene = SceneManager.GetActiveScene();
            if (scene.path != ScenePath)
                scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            Directory.CreateDirectory(MaterialDir);
            Directory.CreateDirectory(TextureDir);

            Object.DestroyImmediate(GameObject.Find(RootName));
            CreateTextures();
            CreateMaterials();

            GameObject root = new GameObject(RootName);
            Transform hall = NewChild(root.transform, "Hall");
            Transform colonnade = NewChild(root.transform, "Colonnade");
            Transform decor = NewChild(root.transform, "Decor");
            Transform lighting = NewChild(root.transform, "Lighting");
            Transform boardRoot = NewChild(root.transform, "Board");
            Transform pieces = NewChild(root.transform, "Pieces");
            Transform signs = NewChild(root.transform, "Signage");

            BuildHall(hall);
            BuildColonnade(colonnade);
            BuildWindowAndShafts(decor);
            BuildCandlesAndChandelier(decor, lighting);
            BuildBanners(decor);
            BuildLighting(lighting);
            BuildDust(decor);
            Transform[] squares = BuildBoard(boardRoot, out Transform singleSquare, out Transform multiSquare, out Transform dailySquare, out Renderer[] glowRenderers);
            HomepageController controller = BuildController(root, signs);
            BuildPieces(pieces, controller, singleSquare, multiSquare, dailySquare);
            BuildSignage(signs, controller, glowRenderers, singleSquare, multiSquare, dailySquare);

            root.AddComponent<HomepageMouseDrag>();
            SetupOldMenuAndRig();
            MakeStatic(hall);
            MakeStatic(colonnade);
            MakeStatic(boardRoot);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Selection.activeGameObject = root;
            Debug.Log("ChessRoyale: palace homepage built and MainMenu.unity saved. Press Play to try it.");
        }

        [MenuItem("Tools/Chess Royale/Remove Homepage (Palace Menu)")]
        public static void Remove()
        {
            GameObject existing = GameObject.Find(RootName);
            if (existing == null)
                return;

            Object.DestroyImmediate(existing);
            foreach (string oldName in new[] { "Canvas", "Plane", "Directional Light" })
            {
                foreach (GameObject candidate in Resources.FindObjectsOfTypeAll<GameObject>())
                {
                    if (candidate.name == oldName && candidate.scene.IsValid() && !EditorUtility.IsPersistent(candidate))
                        candidate.SetActive(true);
                }
            }

            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        }

        // ---------------------------------------------------------------- textures & materials

        private static void CreateTextures()
        {
            glowTex = SaveTexture("HomeGlow", 128, 128, (u, v) =>
            {
                float d = Mathf.Clamp01(1f - Vector2.Distance(new Vector2(u, v), new Vector2(0.5f, 0.5f)) * 2f);
                float a = d * d * (3f - 2f * d);
                return new Color(a, a, a, a);
            });

            shaftTex = SaveTexture("HomeLightShaft", 64, 256, (u, v) =>
            {
                float edge = Mathf.Clamp01(1f - Mathf.Abs(u - 0.5f) * 2f);
                edge = edge * edge * (3f - 2f * edge);
                // v = 1 is the window end of the shaft: bright there, fading out toward the floor.
                float fade = Mathf.Pow(v, 1.2f) * Mathf.Clamp01((1f - v) * 6f);
                float a = edge * fade * 0.9f;
                return new Color(a, a, a, a);
            });

            squareTex = SaveTexture("HomeSquareGlow", 128, 128, (u, v) =>
            {
                float edge = Mathf.Min(Mathf.Min(u, 1f - u), Mathf.Min(v, 1f - v));
                float border = Mathf.Clamp01(1f - Mathf.Abs(edge - 0.04f) / 0.035f);
                float fill = 0.35f + 0.25f * Mathf.Clamp01(1f - Vector2.Distance(new Vector2(u, v), new Vector2(0.5f, 0.5f)) * 1.6f);
                float a = Mathf.Max(border, fill);
                return new Color(a, a, a, a);
            });

            pillTex = SaveTexture("HomePill", 256, 64, (u, v) =>
            {
                float px = u * 256f, py = v * 64f;
                float cx = Mathf.Clamp(px, 32f, 224f);
                float dist = Vector2.Distance(new Vector2(px, py), new Vector2(cx, 32f));
                float a = Mathf.Clamp01(32f - dist) * 0.72f;
                return new Color(0.04f, 0.02f, 0.02f, a);
            }, false);

            wallTex = SaveTexture("HomeWallGradient", 4, 256, (u, v) =>
            {
                Color bottom = new Color(0.36f, 0.08f, 0.1f);
                Color mid = new Color(0.56f, 0.12f, 0.14f);
                Color top = new Color(0.26f, 0.05f, 0.07f);
                return v < 0.5f ? Color.Lerp(bottom, mid, v * 2f) : Color.Lerp(mid, top, (v - 0.5f) * 2f);
            }, false);
        }

        private static Texture2D SaveTexture(string name, int width, int height, System.Func<float, float, Color> pixel, bool premultiplied = true)
        {
            string path = $"{TextureDir}/{name}.png";
            Texture2D tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                    tex.SetPixel(x, y, pixel((x + 0.5f) / width, (y + 0.5f) / height));
            }

            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);

            TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Default;
            importer.alphaIsTransparency = !premultiplied;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.mipmapEnabled = false;
            importer.maxTextureSize = 256;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static void CreateMaterials()
        {
            wallMat = Lit("HomeWall", Color.white, 0.25f, 0f, wallTex);
            floorMat = Lit("HomeFloor", new Color(0.78f, 0.66f, 0.5f), 0.55f, 0f);
            goldMat = Lit("HomeGold", Gold, 0.65f, 0.85f);
            columnMat = Lit("HomeColumn", new Color(0.92f, 0.84f, 0.68f), 0.35f, 0f);
            columnGrooveMat = Lit("HomeColumnGroove", new Color(0.62f, 0.5f, 0.38f), 0.2f, 0f);
            darkWoodMat = Lit("HomeDarkWood", new Color(0.35f, 0.16f, 0.09f), 0.45f, 0f);
            ceilingMat = Lit("HomeCeiling", new Color(0.2f, 0.05f, 0.06f), 0.2f, 0f);
            boardLightMat = Lit("HomeBoardLight", new Color(0.94f, 0.88f, 0.76f), 0.5f, 0f);
            boardDarkMat = Lit("HomeBoardDark", new Color(0.22f, 0.1f, 0.07f), 0.5f, 0f);
            ivoryMat = Lit("HomePieceIvory", new Color(0.96f, 0.9f, 0.76f), 0.5f, 0f);
            walnutMat = Lit("HomePieceWalnut", new Color(0.3f, 0.15f, 0.09f), 0.45f, 0f);
            waxMat = Lit("HomeWax", new Color(0.95f, 0.9f, 0.78f), 0.3f, 0f);
            bannerMat = Lit("HomeBanner", new Color(0.4f, 0.07f, 0.09f), 0.15f, 0f);
            flameMat = Unlit("HomeFlame", new Color(1f, 0.78f, 0.35f), false);
            windowMat = Unlit("HomeWindow", new Color(1f, 0.94f, 0.76f), false);
            glowMat = Unlit("HomeGlowAdditive", Color.white, true, glowTex);
            shaftMat = Unlit("HomeShaftAdditive", Color.white, true, shaftTex);
            squareGlowMat = Unlit("HomeSquareGlowAdditive", Color.white, true, squareTex);
            pillMat = Unlit("HomePillBacking", Color.white, false, pillTex, true);
        }

        private static Material Lit(string name, Color color, float smoothness, float metallic, Texture2D map = null)
        {
            Material m = LoadOrCreate(name, "Universal Render Pipeline/Lit");
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_Metallic", metallic);
            m.SetTexture("_BaseMap", map);
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Material Unlit(string name, Color color, bool additive, Texture2D map = null, bool alphaBlend = false)
        {
            Material m = LoadOrCreate(name, "Universal Render Pipeline/Unlit");
            m.SetColor("_BaseColor", color);
            m.SetTexture("_BaseMap", map);
            if (additive || alphaBlend)
            {
                m.SetFloat("_Surface", 1f);
                m.SetFloat("_Blend", additive ? 2f : 0f);
                m.SetFloat("_SrcBlend", additive ? (float)BlendMode.One : (float)BlendMode.SrcAlpha);
                m.SetFloat("_DstBlend", additive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
                m.SetFloat("_ZWrite", 0f);
                m.SetFloat("_Cull", 0f);
                m.SetOverrideTag("RenderType", "Transparent");
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.renderQueue = (int)RenderQueue.Transparent;
            }

            EditorUtility.SetDirty(m);
            return m;
        }

        private static Material LoadOrCreate(string name, string shaderName)
        {
            string path = $"{MaterialDir}/{name}.mat";
            Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
            Shader shader = Shader.Find(shaderName);
            if (m == null)
            {
                m = new Material(shader) { name = name };
                AssetDatabase.CreateAsset(m, path);
            }
            else
            {
                m.shader = shader;
            }

            return m;
        }

        // ---------------------------------------------------------------- hall shell

        private static void BuildHall(Transform parent)
        {
            float depth = WallZ + 8f;
            float centerZ = (WallZ - 8f) * 0.5f;

            Solid(Box(parent, "Floor", new Vector3(0f, -0.5f, centerZ), new Vector3(HallHalfWidth * 2f, 1f, depth), floorMat));
            Box(parent, "Back Wall", new Vector3(0f, HallHeight * 0.5f, WallZ + 0.25f), new Vector3(HallHalfWidth * 2f, HallHeight, 0.5f), wallMat);
            Box(parent, "Left Wall", new Vector3(-HallHalfWidth - 0.25f, HallHeight * 0.5f, centerZ), new Vector3(0.5f, HallHeight, depth), wallMat);
            Box(parent, "Right Wall", new Vector3(HallHalfWidth + 0.25f, HallHeight * 0.5f, centerZ), new Vector3(0.5f, HallHeight, depth), wallMat);
            Box(parent, "Front Wall", new Vector3(0f, HallHeight * 0.5f, -8.25f), new Vector3(HallHalfWidth * 2f, HallHeight, 0.5f), ceilingMat);
            Box(parent, "Ceiling", new Vector3(0f, HallHeight + 0.25f, centerZ), new Vector3(HallHalfWidth * 2f, 0.5f, depth), ceilingMat);

            // Gold wainscot rails and a cornice on the back and side walls give the flat walls relief.
            Box(parent, "Back Rail", new Vector3(0f, 1.1f, WallZ - 0.06f), new Vector3(HallHalfWidth * 2f, 0.07f, 0.12f), goldMat);
            Box(parent, "Back Skirting", new Vector3(0f, 0.3f, WallZ - 0.1f), new Vector3(HallHalfWidth * 2f, 0.6f, 0.2f), darkWoodMat);
            Box(parent, "Back Cornice", new Vector3(0f, HallHeight - 0.35f, WallZ - 0.15f), new Vector3(HallHalfWidth * 2f, 0.3f, 0.3f), goldMat);
            foreach (int side in new[] { -1, 1 })
            {
                Box(parent, "Side Rail", new Vector3(side * (HallHalfWidth - 0.06f), 1.1f, centerZ), new Vector3(0.12f, 0.07f, depth), goldMat);
                Box(parent, "Side Skirting", new Vector3(side * (HallHalfWidth - 0.1f), 0.3f, centerZ), new Vector3(0.2f, 0.6f, depth), darkWoodMat);
                Box(parent, "Side Cornice", new Vector3(side * (HallHalfWidth - 0.15f), HallHeight - 0.35f, centerZ), new Vector3(0.3f, 0.3f, depth), goldMat);
            }

            // Coffered ceiling beams.
            for (int i = 0; i < 6; i++)
            {
                float z = -6f + i * 3f;
                Box(parent, "Ceiling Beam", new Vector3(0f, HallHeight - 0.15f, z), new Vector3(HallHalfWidth * 2f, 0.3f, 0.35f), goldMat);
            }

            // A crimson runner leads the eye from the player to the board.
            Box(parent, "Runner", new Vector3(0f, 0.01f, -2f), new Vector3(2.2f, 0.02f, 8f), bannerMat);
            Box(parent, "Runner Trim L", new Vector3(-1.1f, 0.015f, -2f), new Vector3(0.06f, 0.02f, 8f), goldMat);
            Box(parent, "Runner Trim R", new Vector3(1.1f, 0.015f, -2f), new Vector3(0.06f, 0.02f, 8f), goldMat);
        }

        private static void BuildColonnade(Transform parent)
        {
            // Two pairs flank the title like the design; larger, dimmer pairs recede toward the player for depth.
            float[] backX = { -4.7f, -3.5f, 3.5f, 4.7f };
            foreach (float x in backX)
                Column(parent, new Vector3(x, 0f, WallZ - 0.7f), 7.4f, 0.32f);

            foreach (int side in new[] { -1, 1 })
            {
                Column(parent, new Vector3(side * 7.4f, 0f, 6.4f), 7.2f, 0.4f);
                Column(parent, new Vector3(side * 7.8f, 0f, 3.2f), 7.2f, 0.4f);
                Column(parent, new Vector3(side * 8.1f, 0f, 0f), 7.2f, 0.4f);
                Column(parent, new Vector3(side * 8.3f, 0f, -3f), 7.2f, 0.4f);
            }
        }

        private static void Column(Transform parent, Vector3 basePos, float height, float radius)
        {
            Transform column = NewChild(parent, "Column");
            column.position = basePos;

            Box(column, "Plinth", new Vector3(basePos.x, 0.14f, basePos.z), new Vector3(radius * 2.9f, 0.28f, radius * 2.9f), columnMat);
            Cylinder(column, "Torus", new Vector3(basePos.x, 0.34f, basePos.z), new Vector3(radius * 2.4f, 0.07f, radius * 2.4f), goldMat);
            float shaftHeight = height - 0.9f;
            Cylinder(column, "Shaft", new Vector3(basePos.x, 0.4f + shaftHeight * 0.5f, basePos.z), new Vector3(radius * 2f, shaftHeight * 0.5f, radius * 2f), columnMat);

            // Fluting: dark slim cylinders sunk into the shaft surface.
            for (int i = 0; i < 8; i++)
            {
                float angle = i * Mathf.PI * 2f / 8f;
                Vector3 offset = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius * 0.97f;
                Cylinder(column, "Flute", basePos + offset + Vector3.up * (0.4f + shaftHeight * 0.5f), new Vector3(radius * 0.16f, shaftHeight * 0.48f, radius * 0.16f), columnGrooveMat);
            }

            float top = 0.4f + shaftHeight;
            Cylinder(column, "Neck Ring", new Vector3(basePos.x, top + 0.04f, basePos.z), new Vector3(radius * 2.3f, 0.05f, radius * 2.3f), goldMat);
            Cylinder(column, "Capital", new Vector3(basePos.x, top + 0.2f, basePos.z), new Vector3(radius * 2.9f, 0.1f, radius * 2.9f), columnMat);
            Box(column, "Abacus", new Vector3(basePos.x, top + 0.4f, basePos.z), new Vector3(radius * 3.2f, 0.14f, radius * 3.2f), columnMat);
            Box(column, "Abacus Gold", new Vector3(basePos.x, top + 0.5f, basePos.z), new Vector3(radius * 3.3f, 0.05f, radius * 3.3f), goldMat);
        }

        // ---------------------------------------------------------------- window, light shafts, banners

        private static void BuildWindowAndShafts(Transform parent)
        {
            const float x = 6.6f, width = 1.5f, bottom = 1.3f, height = 3.9f;
            float z = WallZ - 0.05f;

            // Gold frame, recessed glass, arched top (a flattened cylinder lying along Z).
            Box(parent, "Window Frame", new Vector3(x, bottom + height * 0.5f, z), new Vector3(width + 0.3f, height, 0.1f), goldMat);
            Cylinder(parent, "Window Frame Arch", new Vector3(x, bottom + height, z), new Vector3(width + 0.3f, 0.05f, width + 0.3f), goldMat, new Vector3(90f, 0f, 0f));
            Box(parent, "Window Glass", new Vector3(x, bottom + height * 0.5f, z - 0.06f), new Vector3(width, height, 0.04f), windowMat);
            Cylinder(parent, "Window Glass Arch", new Vector3(x, bottom + height, z - 0.06f), new Vector3(width, 0.02f, width), windowMat, new Vector3(90f, 0f, 0f));
            Box(parent, "Window Sill", new Vector3(x, bottom - 0.08f, z - 0.2f), new Vector3(width + 0.7f, 0.14f, 0.45f), goldMat);

            // Mullions break the glow into panes.
            Box(parent, "Mullion V", new Vector3(x, bottom + height * 0.5f, z - 0.095f), new Vector3(0.05f, height, 0.03f), goldMat);
            Box(parent, "Mullion H", new Vector3(x, bottom + height * 0.45f, z - 0.095f), new Vector3(width, 0.05f, 0.03f), goldMat);

            // Soft halo behind the glass.
            Quad(parent, "Window Halo", new Vector3(x, bottom + height * 0.6f, z - 0.3f), new Vector3(4.6f, 6.2f, 1f), glowMat, Quaternion.identity, new Color(1f, 0.85f, 0.55f, 1f), 0.5f, 0.75f, 0.4f, 0f, false);

            // Slanting shafts from the window across the floor toward the board.
            Shaft(parent, new Vector3(x, bottom + height, z - 0.4f), new Vector3(2.4f, 0f, 5.2f), 1.7f, 0.5f, 0.8f, 0f);
            Shaft(parent, new Vector3(x - 0.3f, bottom + height * 0.7f, z - 0.4f), new Vector3(3.2f, 0f, 4.4f), 1.0f, 0.35f, 0.6f, 1.7f);
        }

        private static void Shaft(Transform parent, Vector3 from, Vector3 floorTarget, float width, float minIntensity, float maxIntensity, float phase)
        {
            Vector3 along = floorTarget - from;
            // Quad "up" points back at the window so the texture's bright end sits at the glass.
            Vector3 up = (-along).normalized;
            Vector3 forward = Vector3.back;
            Vector3.OrthoNormalize(ref up, ref forward);
            Quaternion rotation = Quaternion.LookRotation(forward, up);

            Quad(parent, "Light Shaft", from + along * 0.5f, new Vector3(width, along.magnitude, 1f), shaftMat, rotation, new Color(1f, 0.88f, 0.6f, 1f), minIntensity, maxIntensity, 0.35f, phase, false);
        }

        private static void BuildBanners(Transform parent)
        {
            // A heraldic panel balances the window on the left and gives the wall some depth.
            const float x = -6.6f;
            float z = WallZ - 0.05f;
            Box(parent, "Crest Frame", new Vector3(x, 3.4f, z), new Vector3(1.9f, 4.2f, 0.1f), goldMat);
            Box(parent, "Crest Panel", new Vector3(x, 3.4f, z - 0.06f), new Vector3(1.6f, 3.9f, 0.05f), bannerMat);
            Cylinder(parent, "Crest Medallion", new Vector3(x, 3.7f, z - 0.1f), new Vector3(0.9f, 0.03f, 0.9f), goldMat, new Vector3(90f, 0f, 0f));
            Cylinder(parent, "Crest Medallion Inner", new Vector3(x, 3.7f, z - 0.13f), new Vector3(0.7f, 0.03f, 0.7f), bannerMat, new Vector3(90f, 0f, 0f));
            Box(parent, "Crest Crown Base", new Vector3(x, 3.55f, z - 0.17f), new Vector3(0.42f, 0.1f, 0.03f), goldMat);
            for (int i = -2; i <= 2; i++)
                Box(parent, "Crest Crown Point", new Vector3(x + i * 0.1f, 3.7f + (2 - Mathf.Abs(i)) * 0.06f, z - 0.17f), new Vector3(0.06f, 0.2f, 0.03f), goldMat);

            // Hanging banners between the near columns sway gently.
            foreach (int side in new[] { -1, 1 })
            {
                Transform banner = NewChild(parent, "Banner");
                banner.position = new Vector3(side * 7.6f, HallHeight - 0.8f, 4.8f);
                Box(banner, "Banner Cloth", new Vector3(side * 7.6f, HallHeight - 3.1f, 4.8f), new Vector3(0.05f, 4.6f, 1.1f), bannerMat);
                Box(banner, "Banner Rod", new Vector3(side * 7.6f, HallHeight - 0.75f, 4.8f), new Vector3(0.08f, 0.08f, 1.4f), goldMat);
                Box(banner, "Banner Fringe", new Vector3(side * 7.6f, HallHeight - 5.45f, 4.8f), new Vector3(0.06f, 0.1f, 1.1f), goldMat);
                banner.gameObject.AddComponent<HomepageSway>().Configure(0.8f, 0.4f, side);
            }
        }

        // ---------------------------------------------------------------- candles, chandelier, lights

        private static void BuildCandlesAndChandelier(Transform parent, Transform lighting)
        {
            // Wall candles beside the title, as in the design.
            foreach (int side in new[] { -1, 1 })
                Candle(parent, new Vector3(side * 3.0f, 3.75f, WallZ - 0.5f), true);

            // Chandelier hangs over the board with a ring of candles; it sways slowly.
            Transform chandelier = NewChild(parent, "Chandelier");
            Vector3 center = new Vector3(0f, 5.6f, 4.3f);
            chandelier.position = center;
            chandelier.gameObject.AddComponent<HomepageSway>().Configure(1.0f, 0.45f, 0f);

            Cylinder(chandelier, "Chain", center + Vector3.up * 1.2f, new Vector3(0.04f, 1.2f, 0.04f), goldMat);
            for (int i = 0; i < 16; i++)
            {
                float angle = i * Mathf.PI * 2f / 16f;
                Vector3 offset = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * 0.95f;
                Box(chandelier, "Ring Segment", center + offset, new Vector3(0.28f, 0.07f, 0.12f), goldMat).transform.rotation = Quaternion.Euler(0f, -angle * Mathf.Rad2Deg, 0f);
                if (i % 2 == 0)
                    Candle(chandelier, center + offset + Vector3.up * 0.04f, false);
            }

            Cylinder(chandelier, "Hub", center + Vector3.down * 0.15f, new Vector3(0.28f, 0.1f, 0.28f), goldMat);
            Quad(chandelier, "Chandelier Glow", center + Vector3.up * 0.2f, new Vector3(3.4f, 3.4f, 1f), glowMat, Quaternion.identity, new Color(1f, 0.72f, 0.4f, 1f), 0.5f, 0.8f, 1.2f, 0.6f, true);

            Light light = NewLight(lighting, "Chandelier Light", center + Vector3.down * 0.4f, LightType.Point, new Color(1f, 0.78f, 0.5f), 4.5f, 10f);
            light.shadows = LightShadows.None;
        }

        private static void Candle(Transform parent, Vector3 position, bool withBracket)
        {
            Transform candle = NewChild(parent, "Candle");
            candle.position = position;

            if (withBracket)
            {
                Cylinder(candle, "Cup", position + Vector3.down * 0.18f, new Vector3(0.16f, 0.05f, 0.16f), goldMat);
                Cylinder(candle, "Stem", position + Vector3.down * 0.35f, new Vector3(0.04f, 0.18f, 0.04f), goldMat);
                Cylinder(candle, "Foot", position + Vector3.down * 0.55f, new Vector3(0.2f, 0.03f, 0.2f), goldMat);
            }

            Cylinder(candle, "Wax", position + Vector3.up * 0.05f, new Vector3(0.07f, 0.12f, 0.07f), waxMat);
            GameObject flame = Sphere(candle, "Flame", position + Vector3.up * 0.25f, new Vector3(0.05f, 0.1f, 0.05f), flameMat);
            Quad(candle, "Flame Halo", position + Vector3.up * 0.27f, new Vector3(0.55f, 0.55f, 1f), glowMat, Quaternion.identity, new Color(1f, 0.7f, 0.35f, 1f), 0.6f, 1f, 6f, Random.value * 6f, true);

            Light light = null;
            if (withBracket)
            {
                light = NewLight(candle, "Candle Light", position + Vector3.up * 0.3f + Vector3.back * 0.3f, LightType.Point, new Color(1f, 0.68f, 0.38f), 1.6f, 5f);
                light.shadows = LightShadows.None;
            }

            HomepageFlicker flicker = candle.gameObject.AddComponent<HomepageFlicker>();
            flicker.Configure(light, flame.transform, 1.6f);
        }

        private static void BuildLighting(Transform parent)
        {
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.5f, 0.3f, 0.26f);
            RenderSettings.ambientEquatorColor = new Color(0.34f, 0.19f, 0.16f);
            RenderSettings.ambientGroundColor = new Color(0.17f, 0.1f, 0.08f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogDensity = 0.022f;
            RenderSettings.fogColor = new Color(0.3f, 0.09f, 0.1f);

            // Sun shining through the arched window: warm, shadowed so the pieces throw shadows across the board.
            Light sun = NewLight(parent, "Window Sunlight", new Vector3(6f, 6f, 8f), LightType.Directional, new Color(1f, 0.86f, 0.62f), 1.25f, 0f);
            sun.transform.rotation = Quaternion.LookRotation(new Vector3(-0.55f, -0.62f, -0.55f));
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.75f;
            RenderSettings.sun = sun;

            Light key = NewLight(parent, "Board Spot", new Vector3(0f, 4.6f, -0.6f), LightType.Spot, new Color(1f, 0.9f, 0.75f), 22f, 12f);
            key.transform.rotation = Quaternion.LookRotation(new Vector3(0f, -4f, 3.8f));
            key.spotAngle = 70f;
            key.innerSpotAngle = 35f;
            key.shadows = LightShadows.None;
        }

        private static void BuildDust(Transform parent)
        {
            GameObject go = new GameObject("Dust Motes");
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(3.2f, 2.4f, 6f);

            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            ParticleSystem.MainModule main = ps.main;
            main.loop = true;
            main.prewarm = true;
            main.startLifetime = 9f;
            main.startSpeed = 0.04f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.07f);
            main.startColor = new Color(1f, 0.9f, 0.65f, 0.6f);
            main.maxParticles = 70;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            ParticleSystem.EmissionModule emission = ps.emission;
            emission.rateOverTime = 8f;

            ParticleSystem.ShapeModule shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(5f, 3.5f, 5f);

            ParticleSystem.NoiseModule noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.15f;
            noise.frequency = 0.3f;

            // The unlit glow material ignores vertex alpha, so motes fade in and out by growing and shrinking.
            ParticleSystem.SizeOverLifetimeModule sizeOverLifetime = ps.sizeOverLifetime;
            sizeOverLifetime.enabled = true;
            AnimationCurve grow = new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.25f, 1f), new Keyframe(0.7f, 1f), new Keyframe(1f, 0f));
            sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, grow);

            ParticleSystemRenderer renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = glowMat;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        // ---------------------------------------------------------------- board

        private static Transform[] BuildBoard(Transform parent, out Transform singleSquare, out Transform multiSquare, out Transform dailySquare, out Renderer[] glowRenderers)
        {
            float size = Square * 8f;
            float centerZ = BoardFrontZ + size * 0.5f;

            // Plinth with a gold trim line; the dark wood border frames the playing squares.
            Box(parent, "Board Plinth", new Vector3(0f, (BoardTop - 0.04f) * 0.5f, centerZ), new Vector3(size + 0.8f, BoardTop - 0.04f, size + 0.8f), darkWoodMat);
            Box(parent, "Board Trim", new Vector3(0f, BoardTop - 0.045f, centerZ), new Vector3(size + 0.84f, 0.02f, size + 0.84f), goldMat);
            Box(parent, "Board Base Step", new Vector3(0f, 0.05f, centerZ), new Vector3(size + 1.3f, 0.1f, size + 1.3f), goldMat);

            Transform[] squares = new Transform[64];
            for (int rank = 0; rank < 8; rank++)
            {
                for (int file = 0; file < 8; file++)
                {
                    GameObject square = Box(parent, $"Square {file},{rank}", SquareCenter(file, rank, BoardTop - 0.02f), new Vector3(Square, 0.04f, Square), (file + rank) % 2 == 0 ? boardDarkMat : boardLightMat);
                    squares[rank * 8 + file] = square.transform;
                }
            }

            // Targets: king advances to (4,1); knight hops (6,0) -> (5,2).
            multiSquare = squares[1 * 8 + 4];
            // The white queen slides two squares up its file to (2,2) to start the daily puzzle.
            dailySquare = squares[2 * 8 + 2];
            singleSquare = squares[2 * 8 + 5];
            glowRenderers = new[]
            {
                SquareGlow(parent, "Multiplayer Glow", SquareCenter(4, 1, BoardTop + 0.006f), 0f),
                SquareGlow(parent, "Single Player Glow", SquareCenter(5, 2, BoardTop + 0.006f), 1.3f),
                SquareGlow(parent, "Daily Puzzle Glow", SquareCenter(2, 2, BoardTop + 0.006f), 2.6f),
            };
            return squares;
        }

        private static Renderer SquareGlow(Transform parent, string name, Vector3 center, float phase)
        {
            GameObject quad = Quad(parent, name, center, new Vector3(Square * 0.96f, Square * 0.96f, 1f), squareGlowMat, Quaternion.Euler(90f, 0f, 0f), new Color(1f, 0.78f, 0.35f, 1f), 0.45f, 1f, 2.2f, phase, false);
            return quad.GetComponent<Renderer>();
        }

        private static Vector3 SquareCenter(int file, int rank, float y)
        {
            return new Vector3((file - 3.5f) * Square, y, BoardFrontZ + (rank + 0.5f) * Square);
        }

        // ---------------------------------------------------------------- pieces & controller

        private static HomepageController BuildController(GameObject root, Transform signs)
        {
            HomepageController controller = root.AddComponent<HomepageController>();
            return controller;
        }

        private static void BuildPieces(Transform parent, HomepageController controller, Transform singleSquare, Transform multiSquare, Transform dailySquare)
        {
            float half = Square * 4f;
            Vector2 min = new Vector2(-half, BoardFrontZ);
            Vector2 max = new Vector2(half, BoardFrontZ + Square * 8f);

            GameObject darkKing = CreatePiece(parent, "king", walnutMat, 0.95f, SquareCenter(0, 0, BoardTop), false);
            darkKing.name = "Dark King (Quit)";
            darkKing.GetComponent<HomepagePiece>().Configure(controller, HomepageChoice.Quit, null, false, min, max);

            GameObject whiteKing = CreatePiece(parent, "king", ivoryMat, 0.95f, SquareCenter(4, 0, BoardTop), false);
            whiteKing.name = "White King (Multiplayer)";
            whiteKing.GetComponent<HomepagePiece>().Configure(controller, HomepageChoice.Multiplayer, multiSquare, false, min, max);

            GameObject knight = CreatePiece(parent, "knight", ivoryMat, 0.82f, SquareCenter(6, 0, BoardTop), false);
            knight.name = "White Knight (Single Player)";
            knight.GetComponent<HomepagePiece>().Configure(controller, HomepageChoice.SinglePlayer, singleSquare, true, min, max);

            GameObject queen = CreatePiece(parent, "queen", ivoryMat, 0.9f, SquareCenter(2, 0, BoardTop), false);
            queen.name = "White Queen (Daily Puzzle)";
            queen.GetComponent<HomepagePiece>().Configure(controller, HomepageChoice.DailyPuzzle, dailySquare, false, min, max);
        }

        private static GameObject CreatePiece(Transform parent, string type, Material material, float height, Vector3 position, bool dark)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PieceDir}/{type}LowPoly1.prefab");
            if (prefab == null)
                throw new FileNotFoundException($"Piece prefab not found: {PieceDir}/{type}LowPoly1.prefab");

            GameObject piece = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            piece.transform.SetParent(parent, false);
            piece.transform.position = position;
            piece.transform.rotation = Quaternion.identity;

            Bounds bounds = CalculateBounds(piece);
            piece.transform.localScale *= height / Mathf.Max(0.0001f, bounds.size.y);
            bounds = CalculateBounds(piece);
            piece.transform.position += new Vector3(position.x - bounds.center.x, position.y - bounds.min.y, position.z - bounds.center.z);

            foreach (Renderer renderer in piece.GetComponentsInChildren<Renderer>())
            {
                Material[] materials = renderer.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                    materials[i] = material;
                renderer.sharedMaterials = materials;
                renderer.shadowCastingMode = ShadowCastingMode.On;
            }

            bounds = CalculateBounds(piece);
            float scale = Mathf.Max(0.0001f, piece.transform.lossyScale.x);
            CapsuleCollider capsule = piece.GetComponent<CapsuleCollider>();
            if (capsule == null)
                capsule = piece.AddComponent<CapsuleCollider>();
            capsule.center = piece.transform.InverseTransformPoint(bounds.center);
            capsule.height = bounds.size.y / scale;
            capsule.radius = Mathf.Max(bounds.size.x, bounds.size.z) * 0.5f / scale;

            Rigidbody body = piece.GetComponent<Rigidbody>();
            if (body == null)
                body = piece.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;

            XRGrabInteractable grab = piece.GetComponent<XRGrabInteractable>();
            if (grab == null)
                grab = piece.AddComponent<XRGrabInteractable>();
            grab.movementType = XRBaseInteractable.MovementType.Kinematic;
            grab.useDynamicAttach = true;
            grab.trackRotation = false;
            grab.throwOnDetach = false;

            piece.AddComponent<HomepagePiece>();
            return piece;
        }

        // ---------------------------------------------------------------- text & signage

        private static void BuildSignage(Transform parent, HomepageController controller, Renderer[] glowRenderers, Transform singleSquare, Transform multiSquare, Transform dailySquare)
        {
            // Title and tagline on the back wall between the inner columns.
            Quad(parent, "Title Glow", new Vector3(0f, 5.05f, WallZ - 0.1f), new Vector3(8.5f, 2.6f, 1f), glowMat, Quaternion.identity, new Color(1f, 0.6f, 0.3f, 1f), 0.35f, 0.5f, 0.6f, 0f, false);
            TextMeshPro title = Text(parent, "Title", "CHESS ROYALE", new Vector3(0f, 5.05f, WallZ - 0.15f), Quaternion.identity, 6.4f, FontStyles.Bold, Gold, 7.8f, 12f);
            title.enableVertexGradient = true;
            title.colorGradient = new VertexGradient(new Color(1f, 0.95f, 0.78f), new Color(1f, 0.95f, 0.78f), new Color(0.88f, 0.6f, 0.24f), new Color(0.88f, 0.6f, 0.24f));
            Text(parent, "Tagline", "MAKE YOUR MOVE", new Vector3(0f, 4.05f, WallZ - 0.15f), Quaternion.identity, 1.5f, FontStyles.Normal, new Color(0.96f, 0.66f, 0.3f), 4.6f, 9f);
            Box(parent, "Title Rule L", new Vector3(-1.85f, 4.05f, WallZ - 0.12f), new Vector3(1.0f, 0.02f, 0.02f), goldMat);
            Box(parent, "Title Rule R", new Vector3(1.85f, 4.05f, WallZ - 0.12f), new Vector3(1.0f, 0.02f, 0.02f), goldMat);

            // Option names lie flat on the board next to their squares, like the design.
            Quaternion flat = Quaternion.Euler(90f, 0f, 0f);
            Vector3 mp = multiSquare.position;
            Vector3 sp = singleSquare.position;
            Material modeLabelOutline = AssetDatabase.LoadAssetAtPath<Material>(
                "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF - Outline.mat");
            TextMeshPro multiplayerLabel = Text(parent, "Multiplayer Label", "MULTIPLAYER",
                new Vector3(mp.x - Square * 1.55f, BoardTop + 0.012f, mp.z), flat, 1.25f, FontStyles.Bold,
                new Color(0.38f, 0.9f, 1f), 2.3f, 3f);
            TextMeshPro singlePlayerLabel = Text(parent, "Single Player Label", "SINGLE PLAYER",
                new Vector3(sp.x + Square * 1.8f, BoardTop + 0.012f, sp.z), flat, 1.25f, FontStyles.Bold,
                new Color(0.73f, 1f, 0.4f), 2.5f, 3f);
            multiplayerLabel.fontSharedMaterial = modeLabelOutline;
            singlePlayerLabel.fontSharedMaterial = modeLabelOutline;
            Vector3 dp = dailySquare.position;
            TextMeshPro dailyLabel = Text(parent, "Daily Puzzle Label", "DAILY PUZZLE",
                new Vector3(dp.x - Square * 1.55f, BoardTop + 0.012f, dp.z), flat, 1.25f, FontStyles.Bold,
                new Color(1f, 0.62f, 0.85f), 2.4f, 3f);
            dailyLabel.fontSharedMaterial = modeLabelOutline;
            Text(parent, "Quit Label", "TIP TO QUIT", new Vector3(SquareCenter(0, 0, 0f).x + 0.05f, BoardTop - 0.03f, BoardFrontZ - 0.2f), flat, 0.85f, FontStyles.Bold, new Color(0.9f, 0.75f, 0.55f), 2f, 2f);

            // Instruction pill on the plinth front face.
            float pillZ = BoardFrontZ - 0.42f;
            Quad(parent, "Instruction Pill", new Vector3(0f, 0.34f, pillZ + 0.001f), new Vector3(5.4f, 0.42f, 1f), pillMat, Quaternion.identity, Color.white, 1f, 1f, 0f, 0f, false);
            Text(parent, "Instruction Text", "Hop the knight \u00BB Single Player  \u00B7  Advance the king \u00BB Multiplayer  \u00B7  Slide the white queen \u00BB Daily Puzzle  \u00B7  Tip the dark king \u00BB Quit",
                new Vector3(0f, 0.34f, pillZ - 0.004f), Quaternion.identity, 0.58f, FontStyles.Bold, new Color(1f, 0.92f, 0.78f), 5.3f, 0.45f);

            // Offline notice floats above the board when multiplayer is unavailable.
            TextMeshPro notice = Text(parent, "Offline Notice", "Connect to the internet\nto play multiplayer.", new Vector3(0f, 2.3f, BoardFrontZ + 1.6f), Quaternion.identity, 2.2f, FontStyles.Bold, new Color(1f, 0.78f, 0.55f), 5f, 1.6f);
            notice.gameObject.SetActive(false);

            SerializedObject so = new SerializedObject(controller);
            so.FindProperty("noticeText").objectReferenceValue = notice;
            SerializedProperty flash = so.FindProperty("flashRenderers");
            flash.arraySize = glowRenderers.Length;
            for (int i = 0; i < glowRenderers.Length; i++)
                flash.GetArrayElementAtIndex(i).objectReferenceValue = glowRenderers[i];
            so.FindProperty("menu").objectReferenceValue = Object.FindAnyObjectByType<MainMenu>(FindObjectsInactive.Include);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static TextMeshPro Text(Transform parent, string name, string value, Vector3 position, Quaternion rotation, float fontSize, FontStyles style, Color color, float width, float height, float spacing = 0f)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(position, rotation);
            TextMeshPro tmp = go.AddComponent<TextMeshPro>();
            tmp.text = value;
            tmp.fontSize = fontSize;
            tmp.fontStyle = style;
            tmp.color = color;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.textWrappingMode = TextWrappingModes.Normal;
            tmp.overflowMode = TextOverflowModes.Overflow;
            tmp.characterSpacing = fontSize > 3f ? 10f : 6f;
            tmp.rectTransform.sizeDelta = new Vector2(width, height);
            if (spacing > 0f)
                tmp.characterSpacing = spacing;
            return tmp;
        }

        // ---------------------------------------------------------------- old menu & rig

        private static void SetupOldMenuAndRig()
        {
            // Old flat menu: hide it, keep MenuManager (MainMenu component) which the homepage calls.
            foreach (string oldName in new[] { "Canvas", "Plane", "Directional Light" })
            {
                GameObject old = GameObject.Find(oldName);
                if (old != null)
                    old.SetActive(false);
            }

            GameObject rig = GameObject.Find("XR Origin — Near Grab + Ray Drag");
            if (rig == null)
                return;

            // Raise the tracking origin while keeping the locomotion capsule at floor level.
            const float viewLift = 0.9f;
            rig.transform.SetPositionAndRotation(new Vector3(0.45f, viewLift, -0.45f), Quaternion.Euler(0f, -6f, 0f));
            if (rig.TryGetComponent(out CharacterController capsule))
            {
                var source = PrefabUtility.GetCorrespondingObjectFromSource(capsule);
                if (source != null)
                    capsule.center = source.center - Vector3.up * viewLift;
            }
            if (rig.TryGetComponent(out XROrigin origin))
                origin.CameraYOffset = 1.65f;

            Camera camera = rig.GetComponentInChildren<Camera>(true);
            if (camera != null)
            {
                // Frame the board in the editor preview. XR pose input supplies the headset rotation.
                camera.transform.localRotation = Quaternion.Euler(30f, 0f, 0f);
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color(0.3f, 0.09f, 0.1f);
                camera.nearClipPlane = 0.05f;
                camera.farClipPlane = 60f;
            }
        }

        // ---------------------------------------------------------------- primitives

        private static Transform NewChild(Transform parent, string name)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        private static GameObject Prim(Transform parent, PrimitiveType type, string name, Vector3 position, Vector3 scale, Material material, Vector3? euler = null)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            go.transform.localScale = scale;
            if (euler.HasValue)
                go.transform.rotation = Quaternion.Euler(euler.Value);
            go.GetComponent<Renderer>().sharedMaterial = material;
            Collider collider = go.GetComponent<Collider>();
            if (collider != null)
                Object.DestroyImmediate(collider);
            return go;
        }

        private static GameObject Box(Transform parent, string name, Vector3 position, Vector3 scale, Material material)
        {
            return Prim(parent, PrimitiveType.Cube, name, position, scale, material);
        }

        private static GameObject Cylinder(Transform parent, string name, Vector3 position, Vector3 scale, Material material, Vector3? euler = null)
        {
            return Prim(parent, PrimitiveType.Cylinder, name, position, scale, material, euler);
        }

        private static GameObject Sphere(Transform parent, string name, Vector3 position, Vector3 scale, Material material)
        {
            GameObject go = Prim(parent, PrimitiveType.Sphere, name, position, scale, material);
            go.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            return go;
        }

        private static void Solid(GameObject go)
        {
            if (go.GetComponent<Collider>() == null)
                go.AddComponent<BoxCollider>();
        }

        private static GameObject Quad(Transform parent, string name, Vector3 position, Vector3 scale, Material material, Quaternion rotation, Color tint, float min, float max, float speed, float phase, bool billboard)
        {
            GameObject go = Prim(parent, PrimitiveType.Quad, name, position, scale, material);
            go.transform.rotation = rotation;
            Renderer renderer = go.GetComponent<Renderer>();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            HomepagePulse pulse = go.AddComponent<HomepagePulse>();
            pulse.Configure(renderer, tint, min, max, speed, phase, billboard);
            return go;
        }

        private static Light NewLight(Transform parent, string name, Vector3 position, LightType type, Color color, float intensity, float range)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            Light light = go.AddComponent<Light>();
            light.type = type;
            light.color = color;
            light.intensity = intensity;
            if (type != LightType.Directional)
                light.range = range;
            return light;
        }

        private static Bounds CalculateBounds(GameObject go)
        {
            Renderer[] renderers = go.GetComponentsInChildren<Renderer>();
            Bounds bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
                bounds.Encapsulate(renderers[i].bounds);
            return bounds;
        }

        private static void MakeStatic(Transform root)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>())
                GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.BatchingStatic);
        }
    }
}
