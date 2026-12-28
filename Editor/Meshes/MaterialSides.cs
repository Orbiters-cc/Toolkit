using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

namespace Orbiters.Toolkit.Editor
{
    /// <summary>
    /// Whether a material shows the back of its faces, and whether the mesh part it covers needs that: fur cards,
    /// feathers and planes are open surfaces seen from both sides, while a closed body never shows its inside. A part is
    /// open when many of its edges belong to a single triangle (Rexouium: body 0.01 %, eyes 2 %, feathers 24–34 %, tail
    /// fur cards 100 %). Unity's Standard shader always hides back faces.
    /// </summary>
    public static class MaterialSides
    {
        public const float OpenThreshold = .15f;
        private static readonly ConcurrentDictionary<(int mesh, int revision, int submesh, int vertices, int indices), float> ratios = new ConcurrentDictionary<(int, int, int, int, int), float>();

        public static bool IsStandard(Material material) =>
            material && material.shader && (material.shader.name == "Standard" || material.shader.name == "Standard (Specular setup)");

        /// <summary>True or false when the material's culling is known (Toon Standard's _Culling, _Cull of Poiyomi and most shaders, Standard), null otherwise.</summary>
        public static bool? ShowsBackFaces(Material material)
        {
            if (!material || !material.shader) return null;
            if (IsStandard(material)) return false;
            if (material.HasProperty("_Culling")) return material.GetFloat("_Culling") == 0;
            if (material.HasProperty("_Cull")) return material.GetFloat("_Cull") == 0;
            return null;
        }

        /// <summary>Whether the material's culling can be changed: a culling property, outside a locked (baked) shader.</summary>
        public static bool CanShowBackFaces(Material material) =>
            material && material.shader && !material.shader.name.StartsWith("Hidden/Locked/", System.StringComparison.Ordinal) &&
            (material.HasProperty("_Culling") || material.HasProperty("_Cull"));

        /// <summary>Turns culling off. Record the material for Undo first.</summary>
        public static void ShowBackFaces(Material material)
        {
            if (material.HasProperty("_Culling")) material.SetFloat("_Culling", 0);
            else if (material.HasProperty("_Cull")) material.SetFloat("_Cull", 0);
        }

        /// <summary>The share of a mesh part's edges used by a single triangle, with vertices welded by position (UV seams stay closed).</summary>
        public static float OpenRatio(Mesh mesh, int submesh)
        {
            if (!Measurable(mesh, submesh)) return 0f;
            var key = Key(mesh, submesh);
            return ratios.TryGetValue(key, out float known) ? known : ratios[key] = Ratio(mesh.vertices, mesh.GetTriangles(submesh));
        }

        private static bool Measurable(Mesh mesh, int submesh) => mesh && submesh >= 0 && submesh < mesh.subMeshCount && mesh.isReadable;
        // The revision: a mesh edited while a worker measures it is another one, never given the earlier one's answer.
        private static (int, int, int, int, int) Key(Mesh mesh, int submesh) => (mesh.GetInstanceID(), UnityEditor.EditorUtility.GetDirtyCount(mesh), submesh, mesh.vertexCount, (int)mesh.GetIndexCount(submesh));

        /// <summary>
        /// Measures mesh parts on a worker, for <see cref="OpenRatio"/> to answer at once afterwards (an avatar's take some
        /// hundred milliseconds the first time). Done already when all of them are known.
        /// </summary>
        public static Task Measure(IEnumerable<(Mesh mesh, int submesh)> parts)
        {
            var read = new List<((int, int, int, int, int) key, Vector3[] vertices, int[] triangles)>();
            var vertices = new Dictionary<Mesh, Vector3[]>();
            foreach (var (mesh, submesh) in parts)
            {
                if (!Measurable(mesh, submesh) || ratios.ContainsKey(Key(mesh, submesh))) continue;
                if (!vertices.TryGetValue(mesh, out var points)) vertices[mesh] = points = mesh.vertices;
                read.Add((Key(mesh, submesh), points, mesh.GetTriangles(submesh)));
            }
            return read.Count == 0 ? Task.CompletedTask : Task.Run(() => Parallel.ForEach(read, part => ratios[part.key] = Ratio(part.vertices, part.triangles)));
        }

        private static float Ratio(Vector3[] vertices, int[] triangles)
        {
            // Welded as the triangles name them: a small part of a large mesh reads its own vertices only. 0: not welded yet.
            var weld = new int[vertices.Length];
            var positions = new Dictionary<Vector3Int, int>(triangles.Length / 3, new CellHash());
            int Weld(int i)
            {
                if (weld[i] != 0) return weld[i];
                var cell = Vector3Int.RoundToInt(vertices[i] * 10000f);
                if (!positions.TryGetValue(cell, out int id)) { id = positions.Count + 1; positions.Add(cell, id); }
                return weld[i] = id;
            }
            var edges = new Dictionary<long, int>(triangles.Length / 2, new EdgeHash());
            for (int t = 0; t + 2 < triangles.Length; t += 3)
                for (int e = 0; e < 3; e++)
                {
                    int a = Weld(triangles[t + e]), b = Weld(triangles[t + (e + 1) % 3]);
                    if (a == b) continue;
                    long edge = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
                    edges.TryGetValue(edge, out int count);
                    edges[edge] = count + 1;
                }
            int open = 0;
            foreach (int count in edges.Values) if (count == 1) open++;
            return edges.Count > 0 ? (float)open / edges.Count : 0f;
        }

        // .NET's own hashes fold these keys onto few values (neighbouring cells, two neighbouring vertices of an edge): lookups
        // became walks of long chains, ten seconds for a tail of 17,000 fur cards.
        private sealed class CellHash : IEqualityComparer<Vector3Int>
        {
            public bool Equals(Vector3Int a, Vector3Int b) => a.x == b.x && a.y == b.y && a.z == b.z;
            public int GetHashCode(Vector3Int cell)
            {
                unchecked
                {
                    uint hash = (uint)cell.x * 0x9E3779B1u;
                    hash = (hash ^ (hash >> 15) ^ (uint)cell.y) * 0x85EBCA77u;
                    hash = (hash ^ (hash >> 13) ^ (uint)cell.z) * 0xC2B2AE3Du;
                    return (int)(hash ^ (hash >> 16));
                }
            }
        }

        private sealed class EdgeHash : IEqualityComparer<long>
        {
            public bool Equals(long a, long b) => a == b;
            public int GetHashCode(long edge) => unchecked((int)(((ulong)edge * 0x9E3779B97F4A7C15UL) >> 32));
        }

        public static bool IsOpen(Mesh mesh, int submesh) => OpenRatio(mesh, submesh) >= OpenThreshold;
    }
}
