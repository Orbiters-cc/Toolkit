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
    /// One N4N0 prefab per text sync count and thumbnail size for the whole test run, for tests that only read it. Making one
    /// costs a minute (its shaders are copies with GUIDs of their own, and Unity imports them again every time), and most
    /// tests made the very same prefab. Sharing is checked: <see cref="CheckUnchanged"/> saves the assets and compares the
    /// shared folder's files with what they were when made; a test that changed them fails, and the next one makes them anew.
    /// </summary>
    internal static class SharedN4N0
    {
        private const string Prefix = "Assets/__OrbitersN4N0Shared-";
        private static readonly Dictionary<(int sync, int bytes), (string path, string hash)> Made = new Dictionary<(int, int), (string, string)>();
        private static bool swept;

        /// <summary>The shared prefab's path (made on first use); its folder is that of every file it was made with.</summary>
        public static string Prefab(int textSync = N4N0Installer.DefaultTextSync, int thumbnailBytes = N4N0Installer.DefaultThumbnailBytes)
        {
            if (!swept)
            {
                // What a run that crashed left behind.
                foreach (var stale in AssetDatabase.GetSubFolders("Assets").Where(f => f.StartsWith(Prefix, StringComparison.Ordinal)))
                    AssetDatabase.DeleteAsset(stale);
                swept = true;
            }
            var key = (textSync, thumbnailBytes);
            if (Made.TryGetValue(key, out var made) && File.Exists(made.path)) return made.path;
            string folder = Prefix + textSync + "-" + thumbnailBytes + "-" + Guid.NewGuid().ToString("N").Substring(0, 8);
            string path = N4N0Installer.CreatePrefab(folder, textSync, thumbnailBytes);
            Made[key] = (path, Hash(FolderOf(path)));
            return path;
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
                if (File.Exists(entry.Value.path) && Hash(folder) == entry.Value.hash) continue;
                changed.Add(folder);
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

        private static string Hash(string folder)
        {
            using (var sha = SHA256.Create())
            {
                foreach (var file in Directory.GetFiles(folder, "*", SearchOption.AllDirectories).OrderBy(f => f, StringComparer.Ordinal))
                {
                    var name = System.Text.Encoding.UTF8.GetBytes(file.Replace('\\', '/'));
                    sha.TransformBlock(name, 0, name.Length, null, 0);
                    var bytes = File.ReadAllBytes(file);
                    sha.TransformBlock(bytes, 0, bytes.Length, null, 0);
                }
                sha.TransformFinalBlock(Array.Empty<byte>(), 0, 0);
                return Convert.ToBase64String(sha.Hash);
            }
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
