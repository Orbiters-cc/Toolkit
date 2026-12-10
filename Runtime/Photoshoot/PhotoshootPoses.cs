using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Orbiters.Toolkit.Editor.Photoshoot
{
    /// <summary>
    /// Poses the user adds to the photoshoot from humanoid animations in a project (an .anim, or a model's clip). A pose is
    /// what the photoshoot samples, every curve's value at the clip's start, saved in their own
    /// <see cref="PhotoshootLibrary{T}"/> so every project offers it, also without the animation.
    /// </summary>
    internal static class PhotoshootPoses
    {
        private const string Extension = ".json";
        internal const string PoseExtension = Extension;
        internal static readonly PhotoshootLibrary<AnimationClip> Library =
            new PhotoshootLibrary<AnimationClip>(() => PhotoshootLibrary.UserFolder("Poses"), Read, Extension);

        [Serializable]
        private sealed class StoredPose
        {
            public List<StoredValue> values = new List<StoredValue>();
        }

        [Serializable]
        private sealed class StoredValue
        {
            public string path;
            /// <summary>"Namespace.Type, Assembly": no version, so a pose saved in one Unity opens in another.</summary>
            public string type;
            public string property;
            public float value;
        }

        internal static IEnumerable<string> Files() => Library.Files();

        /// <summary>The pose's clip, read again when its file changed; null when it can't be read.</summary>
        internal static AnimationClip Load(string path) => Library.Load(path);

        internal static void Remove(string path) => Library.Remove(path);

        /// <summary>
        /// Takes a saved pose file (a copy a project kept with its photoshoot setup) back into the library under its own
        /// name and returns the library's file.
        /// </summary>
        internal static string Restore(string file, string name)
        {
#if !UNITY_EDITOR
            throw new InvalidOperationException("A player does not write into the library.");
#endif
            if (!string.Equals(Path.GetExtension(file), Extension, StringComparison.OrdinalIgnoreCase) || Read(file) == null)
                throw new InvalidOperationException(Path.GetFileName(file) + " is not a saved pose.");
            string path = Library.NewPath(string.IsNullOrWhiteSpace(name) ? "Pose" : name, Extension);
            File.Copy(file, path);
            return path;
        }

        internal static void Write(AnimationClip clip, string file)
        {
            var pose = new StoredPose();
            foreach (var binding in PhotoshootAssets.Curves(clip))
            {
                if (binding.Type == null) continue;
                pose.values.Add(new StoredValue
                {
                    path = binding.Path, type = binding.Type.FullName + ", " + binding.Type.Assembly.GetName().Name,
                    property = binding.Property, value = binding.Value
                });
            }
            File.WriteAllText(file, JsonUtility.ToJson(pose, true));
        }

        /// <summary>A new clip holding the saved pose, each value as a one-key curve; null when the file holds none.</summary>
        internal static AnimationClip Read(string file)
        {
            var pose = JsonUtility.FromJson<StoredPose>(File.ReadAllText(file));
            var values = (pose?.values ?? new List<StoredValue>())
                .Select(value => (value, type: string.IsNullOrEmpty(value.type) ? null : Type.GetType(value.type)))
                .Where(entry => entry.type != null && entry.value.property != null).ToList();
            if (values.Count == 0) return null;
            return PhotoshootAssets.MakeClip(Path.GetFileNameWithoutExtension(file),
                values.Select(entry => new PhotoshootCurveValue(entry.value.path ?? string.Empty, entry.type, entry.value.property, entry.value.value)).ToList());
        }
    }
}
