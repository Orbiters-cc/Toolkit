using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Orbiters.Toolkit.Editor.Photoshoot
{
    /// <summary>
    /// A pose read straight from an .anim file (Unity's text format), for N4N0's studio player, which has no importer: every
    /// float curve's value at the clip's start, as the editor samples it. A humanoid animation keeps its muscles as
    /// curves on the Animator (class 95); blendshape curves are kept too.
    /// </summary>
    internal static class PhotoshootAnimFile
    {
        private static readonly Dictionary<int, Type> Classes = new Dictionary<int, Type>
        {
            { 95, typeof(Animator) },
            { 137, typeof(SkinnedMeshRenderer) },
            { 1, typeof(GameObject) },
        };

        internal sealed class Pose
        {
            public string Name;
            public bool Humanoid;
            public List<PhotoshootCurveValue> Values = new List<PhotoshootCurveValue>();
        }

        /// <summary>The pose in <paramref name="file"/>; throws <see cref="InvalidOperationException"/> with words for the user.</summary>
        internal static Pose Read(string file)
        {
            string[] lines;
            try { lines = File.ReadAllLines(file); }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { throw new InvalidOperationException(Path.GetFileName(file) + " could not be read: " + ex.Message); }
            if (lines.Length == 0 || !lines[0].StartsWith("%YAML", StringComparison.Ordinal))
                throw new InvalidOperationException(Path.GetFileName(file) + " is saved in binary: set the project's Asset Serialization to Force Text, or add it with Unity open.");
            return Parse(lines, Path.GetFileNameWithoutExtension(file));
        }

        internal static Pose Parse(IList<string> lines, string fallbackName)
        {
            var pose = new Pose { Name = fallbackName };
            int i = 0;
            for (; i < lines.Count; i++)
            {
                string t = lines[i].Trim();
                if (t.StartsWith("m_Name:", StringComparison.Ordinal) && pose.Name == fallbackName)
                {
                    string name = t.Substring("m_Name:".Length).Trim();
                    if (name.Length > 0) pose.Name = name;
                }
                if (t == "m_FloatCurves:") { i++; break; }
            }
            // Each curve: "- curve:" … "m_Curve:" then keys "- serializedVersion: 3", "time: t", "value: v", … then "attribute:", "path:", "classID:".
            var keys = new List<(float time, float value)>();
            string attribute = null, path = null;
            int classId = -1;
            bool inCurve = false;
            int curveIndent = -1;
            int listIndent = i > 0 ? lines[i - 1].Length - lines[i - 1].TrimStart().Length : 0;
            for (; i < lines.Count; i++)
            {
                string raw = lines[i];
                string t = raw.Trim();
                int indent = raw.Length - raw.TrimStart().Length;
                if (t.Length == 0) continue;
                // The list ends at the next field at the list's own level or above.
                if (!t.StartsWith("-", StringComparison.Ordinal) && indent <= Math.Max(curveIndent, listIndent)) break;
                if (t.StartsWith("- curve:", StringComparison.Ordinal))
                {
                    Finish();
                    inCurve = true;
                    curveIndent = indent;
                    continue;
                }
                if (!inCurve) continue;
                if (t.StartsWith("time:", StringComparison.Ordinal)) keys.Add((Number(t, "time:"), 0f));
                else if (t.StartsWith("value:", StringComparison.Ordinal) && keys.Count > 0) keys[keys.Count - 1] = (keys[keys.Count - 1].time, Number(t, "value:"));
                else if (t.StartsWith("attribute:", StringComparison.Ordinal)) attribute = t.Substring("attribute:".Length).Trim();
                else if (t.StartsWith("path:", StringComparison.Ordinal)) path = Unquote(t.Substring("path:".Length).Trim());
                else if (t.StartsWith("classID:", StringComparison.Ordinal)) classId = (int)Number(t, "classID:");
            }
            Finish();
            pose.Humanoid = pose.Values.Any(v => v.Type == typeof(Animator) && string.IsNullOrEmpty(v.Path));
            return pose;

            void Finish()
            {
                if (inCurve && attribute != null && keys.Count > 0 && Classes.TryGetValue(classId, out var type))
                    pose.Values.Add(new PhotoshootCurveValue(path ?? "", type, attribute, AtStart(keys)));
                keys.Clear();
                attribute = path = null;
                classId = -1;
                inCurve = false;
            }
        }

        // The curve's value at time 0: the first key before it, interpolated linearly when keys straddle it.
        private static float AtStart(List<(float time, float value)> keys)
        {
            var sorted = keys.OrderBy(k => k.time).ToList();
            if (sorted[0].time >= 0f) return sorted[0].value;
            for (int k = 1; k < sorted.Count; k++)
            {
                if (sorted[k].time < 0f) continue;
                var a = sorted[k - 1];
                var b = sorted[k];
                return Mathf.Lerp(a.value, b.value, Mathf.InverseLerp(a.time, b.time, 0f));
            }
            return sorted[sorted.Count - 1].value;
        }

        private static float Number(string line, string field)
        {
            string text = line.Substring(field.Length).Trim();
            return float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out float v) ? v : 0f;
        }

        private static string Unquote(string s) => s.Length >= 2 && (s[0] == '"' || s[0] == '\'') && s[s.Length - 1] == s[0] ? s.Substring(1, s.Length - 2) : s;
    }
}
