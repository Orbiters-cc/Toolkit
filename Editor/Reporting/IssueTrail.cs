using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace Orbiters.Toolkit.Editor
{
    /// <summary>
    /// What one tool logged and recorded lately, of every level (also below the level sent, and repeats the queue folds):
    /// the next report sent takes the latest entries from before it, so a report tells what led to it without every Info
    /// line being sent on its own. Bounded (<see cref="Capacity"/> entries, each kept to <see cref="TextKeep"/> characters
    /// until it is masked with its report); the same line again right after itself is counted on it ("(×3)") instead of
    /// taking another entry. Kept across script reloads with <see cref="Save"/>. Thread-safe.
    /// </summary>
    internal sealed class IssueTrail
    {
        internal const int Capacity = 64, SentLimit = 40, TextKeep = 600, TextLimit = 300;

        internal struct Entry
        {
            public long Sequence;
            public DateTime At;
            public string Level;
            public string Text;
            /// <summary>How many times it came in a row (1 once); <see cref="At"/> is the last time.</summary>
            public int Times;

            /// <summary>The text as sent: with the count when it came several times in a row.</summary>
            public string Shown => Times > 1 ? Text + " (×" + Times + ")" : Text;
        }

        private readonly Entry[] ring = new Entry[Capacity];
        private readonly object gate = new object();
        private int start, count;
        private long next = 1;

        internal int Count { get { lock (gate) return count; } }

        /// <summary>Adds an entry ("INFO", "WARN" or "ERROR") and returns its place, for <see cref="Before"/>.</summary>
        internal long Add(DateTime at, string level, string text)
        {
            string kept = OrbitersIssueReporter.Keep(text, TextKeep);
            lock (gate)
            {
                if (count > 0)
                {
                    int last = (start + count - 1) % Capacity;
                    if (ring[last].Level == level && ring[last].Text == kept)
                    {
                        ring[last].Times++;
                        ring[last].At = at;
                        ring[last].Sequence = next++;
                        return ring[last].Sequence;
                    }
                }

                var entry = new Entry { Sequence = next++, At = at, Level = level, Text = kept, Times = 1 };
                if (count < Capacity)
                {
                    ring[(start + count) % Capacity] = entry;
                    count++;
                }
                else
                {
                    ring[start] = entry;
                    start = (start + 1) % Capacity;
                }

                return entry.Sequence;
            }
        }

        /// <summary>The latest <paramref name="limit"/> entries added before <paramref name="sequence"/>, oldest first.</summary>
        internal List<Entry> Before(long sequence, int limit)
        {
            var found = new List<Entry>();
            lock (gate)
            {
                for (int i = count - 1; i >= 0 && found.Count < limit; i--)
                {
                    var entry = ring[(start + i) % Capacity];
                    if (entry.Sequence < sequence)
                    {
                        found.Add(entry);
                    }
                }
            }

            found.Reverse();
            return found;
        }

        internal void Clear()
        {
            lock (gate)
            {
                start = count = 0;
            }
        }

        [Serializable]
        private sealed class Saved
        {
            public long next;
            public long[] sequences = Array.Empty<long>();
            public long[] ticks = Array.Empty<long>();
            public string[] levels = Array.Empty<string>();
            public string[] texts = Array.Empty<string>();
            public int[] times = Array.Empty<int>();
        }

        /// <summary>The entries, for <see cref="Load"/> after a script reload (an install that compiles scripts would lose them).</summary>
        internal string Save()
        {
            lock (gate)
            {
                var saved = new Saved
                {
                    next = next, sequences = new long[count], ticks = new long[count], levels = new string[count], texts = new string[count],
                    times = new int[count]
                };
                for (int i = 0; i < count; i++)
                {
                    var entry = ring[(start + i) % Capacity];
                    saved.sequences[i] = entry.Sequence;
                    saved.ticks[i] = entry.At.Ticks;
                    saved.levels[i] = entry.Level;
                    saved.texts[i] = entry.Text;
                    saved.times[i] = entry.Times;
                }

                return JsonUtility.ToJson(saved);
            }
        }

        /// <summary>Takes back what <see cref="Save"/> gave; anything unreadable is left out.</summary>
        internal void Load(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return;
            }

            Saved saved;
            try
            {
                saved = JsonUtility.FromJson<Saved>(text);
            }
            catch (ArgumentException)
            {
                return;
            }

            if (saved?.sequences == null || saved.ticks == null || saved.levels == null || saved.texts == null)
            {
                return;
            }

            lock (gate)
            {
                start = count = 0;
                int length = Math.Min(Math.Min(saved.sequences.Length, saved.ticks.Length), Math.Min(saved.levels.Length, saved.texts.Length));
                for (int i = Math.Max(0, length - Capacity); i < length; i++)
                {
                    long ticks = saved.ticks[i];
                    if (ticks < DateTime.MinValue.Ticks || ticks > DateTime.MaxValue.Ticks || string.IsNullOrEmpty(saved.texts[i]))
                    {
                        continue;
                    }

                    ring[count++] = new Entry
                    {
                        Sequence = saved.sequences[i], At = new DateTime(ticks, DateTimeKind.Utc), Level = saved.levels[i], Text = saved.texts[i],
                        Times = saved.times != null && i < saved.times.Length ? Math.Max(1, saved.times[i]) : 1
                    };
                    next = Math.Max(next, saved.sequences[i] + 1);
                }

                next = Math.Max(next, saved.next);
            }
        }

        /// <summary>"2026-12-02T10:15:30.123Z".</summary>
        internal static string Time(DateTime at) =>
            DateTime.SpecifyKind(at, DateTimeKind.Utc).ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture);
    }
}
