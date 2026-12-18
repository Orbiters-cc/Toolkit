using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Orbiters.Toolkit.Editor.VRChat.BlendShapes
{
    /// <summary>
    /// A face's shapes for VRChat's visemes, found by name. A viseme name is a word "v" or "viseme" (after any prefix: "vrc.",
    /// "AA_" that Rexouium sorts them first with, a mesh's name) and then exactly one of the viseme's spellings, nothing else:
    /// "vrc.v_aa", "v_aa", "Viseme_AA", "AA_V_AA". Common spellings count: the E viseme as "E", "EE", "Eh" or "E_Eh", ih as
    /// "IH", "I" or "IH_EE". Anything after the spelling makes it another shape: "Viseme_AA_R" (a side), "Viseme_LT_AA" (a lip
    /// tracking variant), "Tail_V_U_P".
    /// </summary>
    public static class VisemeShapes
    {
        /// <summary>VRChat's visemes in the descriptor's order.</summary>
        public static readonly string[] Visemes = { "sil", "PP", "FF", "TH", "DD", "kk", "CH", "SS", "nn", "RR", "aa", "E", "ih", "oh", "ou" };

        // Each viseme's spellings (words in a row), the usual one first.
        private static readonly string[][] Spellings =
        {
            new[] { "sil", "silence" }, new[] { "pp", "p" }, new[] { "ff", "f" }, new[] { "th" }, new[] { "dd", "d" },
            new[] { "kk", "k" }, new[] { "ch" }, new[] { "ss", "s" }, new[] { "nn", "n" }, new[] { "rr", "r" },
            new[] { "aa", "a" }, new[] { "e", "ee", "eh", "e eh" }, new[] { "ih", "i", "ih ee" }, new[] { "oh", "o" }, new[] { "ou", "u", "uu" },
        };

        private static readonly Regex Words = new Regex(@"[^A-Za-z0-9]+", RegexOptions.CultureInvariant);

        /// <summary>
        /// The face's shape named as VRChat's viseme <paramref name="viseme"/> (the descriptor's order), or null. With several,
        /// the most explicit name wins: VRChat's own "vrc.v_" first, then a name that starts with its viseme word, then one
        /// with a prefix ("AA_V_AA", "Body_v_e"); "viseme" over "v", the usual spelling over another; then the name's order, so
        /// the same shapes always give the same answer.
        /// </summary>
        public static string Find(IEnumerable<string> names, int viseme)
        {
            if (viseme < 0 || viseme >= Visemes.Length) return null;
            string best = null;
            (int, int, int) bestRank = default;
            foreach (string name in names ?? Array.Empty<string>())
            {
                var rank = Rank(name, viseme);
                if (rank == null) continue;
                if (best == null || Better(rank.Value, name, bestRank, best)) { best = name; bestRank = rank.Value; }
            }
            return best;
        }

        private static bool Better((int, int, int) rank, string name, (int, int, int) other, string otherName)
        {
            int compared = rank.CompareTo(other);
            return compared != 0 ? compared < 0 : string.CompareOrdinal(name, otherName) < 0;
        }

        // How explicitly <paramref name="name"/> names the viseme (lower is better), or null when it doesn't.
        private static (int prefix, int word, int spelling)? Rank(string name, int viseme)
        {
            if (string.IsNullOrEmpty(name)) return null;
            var words = Words.Split(name).Where(w => w.Length > 0).Select(w => w.ToLowerInvariant()).ToList();
            for (int at = 0; at < words.Count; at++)
            {
                // The viseme word, or one glued to the usual spelling ("VisemeAA", never "Visemes" for SS).
                string word = words[at], rest = string.Join(" ", words.Skip(at + 1));
                int marker;
                if (word == "viseme") marker = 0;
                else if (word == "v") marker = 1;
                else if (word.StartsWith("viseme", StringComparison.Ordinal) && rest.Length == 0)
                {
                    if (word.Substring(6) != Spellings[viseme][0]) continue;
                    marker = 0;
                    rest = Spellings[viseme][0];
                }
                else continue;
                // The rest of the name is the spelling, whole.
                int spelling = Array.IndexOf(Spellings[viseme], rest);
                if (spelling < 0) continue;
                return (at == 0 ? 1 : at == 1 && words[0] == "vrc" ? 0 : 2, marker, spelling);
            }
            return null;
        }
    }
}
