using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ChessRoyale.Editor
{
    // The hall's columns are Unity's built-in Cylinder, which has only 20 sides. At 1.5 m across, that shows as
    // flat vertical facets and uneven highlights. This swaps their mesh for a 128-sided one with smooth
    // normals. Same size and UV layout, so nothing else in the scene changes. Not touching chess pieces.
    public static class ChessRoyaleSmoothColumns
    {
        private const int Segments = 128;
        private const string MeshPath = "Assets/ChessRoyale/Meshes/SmoothColumnCylinder.asset";
        private static readonly HashSet<string> PartNames = new HashSet<string> { "Shaft", "Lower Ring", "Upper Ring" };

        [MenuItem("Tools/Chess Royale/Smooth Hall Columns")]
        public static void Apply()
        {
            Mesh mesh = LoadOrCreateMesh();
            int changed = 0;

            foreach (MeshFilter filter in Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                Transform parent = filter.transform.parent;
                if (parent == null || !parent.name.StartsWith("Column ") || !PartNames.Contains(filter.name))
                    continue;
                if (filter.sharedMesh == mesh)
                    continue;

                Undo.RecordObject(filter, "Smooth hall column");
                filter.sharedMesh = mesh;
                EditorUtility.SetDirty(filter);
                changed++;
            }

            if (changed > 0)
                EditorSceneManager.MarkAllScenesDirty();
            Debug.Log($"Chess Royale: smoothed {changed} column parts. Save the scene (Ctrl+S) to keep it.");
        }

        private static Mesh LoadOrCreateMesh()
        {
            Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(MeshPath);
            if (existing != null)
                return existing;

            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(MeshPath));
            Mesh mesh = BuildCylinder();
            AssetDatabase.CreateAsset(mesh, MeshPath);
            AssetDatabase.SaveAssets();
            return mesh;
        }

        // Same proportions as Unity's Cylinder: radius 0.5, height 2 (y from -1 to 1).
        private static Mesh BuildCylinder()
        {
            const float radius = 0.5f;
            const float halfHeight = 1f;
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var triangles = new List<int>();

            // Side wall: one extra column of vertices so the texture seam is clean and normals stay smooth.
            for (int i = 0; i <= Segments; i++)
            {
                float t = (float)i / Segments;
                float angle = t * Mathf.PI * 2f;
                float x = Mathf.Cos(angle);
                float z = Mathf.Sin(angle);
                Vector3 normal = new Vector3(x, 0f, z);
                vertices.Add(new Vector3(x * radius, -halfHeight, z * radius));
                normals.Add(normal);
                uvs.Add(new Vector2(t, 0f));
                vertices.Add(new Vector3(x * radius, halfHeight, z * radius));
                normals.Add(normal);
                uvs.Add(new Vector2(t, 1f));
            }

            for (int i = 0; i < Segments; i++)
            {
                int a = i * 2;
                int b = a + 1;
                int c = a + 2;
                int d = a + 3;
                triangles.Add(a); triangles.Add(b); triangles.Add(c);
                triangles.Add(c); triangles.Add(b); triangles.Add(d);
            }

            AddCap(vertices, normals, uvs, triangles, halfHeight, radius, true);
            AddCap(vertices, normals, uvs, triangles, -halfHeight, radius, false);

            var mesh = new Mesh { name = "SmoothColumnCylinder" };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            return mesh;
        }

        private static void AddCap(List<Vector3> vertices, List<Vector3> normals, List<Vector2> uvs,
            List<int> triangles, float y, float radius, bool top)
        {
            int center = vertices.Count;
            Vector3 normal = top ? Vector3.up : Vector3.down;
            vertices.Add(new Vector3(0f, y, 0f));
            normals.Add(normal);
            uvs.Add(new Vector2(0.5f, 0.5f));

            for (int i = 0; i <= Segments; i++)
            {
                float angle = (float)i / Segments * Mathf.PI * 2f;
                float x = Mathf.Cos(angle);
                float z = Mathf.Sin(angle);
                vertices.Add(new Vector3(x * radius, y, z * radius));
                normals.Add(normal);
                uvs.Add(new Vector2(0.5f + x * 0.5f, 0.5f + z * 0.5f));
            }

            for (int i = 0; i < Segments; i++)
            {
                int a = center + 1 + i;
                int b = a + 1;
                if (top)
                {
                    triangles.Add(center); triangles.Add(b); triangles.Add(a);
                }
                else
                {
                    triangles.Add(center); triangles.Add(a); triangles.Add(b);
                }
            }
        }
    }
}
