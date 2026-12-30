using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace Orbiters.Toolkit.Editor.Meshes
{
    /// <summary>
    /// Whether Git would rewrite line endings in a file without looking at what it holds. A widespread Unity
    /// .gitattributes says <c>*.asset merge=unityyamlmerge eol=lf</c>: every asset is text to Git then, and a commit
    /// silently drops the 0D of each 0D 0A in a binary one, which no checkout brings back.
    /// </summary>
    internal static class GitLineEndings
    {
        /// <summary>
        /// Errs towards true: a rule counts whatever folder it names and even when a later one takes it back, and rules
        /// that cannot be read count too.
        /// </summary>
        public static bool MayRewrite(string path)
        {
            try
            {
                string full = Path.GetFullPath(path), name = Path.GetFileName(full);
                for (string folder = Path.GetDirectoryName(full); !string.IsNullOrEmpty(folder); folder = Path.GetDirectoryName(folder))
                {
                    if (Rewrites(Path.Combine(folder, ".gitattributes"), name)) return true;
                    string git = Path.Combine(folder, ".git");
                    if (Directory.Exists(git)) return Rewrites(Path.Combine(git, "info", "attributes"), name);
                    if (File.Exists(git)) return false;
                }
                return false;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { return true; }
        }

        private static bool Rewrites(string attributes, string name)
        {
            if (!File.Exists(attributes)) return false;
            var macros = new HashSet<string>(StringComparer.Ordinal);
            foreach (string line in File.ReadAllLines(attributes))
            {
                var parts = Regex.Match(line, "^\\s*(\"(?:[^\"\\\\]|\\\\.)*\"|\\S+)\\s+(.*)$");
                if (!parts.Success || parts.Groups[1].Value[0] == '#') continue;
                string pattern = parts.Groups[1].Value.Trim('"');
                var rules = parts.Groups[2].Value.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                // Told not to, or to look at the content first (a zero byte makes it binary).
                if (rules.Any(r => r == "-text" || r == "binary" || r == "text=auto" || r == "-crlf")) continue;
                if (!rules.Any(r => r == "text" || r == "crlf" || r == "crlf=input" || r.StartsWith("eol=", StringComparison.Ordinal) || macros.Contains(r))) continue;
                if (pattern.StartsWith("[attr]", StringComparison.Ordinal)) macros.Add(pattern.Substring(6));
                else if (Matches(pattern.Substring(pattern.LastIndexOf('/') + 1), name)) return true;
            }
            return false;
        }

        private static bool Matches(string glob, string name)
        {
            string regex = Regex.Replace(glob, @"\[[^\]]*\]|\*+|\?|[^\[*?]+|\[", part =>
                part.Value[0] == '*' ? ".*" : part.Value == "?" || part.Length > 1 && part.Value[0] == '[' ? "." : Regex.Escape(part.Value));
            return Regex.IsMatch(name, "^" + regex + "$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        }
    }
}
