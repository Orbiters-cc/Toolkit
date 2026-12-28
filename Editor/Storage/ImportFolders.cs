using System;
using System.IO;
using UnityEditor;

namespace Orbiters.Toolkit.Editor
{
    /// <summary>
    /// Unity's own working folders for imports, Library/TempArtifacts. It makes them when a project opens and expects them until it closes;
    /// a disk cleaner that removes empty folders takes them away while the project is open. Then the next import, even of a saved project
    /// setting, stops at "Opening file VirtualArtifacts/Primary/…: The system cannot find the path specified" (or crashes in batch mode).
    /// They are put back here, before a save, before a package is imported, and every few seconds.
    /// </summary>
    [InitializeOnLoad]
    internal static class ImportFolders
    {
        private const double EverySeconds = 5;
        private static double next;

        static ImportFolders()
        {
            if (AssetDatabase.IsAssetImportWorkerProcess()) return;
            // At once too: the VRChat SDK imports its audio plugins again in the first update after a reload or an opening.
            Ensure();
            EditorApplication.update += () =>
            {
                if (EditorApplication.timeSinceStartup < next) return;
                next = EditorApplication.timeSinceStartup + EverySeconds;
                Ensure();
            };
        }

        /// <summary>Puts back what is missing in the open project.</summary>
        internal static void Ensure() => Ensure("Library");

        /// <summary>The same in <paramref name="library"/>, which must exist; true when something was missing and is there again.</summary>
        internal static bool Ensure(string library)
        {
            bool made = false;
            try
            {
                if (!Directory.Exists(library)) return false;
                foreach (string name in new[] { "Primary", "Extra" })
                {
                    string folder = Path.Combine(library, "TempArtifacts", name);
                    if (Directory.Exists(folder)) continue;
                    Directory.CreateDirectory(folder);
                    made = true;
                }
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { return false; }
            return made;
        }

        private sealed class BeforeSaving : AssetModificationProcessor
        {
            private static string[] OnWillSaveAssets(string[] paths)
            {
                Ensure();
                return paths;
            }
        }
    }
}
