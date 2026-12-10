using System;
using System.Collections.Generic;
using System.IO;
using Orbiters.Toolkit.Editor.Animations;
using Orbiters.Toolkit.Editor.Storage;
using UnityEditor;
using UnityEngine;

namespace Orbiters.Toolkit.Editor.Photoshoot
{
    /// <summary>
    /// The editor's half of <see cref="PhotoshootPoses"/>: a pose taken from a humanoid animation in the project (an .anim,
    /// or a model's clip), which needs Unity's importer and asset database.
    /// </summary>
    internal static class PhotoshootPoseImport
    {
        /// <summary>An animation file, or a model that may carry clips.</summary>
        internal static bool IsAnimationFile(string path) =>
            string.Equals(Path.GetExtension(path ?? string.Empty), ".anim", StringComparison.OrdinalIgnoreCase) || AnimationExtraction.IsModelFile(path);

        /// <summary>The clips of an animation or model in this project, chosen as a file on disk or an asset path.</summary>
        internal static List<AnimationClip> ClipsIn(string file)
        {
            string asset = AssetPaths.IsProjectPath(file) ? AssetPaths.Normalize(file) : AssetPaths.FromFullPath(file);
            if (asset == null) throw new InvalidOperationException(Path.GetFileName(file) + " is not in this project: import it first.");
            var clips = AnimationExtraction.Clips(asset);
            if (clips.Count == 0) throw new InvalidOperationException(Path.GetFileName(file) + " has no animations.");
            return clips;
        }

        /// <summary>Saves the clip's pose and returns its file. Only humanoid animations pose any avatar.</summary>
        internal static string Add(AnimationClip clip)
        {
            if (clip == null) throw new ArgumentNullException(nameof(clip));
            string name = Name(clip);
            if (!clip.humanMotion) throw new InvalidOperationException(name + " is not a humanoid animation (a model's needs its rig set to Humanoid).");
            string path = PhotoshootPoses.Library.NewPath(name, PhotoshootPoses.PoseExtension);
            PhotoshootPoses.Write(clip, path);
            return path;
        }

        /// <summary>An .anim keeps its name; a model's clip is named after the model, with the clip's name when it has several.</summary>
        internal static string Name(AnimationClip clip)
        {
            string path = AssetDatabase.GetAssetPath(clip);
            if (string.IsNullOrEmpty(path) || AssetDatabase.GetMainAssetTypeAtPath(path) == typeof(AnimationClip)) return clip.name;
            string model = Path.GetFileNameWithoutExtension(path);
            return AnimationExtraction.Clips(path).Count > 1 ? model + " " + clip.name : model;
        }
    }
}
