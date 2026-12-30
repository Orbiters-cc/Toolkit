using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;

namespace Orbiters.Toolkit.Editor
{
    /// <summary>
    /// What every report says of the editor it comes from, beside the tool's version: one random id per editor run (the
    /// reports of one session, of every tool, group by it; script reloads keep it, a new Unity start makes another) and the
    /// versions of the packages a tool's problem may depend on (Orbiters', VRChat's SDK, VRCFury, shader packages and the
    /// avatar build tools), by their exact ids only (a member's own embedded package is never named), at most
    /// <see cref="PackageLimit"/>, each version reduced to what a version holds (<see cref="CleanVersion"/>). Main thread.
    /// </summary>
    internal static class IssueContext
    {
        internal const int PackageLimit = 40;
        private const string SessionKey = "Orbiters.IssueReports.Session";

        // The packages a report names, by their exact ids: Orbiters' own, VRChat's SDK, VRCFury (and its stub), the shader
        // packages members use, the avatar build tools that change what a tool built, and Burst, which compiles the tools' loops.
        internal static readonly HashSet<string> Known = new HashSet<string>(StringComparer.Ordinal)
        {
            "orbiters.toolkit", "orbiters.myavatar", "orbiters.refit", "orbiters.mcb", "orbiters.mixer", "orbiters.upm", "orbiters.touchworld",
            "orbiters.unitgit", "orbiters.myworld", "orbiters.logger",
            "com.vrchat.base", "com.vrchat.avatars", "com.vrchat.worlds", "com.vrchat.core.vpm-resolver",
            InstalledTools.VrcFuryId, InstalledTools.VrcFuryStubId,
            "com.poiyomi.toon", "com.poiyomi.pro", "jp.lilxyzw.liltoon",
            InstalledTools.ModularAvatarId, InstalledTools.NdmfId, InstalledTools.AaoId, InstalledTools.D4rkId, InstalledTools.TexTransToolId,
            "com.ramtype0.meshia.mesh-simplification", "com.unity.burst"
        };

        internal const int VersionLimit = 32;


        /// <summary>This editor run's id: random, the same for every tool and across script reloads, another after Unity restarts.</summary>
        internal static string Session
        {
            get
            {
                string id = SessionState.GetString(SessionKey, string.Empty);
                if (string.IsNullOrEmpty(id))
                {
                    id = Guid.NewGuid().ToString("N");
                    SessionState.SetString(SessionKey, id);
                }

                return id;
            }
        }

        /// <summary>The project's packages a report names, by id with their versions, at most <see cref="PackageLimit"/>.</summary>
        internal static Dictionary<string, string> Packages()
        {
            var found = new Dictionary<string, string>(StringComparer.Ordinal);
            try
            {
                foreach (var package in InstalledTools.All.Where(p => p != null && Named(p.Id)).OrderBy(p => p.Id, StringComparer.Ordinal))
                {
                    if (found.Count >= PackageLimit)
                    {
                        break;
                    }

                    string version = CleanVersion(package.Version);
                    if (version != null)
                    {
                        found[package.Id] = version;
                    }
                }
            }
            catch (Exception)
            {
                // The Package Manager could not answer: the report goes without them.
            }

            return found;
        }

        /// <summary>The installed version of package <paramref name="id"/>, or null.</summary>
        internal static string VersionOf(string id)
        {
            try
            {
                return CleanVersion(InstalledTools.Find(id)?.Version);
            }
            catch (Exception)
            {
                return null;
            }
        }

        internal static bool Named(string id) => !string.IsNullOrEmpty(id) && Known.Contains(id);

        /// <summary>
        /// A version as sent: only what semantic versions hold (digits, letters, '.', '-', '+'), at most
        /// <see cref="VersionLimit"/> characters; null when nothing is left.
        /// </summary>
        internal static string CleanVersion(string version)
        {
            if (string.IsNullOrEmpty(version))
            {
                return null;
            }

            var kept = new StringBuilder(Math.Min(version.Length, VersionLimit));
            foreach (char c in version)
            {
                if (kept.Length >= VersionLimit)
                {
                    break;
                }

                if (c < 128 && (char.IsLetterOrDigit(c) || c == '.' || c == '-' || c == '+'))
                {
                    kept.Append(c);
                }
            }

            return kept.Length > 0 ? kept.ToString() : null;
        }
    }
}
