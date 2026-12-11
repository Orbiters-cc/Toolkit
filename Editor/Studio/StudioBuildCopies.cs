using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Orbiters.Toolkit.Editor.Studio
{
    /// <summary>
    /// Keeps a copy of each avatar build that succeeds in this project, for Orbiters - N4N0's studio, which renders an avatar's
    /// thumbnail from its built bundle without opening the project: <c>Library/Orbiters/Studio/&lt;avatar&gt;-&lt;platform&gt;.vrca</c>
    /// with a <c>.json</c> beside it saying what was built, when, by which Unity, and which files it was built from (their size
    /// and time), so N4N0 can tell the project changed since. The newest build of each avatar and platform is kept; the folder
    /// stays small (<see cref="MaxEntries"/>, <see cref="MaxBytes"/>). Nothing leaves this computer.
    /// </summary>
    public static class StudioBuildCopies
    {
        public const int Format = 1;
        public const int MaxEntries = 24;
        public const long MaxBytes = 3L << 30;
        internal const string FolderName = "Library/Orbiters/Studio";

        /// <summary>A file the build was made from, as it was then.</summary>
        [Serializable]
        public sealed class Source
        {
            /// <summary>The project's path ("Assets/…", "Packages/…"), or the full path of a package outside the project.</summary>
            public string path = "";
            public string full = "";
            public long bytes;
            /// <summary>Last written, Unix milliseconds (UTC).</summary>
            public long modified;
            /// <summary>
            /// Its SHA-256 (empty above <see cref="MaxHashedBytes"/>). Unity saves some assets again after a build with the same
            /// bytes (the N4N0 kit's meshes and pictures): only their time changes, and the content says they did not.
            /// </summary>
            public string sha256 = "";
        }

        /// <summary>Sources larger than this are compared by size and time only.</summary>
        public const long MaxHashedBytes = 64L << 20;

        /// <summary>What a kept build is: the <c>.json</c> beside its bundle.</summary>
        [Serializable]
        public sealed class Entry
        {
            public int format = Format;
            public string avatarName = "";
            public string blueprintId = "";
            /// <summary>Unity's id of the avatar (its My Avatar component when it has one) in its scene, as the photoshoot names it.</summary>
            public string objectId = "";
            public string scene = "";
            public string path = "";
            /// <summary>"pc", "android" or "ios".</summary>
            public string platform = "";
            public string unityVersion = "";
            /// <summary>When the build succeeded, ISO 8601 UTC.</summary>
            public string built = "";
            /// <summary>The bundle's file name beside this one, its size and SHA-256.</summary>
            public string bundle = "";
            public long bundleBytes;
            public string bundleSha256 = "";
            public List<Source> sources = new List<Source>();
        }

        /// <summary>One build to keep.</summary>
        public sealed class Build
        {
            public string BundlePath;
            public string AvatarName, BlueprintId, ObjectId, Scene, HierarchyPath, Platform, UnityVersion;
            public DateTime When;
            public List<Source> Sources = new List<Source>();
        }

        internal static string Folder(string projectRoot) => Path.Combine(projectRoot, "Library", "Orbiters", "Studio");

        /// <summary>The name a kept build goes by: its avatar's blueprint ID, else a short hash of its object id, then the platform.</summary>
        public static string Key(string blueprintId, string objectId, string platform)
        {
            string avatar = !string.IsNullOrEmpty(blueprintId) && blueprintId.All(c => char.IsLetterOrDigit(c) || c == '_' || c == '-')
                ? blueprintId
                : "obj-" + Hex(SHA256.Create().ComputeHash(System.Text.Encoding.UTF8.GetBytes(objectId ?? ""))).Substring(0, 16);
            string plat = string.IsNullOrEmpty(platform) ? "pc" : new string(platform.Where(char.IsLetterOrDigit).ToArray()).ToLowerInvariant();
            return avatar + "-" + plat;
        }

        /// <summary>
        /// Copies <paramref name="build"/>'s bundle into <paramref name="projectRoot"/>'s studio folder (in the background when
        /// <paramref name="background"/>), then writes its <c>.json</c> and prunes the folder. The returned task ends when it is all done.
        /// </summary>
        public static Task Keep(string projectRoot, Build build, bool background = true)
        {
            if (build == null || string.IsNullOrEmpty(build.BundlePath) || !File.Exists(build.BundlePath)) return Task.CompletedTask;
            string folder = Folder(projectRoot);
            string key = Key(build.BlueprintId, build.ObjectId, build.Platform);
            var entry = new Entry
            {
                avatarName = build.AvatarName ?? "", blueprintId = build.BlueprintId ?? "", objectId = build.ObjectId ?? "",
                scene = build.Scene ?? "", path = build.HierarchyPath ?? "", platform = build.Platform ?? "pc",
                unityVersion = build.UnityVersion ?? Application.unityVersion,
                built = build.When.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ss.fffZ"),
                bundle = key + ".vrca", sources = build.Sources ?? new List<Source>(),
            };
            string source = build.BundlePath;
            void Work()
            {
                foreach (var file in entry.sources) file.sha256 = HashOf(file);
                Directory.CreateDirectory(folder);
                string bundle = Path.Combine(folder, entry.bundle);
                string json = Path.Combine(folder, key + ".json");
                string temp = bundle + "." + Guid.NewGuid().ToString("N").Substring(0, 8) + ".tmp";
                try
                {
                    using (var input = new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                    using (var output = new FileStream(temp, FileMode.CreateNew, FileAccess.Write))
                    using (var sha = SHA256.Create())
                    {
                        var buffer = new byte[1 << 20];
                        int n;
                        while ((n = input.Read(buffer, 0, buffer.Length)) > 0)
                        {
                            sha.TransformBlock(buffer, 0, n, null, 0);
                            output.Write(buffer, 0, n);
                        }
                        sha.TransformFinalBlock(Array.Empty<byte>(), 0, 0);
                        entry.bundleSha256 = Hex(sha.Hash);
                        entry.bundleBytes = output.Length;
                    }
                    // The old .json goes first, then the bundle takes its name, then its .json: never a .json beside another bundle.
                    if (File.Exists(json)) File.Delete(json);
                    if (File.Exists(bundle)) File.Delete(bundle);
                    File.Move(temp, bundle);
                    File.WriteAllText(json + ".tmp", JsonUtility.ToJson(entry, true));
                    File.Move(json + ".tmp", json);
                }
                finally
                {
                    if (File.Exists(temp)) File.Delete(temp);
                }
                Prune(folder);
            }
            if (!background)
            {
                Work();
                return Task.CompletedTask;
            }
            return Task.Run(() =>
            {
                try { Work(); }
                catch (Exception ex) { Debug.LogWarning("[Orbiters] The studio's copy of this build was not kept: " + ex.Message); }
            });
        }

        /// <summary>Every kept build, newest first; an entry whose bundle is missing is not one.</summary>
        public static List<(Entry entry, string json)> Read(string folder)
        {
            var output = new List<(Entry, string)>();
            if (!Directory.Exists(folder)) return output;
            foreach (string json in Directory.GetFiles(folder, "*.json"))
            {
                Entry entry = null;
                try { entry = JsonUtility.FromJson<Entry>(File.ReadAllText(json)); }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException) { }
                if (entry == null || string.IsNullOrEmpty(entry.bundle) || !File.Exists(Path.Combine(folder, entry.bundle))) continue;
                output.Add((entry, json));
            }
            return output.OrderByDescending(e => e.Item1.built, StringComparer.Ordinal).ToList();
        }

        /// <summary>
        /// Keeps the folder small: the newest <see cref="MaxEntries"/> builds within <see cref="MaxBytes"/>; bundles without their
        /// <c>.json</c>, and leftovers of a copy cut short (over an hour old), go.
        /// </summary>
        internal static void Prune(string folder)
        {
            if (!Directory.Exists(folder)) return;
            var kept = Read(folder);
            long total = 0;
            var named = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < kept.Count; i++)
            {
                var (entry, json) = kept[i];
                total += entry.bundleBytes;
                if (i >= MaxEntries || (i > 0 && total > MaxBytes))
                {
                    TryDelete(json);
                    TryDelete(Path.Combine(folder, entry.bundle));
                    continue;
                }
                named.Add(Path.GetFileName(json));
                named.Add(entry.bundle);
            }
            foreach (string file in Directory.GetFiles(folder))
            {
                string name = Path.GetFileName(file);
                if (named.Contains(name)) continue;
                bool leftover = name.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase);
                if (leftover && (DateTime.UtcNow - File.GetLastWriteTimeUtc(file)).TotalHours < 1) continue;
                if (leftover || name.EndsWith(".vrca", StringComparison.OrdinalIgnoreCase) || name.EndsWith(".json", StringComparison.OrdinalIgnoreCase)) TryDelete(file);
            }
        }

        /// <summary>
        /// The files <paramref name="avatar"/> is built from as they are now: its scene, and every asset it refers to (meshes,
        /// materials, textures, shaders, controllers…), each with its <c>.meta</c> (import settings).
        /// </summary>
        public static List<Source> SourcesOf(GameObject avatar)
        {
            var paths = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
            if (avatar == null) return new List<Source>();
            if (!string.IsNullOrEmpty(avatar.scene.path)) paths.Add(avatar.scene.path);
            foreach (var dependency in EditorUtility.CollectDependencies(new Object[] { avatar }))
            {
                if (dependency == null) continue;
                string path = AssetDatabase.GetAssetPath(dependency);
                if (string.IsNullOrEmpty(path) || path.StartsWith("Library/", StringComparison.Ordinal) || path.StartsWith("Resources/unity_builtin", StringComparison.Ordinal)) continue;
                paths.Add(path);
            }
            var output = new List<Source>();
            foreach (string path in paths)
            {
                string full = FullPath(path);
                if (full == null) continue;
                Add(output, path, full);
                Add(output, path + ".meta", full + ".meta");
            }
            return output;
        }

        private static void Add(List<Source> output, string path, string full)
        {
            try
            {
                var info = new FileInfo(full);
                if (!info.Exists) return;
                output.Add(new Source
                {
                    path = path.Replace('\\', '/'), full = info.FullName.Replace('\\', '/'), bytes = info.Length,
                    modified = new DateTimeOffset(info.LastWriteTimeUtc).ToUnixTimeMilliseconds(),
                });
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException || ex is NotSupportedException) { }
        }

        /// <summary>The SHA-256 of a source still of the size it was recorded with (empty when too large, changed or unreadable).</summary>
        internal static string HashOf(Source file)
        {
            if (file == null || file.bytes > MaxHashedBytes || string.IsNullOrEmpty(file.full)) return "";
            try
            {
                using (var input = new FileStream(file.full, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                using (var sha = SHA256.Create())
                {
                    if (input.Length != file.bytes) return "";
                    return Hex(sha.ComputeHash(input));
                }
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException || ex is NotSupportedException)
            {
                return "";
            }
        }

        private static string FullPath(string assetPath)
        {
            if (assetPath.StartsWith("Assets/", StringComparison.Ordinal) || assetPath == "Assets") return Path.GetFullPath(assetPath);
            if (assetPath.StartsWith("Packages/", StringComparison.Ordinal))
            {
                var package = UnityEditor.PackageManager.PackageInfo.FindForAssetPath(assetPath);
                if (package == null || string.IsNullOrEmpty(package.resolvedPath)) return Path.GetFullPath(assetPath);
                return Path.Combine(package.resolvedPath, assetPath.Substring(package.assetPath.Length).TrimStart('/'));
            }
            return null;
        }

        /// <summary>The object id the photoshoot keeps an avatar's setup under: its My Avatar component's, else its root's.</summary>
        public static string ObjectId(GameObject avatar)
        {
            if (avatar == null) return "";
            Object target = avatar;
            foreach (var c in avatar.GetComponents<Component>())
            {
                if (c != null && string.Equals(c.GetType().FullName, "Orbiters.MyAvatar.MyAvatar", StringComparison.Ordinal)) { target = c; break; }
            }
            var id = GlobalObjectId.GetGlobalObjectIdSlow(target);
            return id.identifierType == 0 || id.assetGUID.Empty() || id.targetObjectId == 0 ? "" : id.ToString();
        }

        public static string HierarchyPath(Transform t)
        {
            var parts = new List<string>();
            for (var cur = t; cur != null; cur = cur.parent) parts.Add(cur.name);
            parts.Reverse();
            return string.Join("/", parts);
        }

        private static void TryDelete(string path)
        {
            try { if (File.Exists(path)) File.Delete(path); }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { }
        }

        private static string Hex(byte[] bytes) => BitConverter.ToString(bytes).Replace("-", "").ToLowerInvariant();
    }
}
