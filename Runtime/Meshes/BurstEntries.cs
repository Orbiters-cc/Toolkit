using System;

namespace Orbiters.Toolkit.Meshes
{
    /// <summary>
    /// What keeps a set of [BurstCompile] entries that managed code calls directly working where Burst cannot compile one of
    /// them (its compiler refuses or crashes on some computers): the call then throws before the entry ran, so the same code
    /// runs managed instead, for that call and for every later one of the set. Nothing is shown; <see cref="Unavailable"/>
    /// tells the tools' diagnostics once. One per set whose results must not mix the two ways. Any thread.
    /// <code>
    /// if (!Entries.Failed)
    ///     try { SolveCompiled(…); return; }
    ///     catch (TypeInitializationException e) when (Entries.Take(e)) { }
    /// Solve(…);
    /// </code>
    /// </summary>
    public sealed class BurstEntries
    {
        private readonly string name;
        private volatile bool failed;

        /// <param name="name">The set's name in a report, usually its class.</param>
        public BurstEntries(string name) => this.name = name;

        /// <summary>An entry of a set could not be compiled ("BvhKernels.Build"): once per set and script session, on the calling thread.</summary>
        public static event Action<string> Unavailable;

        /// <summary>An entry of this set could not be compiled: all of them run managed from now on.</summary>
        public bool Failed
        {
            get => failed;
            // Tests: runs the set as where Burst fails, then puts it back.
            internal set => failed = value;
        }

        /// <summary>Whether <paramref name="e"/> is Burst failing to compile an entry (not an error of the entry's own): the set runs managed then.</summary>
        public bool Take(TypeInitializationException e)
        {
            // The class Burst generates for each directly called entry compiles it when first used: "…Build_0000010E$BurstDirectCall".
            string type = e?.TypeName ?? string.Empty;
            int end = type.IndexOf("$BurstDirectCall", StringComparison.Ordinal);
            if (end < 0) return false;
            if (failed) return true;
            failed = true;
            string entry = type.Substring(0, end);
            entry = entry.Substring(entry.LastIndexOfAny(new[] { '.', '+', '/' }) + 1);
            int id = entry.LastIndexOf('_');
            if (id > 0) entry = entry.Substring(0, id);
            if (entry.EndsWith("Compiled", StringComparison.Ordinal)) entry = entry.Substring(0, entry.Length - "Compiled".Length);
            try { Unavailable?.Invoke(name + "." + entry); }
            catch (Exception) { /* Telling about it never stops the work. */ }
            return true;
        }

        /// <summary>Runs <paramref name="call"/>, which calls compiled entries over nothing so they compile on this thread; false when one could not be.</summary>
        public bool Ready(Action call)
        {
            if (failed) return false;
            try { call(); return !failed; }
            catch (TypeInitializationException e) when (Take(e)) { return false; }
        }
    }
}
