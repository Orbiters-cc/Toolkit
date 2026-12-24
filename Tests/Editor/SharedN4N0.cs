using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using NUnit.Framework;
using Orbiters.Toolkit.Editor.VRChat;
using UnityEditor;

namespace Orbiters.Toolkit.Editor.Tests
{
    /// <summary>
    /// One N4N0 prefab per text sync count and thumbnail size, with or without the drone (with it unless said), for the whole test run, for tests that only read it. Making one
    /// costs a minute (its shaders are copies with GUIDs of their own, and Unity imports them again every time), and most
    /// tests made the very same prefab. Sharing is checked: <see cref="CheckUnchanged"/> saves the assets and compares the
    /// shared folder's files with what they were when made (and saved); a test that changed them fails, and the next one makes them anew.
    /// </summary>
    internal static class SharedN4N0
    {
        private const string Prefix = "Assets/__OrbitersN4N0Shared-";
        private static readonly Dictionary<(int sync, int bytes, bool drone), (string path, Dictionary<string, string> files)> Made =
            new Dictionary<(int, int, bool), (string, Dictionary<string, string>)>();
        private static bool swept;

        /// <summary>The shared prefab's path (made on first use); its folder is that of every file it was made with.</summary>
        public static string Prefab(int textSync = N4N0Installer.DefaultTextSync, int thumbnailBytes = N4N0Installer.DefaultThumbnailBytes, bool drone = true)
        {
            if (!swept)
            {
                // What a run that crashed left behind.
                foreach (var stale in AssetDatabase.GetSubFolders("Assets").Where(f => f.StartsWith(Prefix, StringComparison.Ordinal)))
                    AssetDatabase.DeleteAsset(stale);
                swept = true;
            }
            var key = (textSync, thumbnailBytes, drone);
            if (Made.TryGetValue(key, out var made) && File.Exists(made.path)) return made.path;
            string folder = Prefix + textSync + "-" + thumbnailBytes + "-" + Guid.NewGuid().ToString("N").Substring(0, 8);
            string path = N4N0Installer.CreatePrefab(folder, textSync, thumbnailBytes, drone);
            // What making it left unsaved is part of it: saved now, so a test's teardown save only shows the test's changes.
            AssetDatabase.SaveAssets();
            Made[key] = (path, Hashes(FolderOf(path)));
            Keep(FolderOf(path), "made", null);
            return path;
        }

        /// <summary>
        /// Makes these before a fixture's tests ([OneTimeSetUp]), outside every test's <see cref="TestUndoSandbox"/>: making
        /// N4N0 records Undo steps (the controllers' blend tree children among them), and a test's sandbox reverts every step
        /// taken during the test, which would leave the shared controllers empty. One made during a test fails that test.
        /// </summary>
        public static void MakeBeforeTests(params (int textSync, int thumbnailBytes)[] settings)
        {
            foreach (var (textSync, thumbnailBytes) in settings) Prefab(textSync, thumbnailBytes);
        }

        public static string FolderOf(string path) => path.Substring(0, path.LastIndexOf('/'));

        /// <summary>
        /// Fails the test if it changed a shared prefab's files (saved or only in memory: the assets are saved first), and
        /// forgets those files so the next test makes them anew.
        /// </summary>
        public static void CheckUnchanged()
        {
            if (Made.Count == 0) return;
            AssetDatabase.SaveAssets();
            var changed = new List<string>();
            foreach (var entry in Made.ToList())
            {
                string folder = FolderOf(entry.Value.path);
                var now = Hashes(folder);
                var files = now.Keys.Union(entry.Value.files.Keys)
                    .Where(f => !now.TryGetValue(f, out var a) || !entry.Value.files.TryGetValue(f, out var b) || a != b).ToList();
                if (files.Count == 0) continue;
                Keep(folder, "changed", files);
                changed.Add(folder + ": " + string.Join(", ", files.Take(6).Select(f => f.Substring(folder.Length + 1))) + (files.Count > 6 ? ", ..." : ""));
                Made.Remove(entry.Key);
                AssetDatabase.DeleteAsset(folder);
            }
            if (changed.Count > 0)
                Assert.Fail("This test changed the shared N4N0 (" + string.Join(", ", changed) + "): make a private one with N4N0Installer.CreatePrefab.");
        }

        public static void DeleteAll()
        {
            foreach (var entry in Made.Values) AssetDatabase.DeleteAsset(FolderOf(entry.path));
            Made.Clear();
        }

        // With ORBITERS_SHARED_N4N0_KEEP set to a folder, copies of the shared files as made and as a test left them, to
        // see what changed.
        private static void Keep(string folder, string when, List<string> files)
        {
            string keep = Environment.GetEnvironmentVariable("ORBITERS_SHARED_N4N0_KEEP");
            if (string.IsNullOrEmpty(keep)) return;
            string to = Path.Combine(keep, folder.Substring(folder.LastIndexOf('/') + 1), when);
            Directory.CreateDirectory(to);
            foreach (var file in files ?? Directory.GetFiles(folder, "*.controller").Select(f => f.Replace('\\', '/')).ToList())
                if (File.Exists(file)) File.Copy(file, Path.Combine(to, Path.GetFileName(file)), true);
        }

        // Each file of the folder (its .meta files too) by its path, with the hash of its bytes; none when the folder is gone.
        private static Dictionary<string, string> Hashes(string folder)
        {
            var hashes = new Dictionary<string, string>(StringComparer.Ordinal);
            if (!Directory.Exists(folder)) return hashes;
            using (var sha = SHA256.Create())
                foreach (var file in Directory.GetFiles(folder, "*", SearchOption.AllDirectories))
                    hashes[file.Replace('\\', '/')] = Convert.ToBase64String(sha.ComputeHash(File.ReadAllBytes(file)));
            return hashes;
        }
    }
}

/// <summary>The shared N4N0 prefabs go when the run ends (a set-up fixture outside every namespace covers the whole assembly).</summary>
[SetUpFixture]
public class SharedN4N0Cleanup
{
    [OneTimeTearDown]
    public void End() => Orbiters.Toolkit.Editor.Tests.SharedN4N0.DeleteAll();
}
