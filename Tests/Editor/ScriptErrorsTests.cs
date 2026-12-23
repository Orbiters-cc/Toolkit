using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Orbiters.Toolkit.Editor.VRChat;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Orbiters.Toolkit.Editor.Tests
{
    // A project whose scripts do not compile: Unity gives no behaviour to an animator state then, and N4N0's options failed
    // with a NullReferenceException after their files were deleted (production reports, 2026-12). They stop first, say what
    // to do, and leave everything as it was.
    public sealed class ScriptErrorsTests
    {
        private Func<bool> present;
        private string folder;
        private Scene scene;
        private bool broken;

        [OneTimeSetUp] public void MakeShared() => SharedN4N0.MakeBeforeTests((8, 72));

        [SetUp] public void SetUp()
        {
            present = ScriptErrors.Present;
            ScriptErrors.Present = () => broken;
            broken = false;
            folder = "Assets/__OrbitersScriptErrors-" + Guid.NewGuid().ToString("N");
            scene = EditorSceneManager.NewPreviewScene();
        }

        [TearDown] public void TearDown()
        {
            ScriptErrors.Present = present;
            EditorSceneManager.ClosePreviewScene(scene);
            if (AssetDatabase.IsValidFolder(folder)) AssetDatabase.DeleteAsset(folder);
        }

        private static List<string> Files(string below) => Directory.Exists(below)
            ? Directory.GetFiles(below, "*", SearchOption.AllDirectories).Select(f => f.Replace('\\', '/') + " " + new FileInfo(f).Length).OrderBy(f => f, StringComparer.Ordinal).ToList()
            : new List<string>();

        [Test]
        public void AnOptionChangeStopsBeforeAnythingChanges()
        {
            if (VrcFury.Writer == null) Assert.Ignore("Requires the VRCFury integration.");
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(SharedN4N0.Prefab());
            var placed = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            // Made, then half lost: what a project with script errors was left with, and what the installer deletes and makes again.
            N4N0Installer.SetOptions(placed.transform, 8, true, true, 72);
            string made = Path.GetDirectoryName(AssetDatabase.GetAssetPath(Controller(placed))).Replace('\\', '/');
            N4N0Installer.SetOptions(placed.transform, 8, false, false, 72);
            Assert.That(made, Does.StartWith(N4N0Installer.OptionsFolder));
            AssetDatabase.DeleteAsset(made + "/Menu.asset");
            var files = Files(N4N0Installer.OptionsFolder);
            var objects = placed.GetComponentsInChildren<Transform>(true).Length;

            broken = true;
            var stopped = Assert.Throws<ScriptErrorsException>(() => N4N0Installer.SetOptions(placed.transform, 8, true, true, 72));
            StringAssert.Contains("script errors", stopped.Message);
            StringAssert.Contains("Console", stopped.Message);
            // The light is the first thing an option change adds: not even that.
            Assert.Throws<ScriptErrorsException>(() => N4N0Installer.SetOptions(placed.transform, 16, true, true, 128, light: true));
            CollectionAssert.AreEqual(files, Files(N4N0Installer.OptionsFolder), "Nothing was deleted or written");
            Assert.AreEqual((8, false, false, 72, false), N4N0Installer.OptionsOf(placed.transform));
            Assert.AreEqual(objects, placed.GetComponentsInChildren<Transform>(true).Length);

            broken = false;
            N4N0Installer.SetOptions(placed.transform, 8, true, true, 72);
            Assert.AreEqual((8, true, true, 72, false), N4N0Installer.OptionsOf(placed.transform), "Once the scripts compile, the same choice works");
        }

        // Options whose files are there need nothing built: they still change.
        [Test]
        public void AnOptionWithItsFilesStillChanges()
        {
            if (VrcFury.Writer == null) Assert.Ignore("Requires the VRCFury integration.");
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(SharedN4N0.Prefab());
            var placed = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            N4N0Installer.SetOptions(placed.transform, 8, true, false, 72);
            N4N0Installer.SetOptions(placed.transform, 8, false, false, 72);
            broken = true;
            N4N0Installer.SetOptions(placed.transform, 8, true, false, 72);
            Assert.AreEqual((8, true, false, 72, false), N4N0Installer.OptionsOf(placed.transform));
        }

        [Test]
        public void NoItemIsMadeAndNoFolderIsLeft()
        {
            broken = true;
            Assert.Throws<ScriptErrorsException>(() => N4N0Installer.CreatePrefab(folder));
            Assert.IsFalse(AssetDatabase.IsValidFolder(folder));
            Assert.IsFalse(Directory.Exists(folder));
        }

        [Test]
        public void ADriverIsAddedOrTheReasonIsSaid()
        {
            var state = new AnimatorState { name = "Driven" };
            try { Assert.IsNotNull(ScriptErrors.Driver(state)); }
            finally { foreach (var behaviour in state.behaviours) Object.DestroyImmediate(behaviour, true); Object.DestroyImmediate(state); }
        }

        private static RuntimeAnimatorController Controller(GameObject placed)
        {
            foreach (var component in placed.GetComponents(VrcFury.Component))
                using (var serialized = new SerializedObject(component))
                {
                    var controllers = serialized.FindProperty("content.controllers");
                    if (controllers == null || controllers.arraySize == 0) continue;
                    var reference = controllers.GetArrayElementAtIndex(0).FindPropertyRelative("controller.objRef");
                    if (reference?.objectReferenceValue is RuntimeAnimatorController controller) return controller;
                }
            throw new InvalidOperationException("The N4N0 has no controller.");
        }
    }
}
