using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using Orbiters.Toolkit.Meshes;
using Orbiters.Toolkit.Storage;
using Unity.Collections;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Orbiters.Toolkit.Editor.Meshes
{
    /// <summary>
    /// Saves meshes as native <c>.asset</c> files: the only kind of import that costs milliseconds, since no model
    /// importer runs. A tool that edits meshes commits here instead of rewriting an FBX, which would re-import for
    /// tens of seconds on a body with many blendshapes. A new mesh never takes the place of another asset that has
    /// its name (two avatars both have a "Body"); a mesh made again from one of the tool's own assets replaces that
    /// asset in place, so every renderer and prefab that points at it keeps pointing at it.
    /// </summary>
    public static class MeshAssets
    {
        /// <summary>Where a product keeps the meshes it made: <c>Assets/Orbiters/&lt;product&gt;/Meshes/&lt;owner&gt;</c>.</summary>
        public static string Folder(string product, string owner) =>
            "Assets/Orbiters/" + Clean(product) + "/Meshes/" + Clean(owner);

        /// <summary>
        /// Writes <paramref name="mesh"/> as a new asset: <c>folder/name.asset</c>, or <c>name 1.asset</c>,
        /// <c>name 2.asset</c>… when that file exists already. Returns the asset: <paramref name="mesh"/> itself, or a copy
        /// of it when it is an asset already (a mesh of a model, of another file), which stays as it is.
        /// </summary>
        public static Mesh Save(Mesh mesh, string folder, string name) =>
            Save(mesh, folder, name, UnityEditor.VersionControl.Provider.enabled);

        internal static Mesh Save(Mesh mesh, string folder, string name, bool versionControlEnabled)
        {
            if (mesh == null) throw new System.ArgumentNullException(nameof(mesh));
            if (AssetDatabase.Contains(mesh)) mesh = Object.Instantiate(mesh);
            EnsureFolder(folder);
            string path = AssetDatabase.GenerateUniqueAssetPath(folder + "/" + Clean(name) + ".asset");
            mesh.name = Path.GetFileNameWithoutExtension(path);
            CreateNew(path, versionControlEnabled, () => AssetDatabase.CreateAsset(mesh, path));
            AssetDatabase.SaveAssetIfDirty(mesh);
            return mesh;
        }

        // A body with hundreds of shapes takes seconds to write as YAML. Mixed writes a plain native
        // Mesh in binary with the usual file ID. Limit the switch to CreateAsset. Later edits, including
        // Replace, follow the project's setting again. Never discard pending edits of the settings.
        // Text stays where version control may take every asset for text and damage a binary one.
        internal static void CreateNew(string path, bool versionControlEnabled, System.Action create)
        {
            if (EditorSettings.serializationMode != SerializationMode.ForceText || File.Exists(path)
                || versionControlEnabled || GitLineEndings.MayRewrite(path))
            {
                create();
                return;
            }

            var settings = Resources.FindObjectsOfTypeAll<EditorSettings>();
            if (settings.Length != 1 || EditorUtility.IsDirty(settings[0]))
            {
                create();
                return;
            }

            using var serialized = new SerializedObject(settings[0]);
            var mode = serialized.FindProperty("m_SerializationMode");
            if (mode != null && mode.editable && mode.intValue == (int)SerializationMode.ForceText)
            {
                System.DateTime? saved = null;
                try
                {
                    if (TryMixed(serialized, mode))
                    {
                        // Not to be saved: an import callback that saves the project would write Mixed into its settings.
                        EditorUtility.ClearDirty(settings[0]);
                        saved = File.GetLastWriteTimeUtc(SettingsFile);
                        create();
                        return;
                    }
                }
                finally
                {
                    // A callback changed another setting: it stays to be saved. One that saved it wrote Mixed too (and the
                    // settings file in binary): saved again at once (SaveAssetIfDirty
                    // leaves project settings alone; the callback has just saved the rest).
                    bool written = saved.HasValue && File.GetLastWriteTimeUtc(SettingsFile) != saved.Value;
                    bool pending = saved.HasValue && EditorUtility.IsDirty(settings[0]);
                    if (EditorSettings.serializationMode != SerializationMode.ForceText)
                    {
                        serialized.Update();
                        mode.intValue = (int)SerializationMode.ForceText;
                        serialized.ApplyModifiedPropertiesWithoutUndo();
                    }
                    if (pending || written) EditorUtility.SetDirty(settings[0]);
                    else EditorUtility.ClearDirty(settings[0]);
                    if (written) AssetDatabase.SaveAssets();
                }
            }
            create();
        }

        private const string SettingsFile = "ProjectSettings/EditorSettings.asset";

        private static bool TryMixed(SerializedObject settings, SerializedProperty mode)
        {
            try
            {
                mode.intValue = (int)SerializationMode.Mixed;
                return settings.ApplyModifiedPropertiesWithoutUndo() && EditorSettings.serializationMode == SerializationMode.Mixed;
            }
            catch (System.Exception)
            {
                // A Unity version that cannot switch modes still supports a normal text save.
                return false;
            }
        }

        /// <summary>
        /// Copies <paramref name="mesh"/> into the asset <paramref name="existing"/> (its file, name and GUID stay, so
        /// references to it hold) and returns <paramref name="existing"/>. <paramref name="mesh"/> is destroyed unless it
        /// is an asset itself: the caller must not keep using it. <paramref name="existing"/> must be a mesh of the project's
        /// own files (<c>.asset</c>...): a mesh a model importer made (an FBX's) would lose the change at its next import.
        /// </summary>
        public static Mesh Replace(Mesh mesh, Mesh existing)
        {
            if (mesh == null) throw new System.ArgumentNullException(nameof(mesh));
            if (!IsNativeAsset(existing)) throw new System.ArgumentException("Not a mesh asset of the project's own (a model's meshes are made again at each import).", nameof(existing));
            if (mesh == existing) return existing;
            string name = existing.name;
            // Every renderer and prefab points at this asset: a copy that fails half way puts the old mesh back instead of
            // leaving it cleared for the next save to write out.
            var backup = Object.Instantiate(existing);
            try
            {
                CopyInto(mesh, existing, CanKeepShapes(mesh, existing));
            }
            catch
            {
                CopyInto(backup, existing, false);
                existing.name = name;
                throw;
            }
            finally
            {
                Object.DestroyImmediate(backup);
            }
            existing.name = name;
            EditorUtility.SetDirty(existing);
            AssetDatabase.SaveAssetIfDirty(existing);
            if (!AssetDatabase.Contains(mesh)) Object.DestroyImmediate(mesh);
            return existing;
        }

        // A second sculpt usually changes only the base. Replaying hundreds of unchanged frames costs
        // much more than reading them. Only omit Clear and the replay for the same layout and topology.
        // Another editor may have replaced a frame without changing the name, counts or dirty state.
        internal static bool CanKeepShapes(Mesh from, Mesh to)
        {
            int count = from.blendShapeCount;
            if (count == 0 || count != to.blendShapeCount || from.vertexCount != to.vertexCount ||
                from.indexFormat != to.indexFormat || from.subMeshCount != to.subMeshCount ||
                !from.GetVertexAttributes().AsSpan().SequenceEqual(to.GetVertexAttributes())) return false;
            for (int i = 0; i < from.subMeshCount; i++)
                if (from.GetTopology(i) != to.GetTopology(i) || from.GetBaseVertex(i) != to.GetBaseVertex(i) ||
                    !from.GetIndices(i, false).AsSpan().SequenceEqual(to.GetIndices(i, false))) return false;

            int n = from.vertexCount;
            var a = new Vector3[n]; var b = new Vector3[n];
            var an = new Vector3[n]; var bn = new Vector3[n];
            var at = new Vector3[n]; var bt = new Vector3[n];
            for (int i = 0; i < count; i++)
            {
                int frames = from.GetBlendShapeFrameCount(i);
                if (from.GetBlendShapeName(i) != to.GetBlendShapeName(i) || frames != to.GetBlendShapeFrameCount(i)) return false;
                for (int f = 0; f < frames; f++)
                {
                    if (from.GetBlendShapeFrameWeight(i, f) != to.GetBlendShapeFrameWeight(i, f)) return false;
                    from.GetBlendShapeFrameVertices(i, f, a, an, at);
                    to.GetBlendShapeFrameVertices(i, f, b, bn, bt);
                    if (!Same(a, b) || !Same(an, bn) || !Same(at, bt)) return false;
                }
            }
            return true;

            // Vector3's == tolerates small changes. Even a small normal or tangent edit must be copied.
            static bool Same(Vector3[] x, Vector3[] y) =>
                MemoryMarshal.AsBytes(x.AsSpan()).SequenceEqual(MemoryMarshal.AsBytes(y.AsSpan()));
        }

        // Every part of a mesh, written through the mesh API. EditorUtility.CopySerialized leaves a skinned mesh's vertices as
        // they were (Unity 2022.3; with Clear first it leaves none): Mixer's in-place commits of skinned meshes kept the old
        // shape.
        private static void CopyInto(Mesh from, Mesh to, bool keepShapes)
        {
            // SetIndices below deliberately skips bounds calculation. Discard old part bounds
            // just as Clear does, even when keeping the shape frames.
            if (keepShapes) to.subMeshCount = 0;
            else to.Clear();
            to.indexFormat = from.indexFormat;
            to.SetVertices(from.vertices);
            if (from.HasVertexAttribute(VertexAttribute.Normal)) to.SetNormals(from.normals);
            if (from.HasVertexAttribute(VertexAttribute.Tangent)) to.SetTangents(from.tangents);
            if (from.HasVertexAttribute(VertexAttribute.Color)) to.SetColors(from.colors);
            var buffer = new List<Vector4>();
            for (int channel = 0; channel < 8; channel++)
            {
                var attribute = VertexAttribute.TexCoord0 + channel;
                if (!from.HasVertexAttribute(attribute)) continue;
                int dimension = from.GetVertexAttributeDimension(attribute);
                from.GetUVs(channel, buffer);
                if (dimension <= 2) to.SetUVs(channel, buffer.ConvertAll(uv => (Vector2)uv));
                else if (dimension == 3) to.SetUVs(channel, buffer.ConvertAll(uv => (Vector3)uv));
                else to.SetUVs(channel, buffer);
            }
            var counts = from.GetBonesPerVertex();
            if (counts.Length > 0)
                using (var perVertex = new NativeArray<byte>(counts, Allocator.Temp))
                using (var weights = new NativeArray<BoneWeight1>(from.GetAllBoneWeights(), Allocator.Temp))
                    to.SetBoneWeights(perVertex, weights);
            to.bindposes = from.bindposes;
            to.subMeshCount = from.subMeshCount;
            // Indices as stored, with their base vertex: a 16-bit mesh reaches vertices past 65535 only through it.
            for (int s = 0; s < from.subMeshCount; s++)
                to.SetIndices(from.GetIndices(s, false), from.GetTopology(s), s, false, (int)from.GetBaseVertex(s));
            if (!keepShapes && from.blendShapeCount > 0) BlendShapeTable.Read(from).WriteTo(to);
            to.bounds = from.bounds;
        }

        /// <summary>Whether <paramref name="mesh"/> is an asset file of the project's own (not a model's) under a product's folder.</summary>
        public static bool IsOwnedBy(Mesh mesh, string product)
        {
            if (!IsNativeAsset(mesh)) return false;
            string path = AssetDatabase.GetAssetPath(mesh);
            return path.StartsWith("Assets/Orbiters/" + Clean(product) + "/", System.StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>Creates the folder (and its parents) through the asset database without a full refresh.</summary>
        public static void EnsureFolder(string folder)
        {
            folder = folder.Replace('\\', '/').TrimEnd('/');
            if (AssetDatabase.IsValidFolder(folder)) return;
            string parent = Path.GetDirectoryName(folder)?.Replace('\\', '/');
            string leaf = Path.GetFileName(folder);
            if (string.IsNullOrEmpty(parent)) return;
            EnsureFolder(parent);
            if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder(parent, leaf);
        }

        private static bool IsNativeAsset(Mesh mesh) => mesh != null && AssetDatabase.Contains(mesh) && AssetDatabase.IsNativeAsset(mesh);

        /// <summary>
        /// <paramref name="name"/> as a file or folder name (<see cref="SafePaths.FileName"/>): separators and reserved characters
        /// become "_", never "." or "..", never a device name (CON, NUL...), at most 64 characters; "Mesh" when nothing is left.
        /// </summary>
        public static string Clean(string name) => SafePaths.FileName(name, "Mesh");
    }
}
