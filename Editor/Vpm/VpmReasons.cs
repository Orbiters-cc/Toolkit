using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace Orbiters.Toolkit.Editor.Vpm
{
    /// <summary>
    /// Why a step of VRChat's package manager failed. Its library answers only false and writes the reason to the Console
    /// (a file another program holds, no space, a download that ended early): it is read from there while the step runs.
    /// </summary>
    internal static class VpmReasons
    {
        // VPM may say the same failure at several levels, the closest to its cause first.
        private const int Shown = 2, Longest = 300;
        // What the steps running now have heard.
        private static readonly List<List<string>> Listening = new List<List<string>>();

        // Once, here: Unity lets only its main thread start or stop listening, and a plan's steps run on workers.
        [InitializeOnLoadMethod] private static void Listen() => Application.logMessageReceivedThreaded += Hear;

        private static void Hear(string message, string stack, LogType type)
        {
            if (type != LogType.Error) return;
            lock (Listening)
                if (Listening.Count > 0 && IsVpm(stack))
                    foreach (var said in Listening) said.Add(message);
        }

        /// <summary>
        /// Runs <paramref name="step"/>; when it answers false, <paramref name="reason"/> ends the sentence that says so:
        /// ": Failed to add package …: Access is denied." or "." when VPM gave none. Any thread.
        /// </summary>
        public static bool Try(Func<bool> step, out string reason)
        {
            var said = new List<string>();
            lock (Listening) Listening.Add(said);
            bool done;
            try { done = step(); }
            finally { lock (Listening) Listening.Remove(said); }
            reason = done ? "." : Sentence(said);
            return done;
        }

        /// <summary>Whether the Console entry with this stack trace is VPM's; an entry without one (traces switched off) may be.</summary>
        internal static bool IsVpm(string stack) => string.IsNullOrEmpty(stack) || stack.Contains("VRC.PackageManagement") || stack.Contains("Serilog");

        internal static string Sentence(IEnumerable<string> said)
        {
            var reasons = said.Select(Clean).Where(s => s.Length > 0).Distinct().Take(Shown).ToList();
            if (reasons.Count == 0) return ".";
            string text = string.Join("; ", reasons);
            if (text.Length > Longest) text = text.Substring(0, Longest).TrimEnd() + "…";
            return ": " + (text.EndsWith("…", StringComparison.Ordinal) || text.EndsWith(".", StringComparison.Ordinal) ? text : text + ".");
        }

        // "[ERR] Failed to add package …": without its level and on one line.
        private static string Clean(string message) =>
            Regex.Replace(Regex.Replace(message ?? string.Empty, @"^\s*\[[A-Z]{3}\]\s*", string.Empty), @"\s+", " ").Trim().TrimEnd('.');
    }
}
