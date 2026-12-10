using ChessRoyale.Networking;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace ChessRoyale
{
    [RequireComponent(typeof(ChessGameController))]
    public sealed class ChessTablePreview : MonoBehaviour
    {
        [SerializeField] private Transform whiteSpawn;
        [SerializeField] private Transform blackSpawn;

        private const float CellSize = 0.062f;
        private const float BoardHeight = 0.735f;
        private const float TableDistance = 0.95f;
        private const float TableBelowEyes = 0.52f;
        private const float FollowSpeed = 10f;
        private const float DropEdgeTolerance = 0.015f;
        private const float CoordinateTextSize = 0.011f;
        private const float TurnFrameWidth = 0.109f;
        private const int PieceCount = 32;
        private readonly Material[] finishes = new Material[7];
        private readonly ChessPieceInteractable[] sources = new ChessPieceInteractable[PieceCount];
        private readonly Table[] tables = new Table[2];
        private readonly int[] displayedSeconds = { int.MinValue, int.MinValue };
        private MaterialPropertyBlock hintProperties;
        private ChessGameController game;
        private XRGrabInteractable heldMiniature;
        private ChessBoardSquare heldOrigin;
        private ChessNetworkMoveCoordinator heldCoordinator;
        private Table visibleTable;

        private sealed class Table
        {
            public Transform Root;
            public bool Flipped;
            public readonly MeshRenderer[] TurnLights = new MeshRenderer[2];
            public readonly Text[] ClockDisplays = new Text[2];
            public readonly XRGrabInteractable[] Pieces = new XRGrabInteractable[PieceCount];
            public readonly ChessPieceType[] Types = new ChessPieceType[PieceCount];
            public readonly GameObject[] MoveHints = new GameObject[64];
        }

        private void Start()
        {
            game = GetComponent<ChessGameController>();
            hintProperties = new MaterialPropertyBlock();

            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            finishes[0] = Finish(shader, new Color(0.19f, 0.10f, 0.075f), 0.25f);
            finishes[1] = Finish(shader, new Color(0.075f, 0.10f, 0.13f), 0.35f);
            finishes[2] = Finish(shader, new Color(0.65f, 0.45f, 0.23f), 0.45f);
            finishes[3] = Finish(shader, new Color(0.79f, 0.71f, 0.59f), 0.3f);
            finishes[4] = Finish(shader, new Color(0.32f, 0.24f, 0.20f), 0.3f);
            finishes[5] = Finish(shader, new Color(0.30f, 0.85f, 0.72f), 0.4f);
            finishes[6] = Finish(shader, new Color(0.13f, 0.20f, 0.22f), 0.4f);

            tables[0] = BuildTable(whiteSpawn, false);
            tables[1] = BuildTable(blackSpawn, true);
            TryPlaceLocalPlayer(ChessPieceColor.White);
        }

        internal bool TryPlaceLocalPlayer(ChessPieceColor color)
        {
            Transform spawn = color == ChessPieceColor.White ? whiteSpawn : blackSpawn;
            XROrigin origin = FindAnyObjectByType<XROrigin>();
            if (spawn == null || origin == null)
                return false;

            ChessFusionRoomManager.PlaceRig(origin, spawn.position, spawn.rotation, faceTable: true);
            return true;
        }

        private void LateUpdate()
        {
            ChessViewToggle view = ChessViewToggle.Instance;
            Camera camera = Camera.main;
            Table table = view != null && view.Mode == ChessViewToggle.ViewMode.Table && view.IsGameRunning() && camera != null
                ? tables[(int)ChessViewToggle.LocalPlayerColor()]
                : null;
            bool appeared = table != visibleTable;
            if (appeared)
            {
                if (visibleTable != null)
                    visibleTable.Root.gameObject.SetActive(false);
                visibleTable = table;
            }

            if (table == null)
                return;

            if (appeared || heldMiniature == null)
                FollowCamera(table, camera.transform, appeared);

            table.Root.gameObject.SetActive(true);
            UpdateClocks();
            for (byte id = 0; id < PieceCount; id++)
            {
                if (sources[id] == null)
                    sources[id] = game.FindPiece(id);
            }

            UpdateTable(table);
            UpdateMoveHints(table);
        }

        private static void FollowCamera(Table table, Transform head, bool snap)
        {
            Vector3 forward = Vector3.ProjectOnPlane(head.forward, Vector3.up);
            if (forward.sqrMagnitude < 0.001f)
                forward = table.Root.forward;
            forward.y = 0f;
            forward.Normalize();

            Quaternion rotation = Quaternion.LookRotation(forward) * Quaternion.Euler(-12f, 0f, 0f);
            float verticalOffset = Mathf.Clamp(head.forward.y, -0.7f, 0.35f) * 0.28f;
            Vector3 surface = head.position + forward * TableDistance + Vector3.up * (verticalOffset - TableBelowEyes);
            Vector3 position = surface - rotation * (Vector3.up * BoardHeight);
            float blend = snap || (table.Root.position - position).sqrMagnitude > 4f
                ? 1f
                : 1f - Mathf.Exp(-Time.deltaTime * FollowSpeed);
            table.Root.SetPositionAndRotation(Vector3.Lerp(table.Root.position, position, blend),
                Quaternion.Slerp(table.Root.rotation, rotation, blend));
        }

        private void UpdateMoveHints(Table table)
        {
            for (int index = 0; index < table.MoveHints.Length; index++)
            {
                ChessBoardSquare square = game.FindSquareByIndex(index);
                Renderer source = square != null ? square.ActiveMoveHint : null;
                GameObject hint = table.MoveHints[index];
                if (source != null && hint == null)
                {
                    Mesh mesh = source.GetComponent<MeshFilter>().sharedMesh;
                    hint = new GameObject("Golden Legal Move Ring");
                    hint.transform.SetParent(table.Root, false);
                    Vector3 scale = Vector3.one * (CellSize * 0.72f / mesh.bounds.size.x);
                    hint.transform.localScale = scale;
                    hint.transform.localPosition = SquareCenter(square.FileIndex, square.RankIndex, table.Flipped)
                        + Vector3.up * 0.001f - Vector3.Scale(mesh.bounds.center, scale);
                    hint.AddComponent<MeshFilter>().sharedMesh = mesh;
                    MeshRenderer renderer = hint.AddComponent<MeshRenderer>();
                    renderer.sharedMaterial = source.sharedMaterial;
                    renderer.shadowCastingMode = ShadowCastingMode.Off;
                    renderer.receiveShadows = false;
                    source.GetPropertyBlock(hintProperties);
                    renderer.SetPropertyBlock(hintProperties);
                    table.MoveHints[index] = hint;
                }

                if (hint != null && hint.activeSelf != (source != null))
                    hint.SetActive(source != null);
            }
        }

        private void UpdateClocks()
        {
            ChessNetworkGameState state = ChessNetworkGameState.Instance;
            bool hasClock = MainMenu.LaunchMultiplayer && state != null && state.MatchReady;
            if (hasClock)
            {
                SetClockTime(0, Mathf.CeilToInt(state.WhiteTimeMs / 1000f));
                SetClockTime(1, Mathf.CeilToInt(state.BlackTimeMs / 1000f));
                return;
            }

            ChessClock clock = ChessClock.Instance;
            SetClockTime(0, clock != null ? clock.RemainingSeconds(ChessPieceColor.White) : -1);
            SetClockTime(1, clock != null ? clock.RemainingSeconds(ChessPieceColor.Black) : -1);
        }

        private void SetClockTime(int side, int seconds)
        {
            if (displayedSeconds[side] == seconds)
                return;

            displayedSeconds[side] = seconds;
            string value = seconds < 0 ? "--:--" : $"{seconds / 60:00}:{seconds % 60:00}";
            foreach (Table table in tables)
            {
                if (table != null)
                    table.ClockDisplays[side].text = value;
            }
        }

        private void UpdateTable(Table table)
        {
            for (int side = 0; side < table.TurnLights.Length; side++)
            {
                bool active = game.Outcome == ChessGameOutcome.InProgress && (int)game.ActiveColor == side;
                table.TurnLights[side].sharedMaterial = finishes[active ? 5 : 6];
            }

            for (int id = 0; id < PieceCount; id++)
            {
                ChessPieceInteractable source = sources[id];
                XRGrabInteractable miniature = table.Pieces[id];
                bool visible = source != null && !source.IsCaptured && source.CurrentSquare != null;
                if (!visible)
                {
                    if (miniature != null)
                        miniature.gameObject.SetActive(false);
                    continue;
                }

                if (miniature == null || table.Types[id] != source.PieceType)
                {
                    if (miniature != null)
                        Destroy(miniature.gameObject);
                    miniature = CreateGrabbablePiece(table, source);
                    table.Pieces[id] = miniature;
                    table.Types[id] = source.PieceType;
                }

                ChessBoardSquare square = source.CurrentSquare;
                XRGrabInteractable fullSizeGrab = source.GetComponent<XRGrabInteractable>();
                bool canGrab = fullSizeGrab != null && fullSizeGrab.enabled && !fullSizeGrab.isSelected;
                bool isHeld = miniature == heldMiniature;
                miniature.enabled = canGrab && (heldMiniature == null || (isHeld && heldOrigin == square));
                if (!miniature.isSelected)
                    miniature.transform.localPosition = SquareCenter(square.FileIndex, square.RankIndex, table.Flipped);
                miniature.gameObject.SetActive(true);
            }
        }

        private XRGrabInteractable CreateGrabbablePiece(Table table, ChessPieceInteractable source)
        {
            Transform miniature = CopyPiece(table.Root, source);
            miniature.gameObject.SetActive(false);
            BoxCollider collider = miniature.gameObject.AddComponent<BoxCollider>();
            collider.center = new Vector3(0f, 0.036f, 0f);
            collider.size = new Vector3(0.056f, 0.085f, 0.056f);
            Rigidbody body = miniature.gameObject.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;

            XRGrabInteractable grab = miniature.gameObject.AddComponent<XRGrabInteractable>();
            grab.colliders.Add(collider);
            grab.movementType = XRBaseInteractable.MovementType.Instantaneous;
            grab.useDynamicAttach = true;
            grab.smoothPosition = false;
            grab.trackRotation = false;
            grab.throwOnDetach = false;
            grab.attachEaseInTime = 0f;
            grab.addDefaultGrabTransformers = false;
            ChessPieceGrabTransformer transformer = miniature.gameObject.AddComponent<ChessPieceGrabTransformer>();
            transformer.ConfigureMiniature(table.Root, BoardHeight);
            grab.AddSingleGrabTransformer(transformer);
            grab.selectEntered.AddListener(_ => BeginTableMove(source, grab));
            grab.selectExited.AddListener(args => EndTableMove(table, source, grab, args));
            return grab;
        }

        private void BeginTableMove(ChessPieceInteractable source, XRGrabInteractable grab)
        {
            if (heldMiniature != null)
                return;

            ChessNetworkMoveCoordinator coordinator = ChessNetworkMoveCoordinator.Instance;
            if (coordinator == null || !coordinator.IsOnline)
                coordinator = null;
            bool allowed = coordinator != null ? coordinator.BeginLocalGrab(source) : game.BeginMove(source);
            if (!allowed)
                return;

            heldMiniature = grab;
            heldOrigin = source.CurrentSquare;
            heldCoordinator = coordinator;
            ChessAudio.PlayAt(ChessSfx.Grab, grab.transform.position);
        }

        private void EndTableMove(Table table, ChessPieceInteractable source, XRGrabInteractable grab, SelectExitEventArgs args)
        {
            if (heldMiniature != grab)
                return;

            ChessBoardSquare origin = heldOrigin;
            ChessNetworkMoveCoordinator coordinator = heldCoordinator;
            heldMiniature = null;
            heldOrigin = null;
            heldCoordinator = null;
            game.CancelMove();

            if (args.isCanceled || source == null || source.IsCaptured || source.CurrentSquare != origin)
                return;

            ChessBoardSquare destination = FindDropSquare(table, grab.transform.position);
            if (destination == origin)
                return;

            ChessNetworkMoveCoordinator currentCoordinator = ChessNetworkMoveCoordinator.Instance;
            bool online = currentCoordinator != null && currentCoordinator.IsOnline;
            XRGrabInteractable fullSizeGrab = source.GetComponent<XRGrabInteractable>();
            if (destination == null || fullSizeGrab == null || !fullSizeGrab.enabled || fullSizeGrab.isSelected ||
                online != (coordinator != null) || (online && currentCoordinator != coordinator))
            {
                ChessAudio.PlayAt(ChessSfx.Invalid, grab.transform.position);
                return;
            }

            if (online)
                coordinator.SubmitReleasedMove(source, origin, destination, true);
            else if (game.TryMove(source, destination))
                game.FinishMovePresentation();
            else
                ChessAudio.PlayAt(ChessSfx.Invalid, grab.transform.position);
        }

        private ChessBoardSquare FindDropSquare(Table table, Vector3 worldPosition)
        {
            Vector3 local = table.Root.InverseTransformPoint(worldPosition);
            float dropLimit = CellSize * 4f + DropEdgeTolerance;
            if (Mathf.Abs(local.x) > dropLimit || Mathf.Abs(local.z) > dropLimit)
                return null;

            float direction = table.Flipped ? -1f : 1f;
            int file = Mathf.Clamp(Mathf.FloorToInt(local.x * direction / CellSize + 4f), 0, 7);
            int rank = Mathf.Clamp(Mathf.FloorToInt(local.z * direction / CellSize + 4f), 0, 7);
            return game.FindSquareByIndex(rank * 8 + file);
        }

        private Material SquareFinish(int file, int rank) => finishes[(file + rank) % 2 == 0 ? 4 : 3];

        private Table BuildTable(Transform spawn, bool flipped)
        {
            if (spawn == null)
                return null;

            Transform root = new GameObject(flipped ? "Black Mini Chess Table" : "White Mini Chess Table").transform;
            root.SetParent(transform);
            root.SetPositionAndRotation(spawn.position + spawn.forward * TableDistance, spawn.rotation);
            root.gameObject.SetActive(false);
            Table table = new Table { Root = root, Flipped = flipped };

            Block(root, "Tabletop", new Vector3(0f, 0.678f, 0f), new Vector3(0.95f, 0.054f, 0.59f), finishes[0]);
            Block(root, "Brass edge", new Vector3(0f, 0.705f, 0f), new Vector3(0.96f, 0.007f, 0.60f), finishes[2]);
            Block(root, "Board frame", new Vector3(0f, 0.714f, 0f), new Vector3(0.57f, 0.025f, 0.57f), finishes[1]);

            for (int rank = 0; rank < 8; rank++)
            {
                for (int file = 0; file < 8; file++)
                {
                    Vector3 center = SquareCenter(file, rank, flipped) - Vector3.up * 0.005f;
                    string squareName = $"{(char)('a' + file)}{rank + 1}";
                    ChessBoardSquare source = game.FindSquareByIndex(rank * 8 + file);
                    Material material = source != null && source.TryGetComponent(out Renderer renderer)
                        ? renderer.sharedMaterial
                        : SquareFinish(file, rank);
                    Block(root, squareName, center, new Vector3(CellSize * 0.99f, 0.01f, CellSize * 0.99f), material);
                }

                Vector3 edge = SquareCenter(rank, rank, flipped);
                Label(root, ((char)('a' + rank)).ToString(), new Vector3(edge.x, BoardHeight, -0.265f), CoordinateTextSize);
                Label(root, (rank + 1).ToString(), new Vector3(-0.265f, BoardHeight, edge.z), CoordinateTextSize);
            }

            for (int side = 0; side < table.TurnLights.Length; side++)
            {
                bool white = side == (int)ChessPieceColor.White;
                float x = white == !flipped ? -0.375f : 0.375f;
                Transform clock = new GameObject(white ? "White Chess Clock" : "Black Chess Clock").transform;
                clock.SetParent(root, false);
                clock.localPosition = new Vector3(x, 0.728f, 0.025f);
                clock.localRotation = Quaternion.Euler(-12f, 0f, 0f);
                Block(clock, "Brass case", Vector3.zero, new Vector3(TurnFrameWidth, 0.027f, 0.077f), finishes[2]);
                Block(clock, "Clock face", Vector3.up * 0.016f, new Vector3(0.101f, 0.006f, 0.069f), finishes[1]);
                table.TurnLights[side] = Block(clock, "Turn indicator", new Vector3(0f, 0.020f, 0.027f),
                    new Vector3(0.091f, 0.003f, 0.005f), finishes[6]);

                Canvas face = new GameObject("Clock Text", typeof(RectTransform), typeof(Canvas)).GetComponent<Canvas>();
                face.renderMode = RenderMode.WorldSpace;
                RectTransform faceRect = (RectTransform)face.transform;
                faceRect.SetParent(clock, false);
                faceRect.localPosition = Vector3.up * 0.021f;
                faceRect.localRotation = Quaternion.Euler(90f, 0f, 0f);
                faceRect.localScale = Vector3.one * 0.001f;
                faceRect.sizeDelta = new Vector2(91f, 60f);
                table.ClockDisplays[side] = ClockLabel(faceRect, "--:--", 4f, 16);
                ClockLabel(faceRect, white ? "WHITE" : "BLACK", -16f, 10);
            }

            return table;
        }

        private static Text ClockLabel(RectTransform face, string value, float verticalOffset, int fontSize)
        {
            Text text = new GameObject(value, typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            RectTransform rect = text.rectTransform;
            rect.SetParent(face, false);
            rect.sizeDelta = new Vector2(face.rect.width, 22f);
            rect.anchoredPosition = new Vector2(0f, verticalOffset);
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = fontSize;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = new Color(0.98f, 0.94f, 0.83f);
            text.raycastTarget = false;
            text.text = value;
            return text;
        }

        private static Vector3 SquareCenter(int file, int rank, bool flipped)
        {
            float direction = flipped ? -1f : 1f;
            return new Vector3((file - 3.5f) * CellSize * direction, BoardHeight, (rank - 3.5f) * CellSize * direction);
        }

        private static Transform CopyPiece(Transform table, ChessPieceInteractable source)
        {
            Transform miniature = new GameObject($"{source.PieceColor} {source.PieceType}").transform;
            miniature.SetParent(table, false);
            miniature.rotation = source.transform.rotation;
            Transform model = new GameObject("Model").transform;
            model.SetParent(miniature, false);
            Bounds bounds = default;
            bool hasBounds = false;

            foreach (MeshFilter filter in source.GetComponentsInChildren<MeshFilter>())
            {
                if (filter.sharedMesh == null || !filter.TryGetComponent(out MeshRenderer original) || !original.enabled)
                    continue;

                Transform mesh = new GameObject(filter.name).transform;
                mesh.SetParent(model, false);
                mesh.localPosition = source.transform.InverseTransformPoint(filter.transform.position);
                mesh.localRotation = Quaternion.Inverse(source.transform.rotation) * filter.transform.rotation;
                Vector3 sourceScale = source.transform.lossyScale;
                Vector3 meshScale = filter.transform.lossyScale;
                mesh.localScale = new Vector3(meshScale.x / sourceScale.x, meshScale.y / sourceScale.y, meshScale.z / sourceScale.z);
                mesh.gameObject.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
                MeshRenderer renderer = mesh.gameObject.AddComponent<MeshRenderer>();
                renderer.sharedMaterials = original.sharedMaterials;
                renderer.shadowCastingMode = ShadowCastingMode.Off;

                Bounds worldBounds = renderer.bounds;
                if (hasBounds)
                    bounds.Encapsulate(worldBounds);
                else
                    bounds = worldBounds;
                hasBounds = true;
            }

            if (hasBounds)
            {
                float width = Mathf.Max(bounds.size.x, bounds.size.z);
                float scale = Mathf.Min(0.075f / Mathf.Max(bounds.size.y, 0.0001f), 0.047f / Mathf.Max(width, 0.0001f));
                Vector3 baseCenter = new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
                model.localPosition = -miniature.InverseTransformPoint(baseCenter) * scale;
                model.localScale = Vector3.one * scale;
            }

            return miniature;
        }

        private static MeshRenderer Block(Transform root, string name, Vector3 position, Vector3 size, Material material)
        {
            GameObject block = GameObject.CreatePrimitive(PrimitiveType.Cube);
            block.name = name;
            block.transform.SetParent(root, false);
            block.transform.localPosition = position;
            block.transform.localScale = size;
            // The preview table must not intercept the existing board interaction.
            Collider collider = block.GetComponent<Collider>();
            collider.enabled = false;
            Destroy(collider);
            MeshRenderer renderer = block.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            return renderer;
        }

        private static TextMesh Label(Transform root, string value, Vector3 position, float size)
        {
            TextMesh label = new GameObject(value).AddComponent<TextMesh>();
            label.transform.SetParent(root, false);
            label.transform.localPosition = position + Vector3.up * 0.002f;
            label.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            label.text = value;
            label.anchor = TextAnchor.MiddleCenter;
            label.fontSize = 48;
            label.characterSize = size;
            label.color = new Color(0.96f, 0.79f, 0.52f);
            return label;
        }

        private static Material Finish(Shader shader, Color color, float smoothness)
        {
            Material material = new Material(shader) { color = color };
            material.SetFloat("_Smoothness", smoothness);
            return material;
        }

        private void OnDestroy()
        {
            foreach (Material finish in finishes)
                Destroy(finish);
        }
    }
}
