using UnityEngine;

namespace Orbiters.Toolkit.Editor
{
    /// <summary>Compute culling bounds from posed geometry in the renderer's root-bone space.</summary>
    public static class SkinnedMeshBounds
    {
        public static void Refresh(SkinnedMeshRenderer renderer)
        {
            if (renderer == null || renderer.sharedMesh == null) return;
            var baked = new Mesh();
            try
            {
                renderer.BakeMesh(baked);
                Refresh(renderer, baked.vertices);
            }
            finally { Object.DestroyImmediate(baked); }
        }

        /// <summary>
        /// Maps vertices from <see cref="SkinnedMeshRenderer.BakeMesh(Mesh)"/> to world space. A bake posed by bones leaves
        /// out the renderer's own scale, so only its position and rotation apply; with the full matrix a scaled mesh (hair or
        /// accessories imported at another scale) would be measured many times too large or too small. A renderer its bones do
        /// not pose (none, or a mesh without bind poses: moved by its blendshapes only, like N4N0's ball) bakes its mesh as it
        /// stands, in its own space: the full matrix applies.
        /// </summary>
        public static Matrix4x4 BakedToWorld(SkinnedMeshRenderer renderer) =>
            PosedByBones(renderer) ? Matrix4x4.TRS(renderer.transform.position, renderer.transform.rotation, Vector3.one) : renderer.transform.localToWorldMatrix;

        /// <summary>Whether <see cref="SkinnedMeshRenderer.BakeMesh(Mesh)"/> poses the mesh by the renderer's bones.</summary>
        public static bool PosedByBones(SkinnedMeshRenderer renderer) =>
            renderer != null && renderer.sharedMesh != null && renderer.bones.Length > 0 && renderer.sharedMesh.bindposes.Length > 0;

        /// <summary>Same, from vertices the caller already baked with <see cref="SkinnedMeshRenderer.BakeMesh(Mesh)"/>.</summary>
        public static void Refresh(SkinnedMeshRenderer renderer, Vector3[] bakedVertices)
        {
            if (renderer == null || bakedVertices == null || bakedVertices.Length == 0) return;
            var boundsRoot = renderer.rootBone != null ? renderer.rootBone : renderer.transform;
            var matrix = boundsRoot.worldToLocalMatrix * BakedToWorld(renderer);
            var bounds = new Bounds(matrix.MultiplyPoint3x4(bakedVertices[0]), Vector3.zero);
            for (int i = 1; i < bakedVertices.Length; i++) bounds.Encapsulate(matrix.MultiplyPoint3x4(bakedVertices[i]));
            // Keep a small margin for floating-point error at frustum edges: at least 2 mm in the world on each axis, whatever
            // the root bone's scale on it (a centimetre rig's bones are at 100: 0.002 of its units are 20 cm).
            bounds.Expand(Margin(boundsRoot.localToWorldMatrix, bounds.size.magnitude * 0.02f));
            renderer.localBounds = bounds;
        }

        /// <summary>
        /// The margin on each local axis of a space (<paramref name="toWorld"/>) that is 2 mm long in the world, and at least
        /// <paramref name="least"/>. An axis at scale 1 (within float noise) gets exactly 0.002; an axis flattened to nothing
        /// has no length in the world to pad and gets <paramref name="least"/> only.
        /// </summary>
        public static Vector3 Margin(Matrix4x4 toWorld, float least)
        {
            var margin = Vector3.zero;
            for (int axis = 0; axis < 3; axis++)
            {
                float length = ((Vector3)toWorld.GetColumn(axis)).magnitude;
                float world = Mathf.Abs(length - 1f) <= 1e-5f ? 0.002f : length > 1e-6f ? 0.002f / length : 0f;
                margin[axis] = Mathf.Max(world, least);
            }
            return margin;
        }
    }
}
