using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Orbiters.Toolkit.Editor.Photoshoot
{
    /// <summary>One value of a pose: a curve's value at the clip's start, as the photoshoot reads it.</summary>
    public readonly struct PhotoshootCurveValue
    {
        public readonly string Path;
        /// <summary>The animated component's type: Animator for a humanoid muscle; null when it is not known.</summary>
        public readonly Type Type;
        public readonly string Property;
        public readonly float Value;

        public PhotoshootCurveValue(string path, Type type, string property, float value)
        {
            Path = path ?? string.Empty;
            Type = type;
            Property = property ?? string.Empty;
            Value = value;
        }
    }

    /// <summary>
    /// Where the photoshoot's engine reads what is not a scene object: its built-in poses, backgrounds, shaders and fonts, a
    /// pose clip's values, and a few names. In the Unity editor that is the project's asset database, as it always was; in a
    /// player (Orbiters - N4N0's studio, which renders an avatar's built bundle without opening its project) it is the
    /// <see cref="IHost"/> the player registers, which answers from what was baked into it.
    /// </summary>
    public static class PhotoshootAssets
    {
        /// <summary>What a player answers in place of the asset database.</summary>
        public interface IHost
        {
            bool IsValidFolder(string folder);
            /// <summary>The asset paths of every asset of <paramref name="type"/> ("AnimationClip", "Texture2D", "Font") in <paramref name="folder"/>.</summary>
            IEnumerable<string> FindAssets(string type, string folder);
            T Load<T>(string assetPath) where T : UnityEngine.Object;
            string PathToGuid(string assetPath);
            string GuidToPath(string guid);
            /// <summary>The values of a clip that is not one <see cref="MakeClip"/> made (a built-in pose); null when none are known.</summary>
            IReadOnlyList<PhotoshootCurveValue> Curves(AnimationClip clip);
            /// <summary>The reference sheet's label font (the editor's own italic Inter).</summary>
            Font LabelFont();
            /// <summary>The editor's display name for a name the player knows (baked from the editor); null for others.</summary>
            string Nicify(string name);
        }

        /// <summary>The player's answers; null in the editor, where the asset database answers.</summary>
        public static IHost Host;

        // Clips made from stored values where curves cannot be set on a clip (a player).
        private static readonly ConditionalWeakTable<AnimationClip, List<PhotoshootCurveValue>> made =
            new ConditionalWeakTable<AnimationClip, List<PhotoshootCurveValue>>();

        internal static bool IsValidFolder(string folder)
        {
#if UNITY_EDITOR
            if (Host == null) return AssetDatabase.IsValidFolder(folder);
#endif
            return Host != null && Host.IsValidFolder(folder);
        }

        /// <summary>The asset paths of every <paramref name="type"/> in <paramref name="folder"/>.</summary>
        internal static IEnumerable<string> Find(string type, string folder)
        {
#if UNITY_EDITOR
            if (Host == null)
                return AssetDatabase.FindAssets("t:" + type, new[] { folder }).Select(AssetDatabase.GUIDToAssetPath);
#endif
            return Host != null ? Host.FindAssets(type, folder) ?? Enumerable.Empty<string>() : Enumerable.Empty<string>();
        }

        internal static T Load<T>(string assetPath) where T : UnityEngine.Object
        {
            if (string.IsNullOrEmpty(assetPath)) return null;
#if UNITY_EDITOR
            if (Host == null) return AssetDatabase.LoadAssetAtPath<T>(assetPath);
#endif
            return Host?.Load<T>(assetPath);
        }

        /// <summary>A shader by name, else (the editor) from its file in the package.</summary>
        internal static Shader Shader(string name, string assetPath)
        {
            var shader = UnityEngine.Shader.Find(name);
            return shader != null ? shader : Load<Shader>(assetPath);
        }

        internal static string PathToGuid(string assetPath)
        {
#if UNITY_EDITOR
            if (Host == null) return AssetDatabase.AssetPathToGUID(assetPath);
#endif
            return Host?.PathToGuid(assetPath) ?? "";
        }

        internal static string GuidToPath(string guid)
        {
#if UNITY_EDITOR
            if (Host == null) return AssetDatabase.GUIDToAssetPath(guid);
#endif
            return Host?.GuidToPath(guid) ?? "";
        }

        /// <summary>Every curve's value at the clip's start.</summary>
        internal static IReadOnlyList<PhotoshootCurveValue> Curves(AnimationClip clip)
        {
            if (clip == null) return Array.Empty<PhotoshootCurveValue>();
            if (made.TryGetValue(clip, out var values)) return values;
#if UNITY_EDITOR
            if (Host == null)
            {
                var output = new List<PhotoshootCurveValue>();
                foreach (var binding in AnimationUtility.GetCurveBindings(clip))
                {
                    var curve = AnimationUtility.GetEditorCurve(clip, binding);
                    if (curve == null) continue;
                    output.Add(new PhotoshootCurveValue(binding.path, binding.type, binding.propertyName, curve.Evaluate(0f)));
                }
                return output;
            }
#endif
            return Host?.Curves(clip) ?? Array.Empty<PhotoshootCurveValue>();
        }

        /// <summary>A new clip holding <paramref name="values"/>, each a one-key curve (in a player, values the photoshoot reads back).</summary>
        internal static AnimationClip MakeClip(string name, IReadOnlyList<PhotoshootCurveValue> values)
        {
            var clip = new AnimationClip { name = name, hideFlags = HideFlags.HideAndDontSave };
#if UNITY_EDITOR
            AnimationUtility.SetEditorCurves(clip,
                values.Select(value => EditorCurveBinding.FloatCurve(value.Path, value.Type, value.Property)).ToArray(),
                values.Select(value => new AnimationCurve(new Keyframe(0f, value.Value))).ToArray());
#else
            made.Add(clip, values.ToList());
#endif
            return clip;
        }

        /// <summary>How often the editor saw <paramref name="value"/> change (0 in a player, where nothing is edited).</summary>
        internal static int DirtyCount(UnityEngine.Object value)
        {
#if UNITY_EDITOR
            return EditorUtility.GetDirtyCount(value);
#else
            return 0;
#endif
        }

        /// <summary>A file or field name as people read it ("bow_pose" → "Bow Pose").</summary>
        internal static string Nicify(string name)
        {
#if UNITY_EDITOR
            return ObjectNames.NicifyVariableName(name);
#else
            return Host?.Nicify(name) ?? NicifyLikeTheEditor(name);
#endif
        }

        /// <summary>
        /// What <c>ObjectNames.NicifyVariableName</c> gives, for a player: a leading "m_", "_" or "k" before a capital goes,
        /// underscores become spaces, a space goes before each capital that follows a lower-case letter or starts a word after
        /// capitals, and the first letter is upper case.
        /// </summary>
        internal static string NicifyLikeTheEditor(string name)
        {
            if (string.IsNullOrEmpty(name)) return name ?? "";
            // As Unity's ObjectNames.NicifyVariableName (measured against it: StudioBuildCopiesTests): one leading "m_", "k" or
            // "_" goes, underscores inside the name stay as they are, a space goes before a capital or a number that follows a letter.
            int start = 0;
            if (name.StartsWith("m_", StringComparison.Ordinal)) start = 2;
            else if (name.Length > 1 && name[0] == 'k' && char.IsUpper(name[1])) start = 1;
            else if (name[0] == '_') start = 1;
            var sb = new System.Text.StringBuilder(name.Length + 8);
            for (int i = start; i < name.Length; i++)
            {
                char c = name[i];
                if (sb.Length > 0 && char.IsUpper(c))
                {
                    char before = name[i - 1];
                    bool nextLower = i + 1 < name.Length && char.IsLower(name[i + 1]);
                    if ((char.IsLower(before) || char.IsDigit(before) || (char.IsUpper(before) && nextLower)) && sb[sb.Length - 1] != ' ') sb.Append(' ');
                }
                else if (sb.Length > 0 && char.IsDigit(c) && char.IsLetter(name[i - 1]) && sb[sb.Length - 1] != ' ')
                {
                    sb.Append(' ');
                }
                sb.Append(sb.Length == 0 ? char.ToUpperInvariant(c) : c);
            }
            return sb.ToString().Trim();
        }

        /// <summary>The reference sheet's label font: the editor's own italic Inter, else its regular font.</summary>
        internal static Font LabelFont()
        {
#if UNITY_EDITOR
            if (Host == null)
            {
                var font = EditorGUIUtility.Load("Fonts/Inter/Inter-Italic.ttf") as Font;
                return font != null ? font : EditorStyles.standardFont;
            }
#endif
            return Host?.LabelFont();
        }
    }
}
