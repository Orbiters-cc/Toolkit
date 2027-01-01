using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using Orbiters.Toolkit.Editor.VRChat;
using Orbiters.Toolkit.VRChat;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using VRC.Core;

namespace Orbiters.Toolkit.Editor.Tests
{
    /// <summary>Orbiters - N4N0's setup request when Unity's tools use another server. The real switch is never set: every project on the computer shares it.</summary>
    public sealed class SetupRequestTests
    {
        private string path;
        private Action<bool> switchServer;
        private Func<string, string, Task<List<ProjectSetupRequests.AvatarPlace>>> findAvatars;

        [SetUp]
        public void SetUp()
        {
            // Outside the project's own folder: an answer to it is then left alone.
            path = Path.Combine(Path.GetTempPath(), "orbiters-setup-request-" + Guid.NewGuid().ToString("N") + ".json");
            switchServer = SetupRequestWindow.SwitchServer;
            findAvatars = SetupRequestWindow.FindAvatars;
            List(Place("Test avatar", "Assets/Test.unity"));
        }

        [TearDown]
        public void TearDown()
        {
            SetupRequestWindow.SwitchServer = switchServer;
            SetupRequestWindow.FindAvatars = findAvatars;
            SetupRequestWindow.Current = null;
            if (File.Exists(path)) File.Delete(path);
        }

        private static JObject Request(string server) => new JObject
        {
            ["schema"] = 1, ["id"] = "test", ["server"] = server,
            ["avatar"] = new JObject { ["id"] = "avtr_test", ["name"] = "Test avatar", ["scene"] = "Assets/Test.unity" },
            ["items"] = new JArray(new JObject { ["kind"] = "gallery", ["assetId"] = 29, ["name"] = "N4N0" }),
            ["then"] = new JArray("save-scene"),
        };

        private static string Here => OrbitersEnvironment.ApiUrl();
        private static string There => OrbitersEnvironment.ApiUrl("", !OrbitersEnvironment.IsDevelopment);

        [Test]
        public void OnlyARequestForTheOtherKnownServerCanSwitchTheTools()
        {
            Assert.IsNull(ProjectSetupRequests.SwitchFor(Request(Here)));
            Assert.IsNull(ProjectSetupRequests.SwitchFor(Request(Here.TrimEnd('/'))));
            Assert.IsNull(ProjectSetupRequests.SwitchFor(Request(null)));
            Assert.IsNull(ProjectSetupRequests.SwitchFor(null));
            Assert.AreEqual(!OrbitersEnvironment.IsDevelopment, ProjectSetupRequests.SwitchFor(Request(There)));

            var unknown = Request("https://orbiters.example/");
            Assert.IsTrue(ProjectSetupRequests.ForOtherServer(unknown));
            Assert.IsNull(ProjectSetupRequests.SwitchFor(unknown), "There is no switch for a server the tools do not know.");
        }

        [Test]
        public void TheWindowSaysTheSwitchAndItsButtonMakesItOnce()
        {
            var set = new System.Collections.Generic.List<bool>();
            SetupRequestWindow.SwitchServer = set.Add;
            var window = Window(Request(There));
            try
            {
                Assert.IsNotNull(window.rootVisualElement.Q("setup-switch"));
                Assert.AreEqual("Switch and add", window.rootVisualElement.Q<Button>("setup-add").text);
                Assert.IsEmpty(set, "Showing the question switches nothing.");
                window.Add(!OrbitersEnvironment.IsDevelopment);
                Assert.AreEqual(new[] { !OrbitersEnvironment.IsDevelopment }, set.ToArray());
            }
            finally { if (window) UnityEngine.Object.DestroyImmediate(window); }
        }

        [Test]
        public void ARequestForTheSameServerIsAskedAsBefore()
        {
            var window = Window(Request(Here));
            try
            {
                Assert.IsNull(window.rootVisualElement.Q("setup-switch"));
                Assert.AreEqual("Add N4N0", window.rootVisualElement.Q<Button>("setup-add").text);
            }
            finally { UnityEngine.Object.DestroyImmediate(window); }
        }

        [Test]
        public void TheLoadedVersionIsSaidForTheDesktop()
        {
            string folder = path + ".folder";
            try
            {
                ProjectSetupRequests.SayLoaded(folder);
                var said = JObject.Parse(File.ReadAllText(Path.Combine(folder, ProjectSetupRequests.LoadedFile)));
                Assert.AreEqual(UnityEditor.PackageManager.PackageInfo.FindForAssembly(typeof(ProjectSetupRequests).Assembly).version, (string)said["version"]);
                Assert.AreEqual(System.Diagnostics.Process.GetCurrentProcess().Id, (int)said["pid"]);
            }
            finally { if (Directory.Exists(folder)) Directory.Delete(folder, true); }
        }

        private static ProjectSetupRequests.AvatarPlace Place(string name, string scene) => new ProjectSetupRequests.AvatarPlace { Name = name, Scene = scene };
        private static void List(params ProjectSetupRequests.AvatarPlace[] avatars) => SetupRequestWindow.FindAvatars = (_, __) => Task.FromResult(avatars.ToList());

        // Several copies of the avatar: all listed and ticked, and the button says on how many.
        [Test]
        public void EveryMatchingAvatarIsListedAndTickedToChooseFrom()
        {
            List(Place("Canine", "Assets/Canine.unity"), Place("Canine Halloween", "Assets/Canine.unity"), Place("Canine", "Assets/Beach.unity"));
            var window = Window(Request(Here));
            try
            {
                var root = window.rootVisualElement;
                var add = root.Q<Button>("setup-add");
                var boxes = root.Query<CheckBox>().ToList();
                Assert.AreEqual(3, boxes.Count);
                Assert.IsTrue(boxes.All(b => b.Value));
                Assert.AreEqual(("Add to 3 avatars", "Add N4N0 to 3 avatars?"), (add.text, root.Q<Label>("setup-title").text));
                StringAssert.Contains("will be installed on the selected ones", root.Q<Label>("setup-heading").text);

                void Press(int i)
                {
                    using (var press = PointerDownEvent.GetPooled(new Event { type = EventType.MouseDown, button = 0 })) { press.target = boxes[i]; boxes[i].SendEvent(press); }
                }
                Press(1);
                Assert.AreEqual("Add to 2 avatars", add.text);
                CollectionAssert.AreEqual(new[] { "Assets/Canine.unity", "Assets/Beach.unity" }, window.Kept.Select(p => p.Scene).ToList());
                Press(0);
                Assert.AreEqual(("Add to 1 avatar", "Add N4N0 to Canine?"), (add.text, root.Q<Label>("setup-title").text));
                Press(2);
                Assert.IsFalse(add.enabledSelf, "nothing to add to");
                Press(1);
                Assert.IsTrue(add.enabledSelf);
                CollectionAssert.AreEqual(new[] { "Canine Halloween" }, window.Kept.Select(p => p.Name).ToList());
            }
            finally { UnityEngine.Object.DestroyImmediate(window); }
        }

        [Test]
        public void AnAvatarNoLongerInTheProjectCannotBeAddedTo()
        {
            List();
            var window = Window(Request(Here));
            try { Assert.IsFalse(window.rootVisualElement.Q<Button>("setup-add").enabledSelf); }
            finally { UnityEngine.Object.DestroyImmediate(window); }
        }

        private sealed class FakeGallery : ProjectSetupRequests.IGalleryItems
        {
            public readonly List<string> Started = new List<string>();
            public string Fails, State = "done";
            /// <summary>The avatars it finds the item on, and the version: nothing is added there.</summary>
            public readonly Dictionary<string, string> There = new Dictionary<string, string>();
            public string Start(GameObject avatar, int assetId, string version)
            {
                Started.Add(avatar.name);
                if (There.ContainsKey(avatar.name)) return avatar.name;
                var item = new GameObject("Placed"); item.transform.SetParent(avatar.transform, false);
                item.AddComponent<OrbitersAttachment>().gallery = new OrbitersAttachment.GalleryReceipt { assetId = assetId, version = "1.0.41" };
                return avatar.name;
            }
            public (string state, string message, string version) Status(string job) => job == Fails ? ("failed", "No version for it.", null) : (State, null, There.TryGetValue(job, out var version) ? version : "1.0.41");
            public void Show(string job) { }
        }

        // From the request to its result: every copy found (in open scenes and in scene files, a prefab's too), nothing added before
        // the answer, then the items on the ones kept, one failing leaving the others theirs.
        [UnityTest]
        public IEnumerator TheItemsGoOnTheAvatarsKeptAndNoOther()
        {
            const string avatarId = "avtr_00000000-1228-4000-8000-000000000001";
            var sandbox = TestUndoSandbox.Begin();
            string folder = "Assets/__OrbitersSetupTest-" + Guid.NewGuid().ToString("N"), requestId = "test-" + Guid.NewGuid().ToString("N");
            AssetDatabase.CreateFolder("Assets", folder.Substring(7));
            ProjectSetupRequests.TestFolder = Path.Combine(Path.GetTempPath(), "OrbitersSetupTest-" + Guid.NewGuid().ToString("N"));
            string request = Path.Combine(ProjectSetupRequests.Folder, requestId + ".json"), result = Path.Combine(ProjectSetupRequests.Folder, requestId + ".result.json");
            var gallery = ProjectSetupRequests.Gallery; var ask = ProjectSetupRequests.Ask;
            var fake = new FakeGallery();
            var scenes = new List<Scene>();
            try
            {
                GameObject Avatar(string name) { var go = new GameObject(name); go.AddComponent<PipelineManager>().blueprintId = avatarId; return go; }
                Scene Saved(string name, params GameObject[] roots)
                {
                    // From an empty file: Unity adds no new scene beside one that was never saved.
                    string path = folder + "/" + name + ".unity";
                    File.WriteAllText(path, "%YAML 1.1\n%TAG !u! tag:unity3d.com,2011:\n--- !u!29 &1\nOcclusionCullingSettings:\n  m_ObjectHideFlags: 0\n");
                    AssetDatabase.ImportAsset(path);
                    var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive); scenes.Add(scene);
                    foreach (var root in roots) SceneManager.MoveGameObjectToScene(root, scene);
                    EditorSceneManager.SaveScene(scene);
                    return scene;
                }
                var plain = Avatar("Prefab canine"); plain.GetComponent<PipelineManager>().blueprintId = "";
                var prefab = PrefabUtility.SaveAsPrefabAsset(plain, folder + "/Prefab canine.prefab"); UnityEngine.Object.DestroyImmediate(plain);
                GameObject Instance(string name) { var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab); if (name != null) go.name = name; go.GetComponent<PipelineManager>().blueprintId = avatarId; PrefabUtility.RecordPrefabInstancePropertyModifications(go.GetComponent<PipelineManager>()); return go; }
                var holder = new GameObject("Holder"); var inside = Avatar("Canine: \"Beach\""); inside.transform.SetParent(holder.transform); inside.SetActive(false);
                var other = new GameObject("Someone else"); other.AddComponent<PipelineManager>().blueprintId = avatarId.Replace("0001", "0002");
                var one = Saved("One", Avatar("Canine"), Avatar("Canine Halloween"), other);
                var two = Saved("Two", holder, Instance("Canine as prefab"), Instance(null));

                // From the files: the same avatars, by the same keys as the open scenes'.
                var finding = ProjectSetupRequests.FindAvatars(avatarId, "?");
                while (!finding.IsCompleted) yield return null;
                var open = finding.Result;
                CollectionAssert.AreEquivalent(new[] { "Canine", "Canine Halloween", "Canine: \"Beach\"", "Canine as prefab", "Prefab canine" }, open.Select(a => a.Name).ToList());
                var files = new[] { "One", "Two" }.Select(n => folder + "/" + n + ".unity").SelectMany(p => ProjectSetupRequests.InSceneFile(Path.GetFullPath(p), p, avatarId)).ToList();
                CollectionAssert.AreEquivalent(open.Select(a => a.Scene + " " + a.Key).ToList(), files.Select(a => a.Scene + " " + a.Key).ToList());
                foreach (var file in files.Where(f => f.Name != null)) Assert.AreEqual(open.Single(o => o.Key == file.Key && o.Scene == file.Scene).Name, file.Name);

                Directory.CreateDirectory(ProjectSetupRequests.Folder);
                var asked = new JObject
                {
                    ["schema"] = 1, ["id"] = requestId, ["server"] = Here, ["avatar"] = new JObject { ["id"] = avatarId, ["name"] = "Canine" },
                    ["items"] = new JArray(new JObject { ["kind"] = "gallery", ["assetId"] = 30, ["name"] = "N4N0" }), ["then"] = new JArray(),
                };
                File.WriteAllText(request, asked.ToString());
                ProjectSetupRequests.Gallery = fake;
                int questions = 0; ProjectSetupRequests.Ask = (_, id) => { if (id == requestId) questions++; };
                for (int i = 0; i < 3; i++) ProjectSetupRequests.Tick();
                Assert.AreEqual((3, 0), (questions, fake.Started.Count), "nothing before the answer");

                fake.Fails = "Canine as prefab";
                ProjectSetupRequests.Answer(request, requestId, true, open.Where(a => a.Name != "Canine" && a.Name != "Prefab canine"));
                for (int i = 0; i < 12 && !File.Exists(result); i++) ProjectSetupRequests.Tick();
                CollectionAssert.AreEquivalent(new[] { "Canine Halloween", "Canine: \"Beach\"", "Canine as prefab" }, fake.Started);
                var said = JObject.Parse(File.ReadAllText(result));
                Assert.AreEqual("failed", (string)said["status"], "one was not");
                StringAssert.Contains("added to Canine Halloween, Canine: \"Beach\".", (string)said["message"]);
                StringAssert.Contains("Not added to Canine as prefab: No version for it.", (string)said["message"]);
                Assert.AreEqual(3, said["avatars"].Count());
                Assert.AreEqual(1, said["installed"].Count());
                Assert.IsFalse(File.Exists(request));
            }
            finally
            {
                ProjectSetupRequests.Gallery = gallery; ProjectSetupRequests.Ask = ask;
                if (Directory.Exists(ProjectSetupRequests.TestFolder)) Directory.Delete(ProjectSetupRequests.TestFolder, true);
                ProjectSetupRequests.TestFolder = null;
                foreach (var scene in scenes) EditorSceneManager.CloseScene(scene, true);
                AssetDatabase.DeleteAsset(folder);
                sandbox.End();
            }
        }

        // While My Avatar waits for an answer the person saves the scene under another name, then opens the first one again: the
        // scene they are in is left alone, and the item is only saved and called done where it is.
        [UnityTest]
        public IEnumerator ASceneSavedUnderAnotherNameMeanwhileIsFollowed([Values(false, true)] bool closed)
        {
            const string avatarId = "avtr_00000000-1317-4000-8000-000000000001";
            string folder = "Assets/__OrbitersSetupTest-" + Guid.NewGuid().ToString("N"), requestId = "test-" + Guid.NewGuid().ToString("N");
            AssetDatabase.CreateFolder("Assets", folder.Substring(7));
            ProjectSetupRequests.TestFolder = Path.Combine(Path.GetTempPath(), "OrbitersSetupTest-" + Guid.NewGuid().ToString("N"));
            string request = Path.Combine(ProjectSetupRequests.Folder, requestId + ".json"), result = Path.Combine(ProjectSetupRequests.Folder, requestId + ".result.json");
            var gallery = ProjectSetupRequests.Gallery; var ask = ProjectSetupRequests.Ask;
            var fake = new FakeGallery { State = "running" };
            string first = folder + "/First.unity", second = folder + "/Second.unity";
            File.WriteAllText(first, "%YAML 1.1\n%TAG !u! tag:unity3d.com,2011:\n--- !u!29 &1\nOcclusionCullingSettings:\n  m_ObjectHideFlags: 0\n");
            AssetDatabase.ImportAsset(first);
            var scene = EditorSceneManager.OpenScene(first, OpenSceneMode.Additive);
            try
            {
                var avatar = new GameObject("Canine"); avatar.AddComponent<PipelineManager>().blueprintId = avatarId;
                SceneManager.MoveGameObjectToScene(avatar, scene);
                EditorSceneManager.SaveScene(scene);
                var finding = ProjectSetupRequests.FindAvatars(avatarId, "?");
                while (!finding.IsCompleted) yield return null;
                Directory.CreateDirectory(ProjectSetupRequests.Folder);
                File.WriteAllText(request, new JObject
                {
                    ["schema"] = 1, ["id"] = requestId, ["server"] = Here, ["avatar"] = new JObject { ["id"] = avatarId, ["name"] = "Canine" },
                    ["items"] = new JArray(new JObject { ["kind"] = "gallery", ["assetId"] = 30, ["name"] = "N4N0" }), ["then"] = new JArray("save-scene"),
                }.ToString());
                ProjectSetupRequests.Gallery = fake; ProjectSetupRequests.Ask = (_, __) => { };
                ProjectSetupRequests.Answer(request, requestId, true, finding.Result);
                for (int i = 0; i < 3; i++) ProjectSetupRequests.Tick();
                Assert.AreEqual(1, fake.Started.Count);

                EditorSceneManager.SaveScene(scene, second);
                // (Closed before the next look: where it was saved is not known then.)
                if (!closed) ProjectSetupRequests.Tick();
                Assert.IsTrue(avatar && SceneManager.GetSceneByPath(second).isLoaded && !SceneManager.GetSceneByPath(first).isLoaded, "the person's scene stays");
                new GameObject("N4N0").transform.SetParent(avatar.transform);
                if (closed)
                {
                    EditorSceneManager.CloseScene(scene, true);
                    scene = EditorSceneManager.OpenScene(first, OpenSceneMode.Additive);
                }
                fake.State = "done";
                for (int i = 0; i < 4 && !File.Exists(result); i++) ProjectSetupRequests.Tick();
                var said = JObject.Parse(File.ReadAllText(result));
                Assert.AreEqual(closed ? "failed" : "done", (string)said["status"], (string)said["message"]);
                StringAssert.DoesNotContain("m_Name: N4N0", File.ReadAllText(first));
                if (!closed) StringAssert.Contains("m_Name: N4N0", File.ReadAllText(second));
            }
            finally
            {
                ProjectSetupRequests.Gallery = gallery; ProjectSetupRequests.Ask = ask;
                if (Directory.Exists(ProjectSetupRequests.TestFolder)) Directory.Delete(ProjectSetupRequests.TestFolder, true);
                ProjectSetupRequests.TestFolder = null;
                if (scene.isLoaded) EditorSceneManager.CloseScene(scene, true);
                AssetDatabase.DeleteAsset(folder);
            }
        }

        // The request went on to its second avatar after Unity started again: with that one's scene closed, the first one's is
        // not taken for it (it has the item already), nor saved with what the person is doing there.
        [UnityTest]
        public IEnumerator TheNextAvatarIsNotTakenForTheOneBefore()
        {
            const string avatarId = "avtr_00000000-1317-4000-8000-000000000002";
            using (var asked = new Asked(avatarId, "First", "Second"))
            {
                yield return asked.Answered();
                // Unity's objects are others after a start: what this run knew of the first one is gone.
                SessionState.EraseInt("Orbiters.Toolkit.SetupRequest.Avatar." + asked.Id);
                ProjectSetupRequests.Tick();
                asked.Gallery.State = "done";
                ProjectSetupRequests.Tick();
                asked.Gallery.State = "running";
                for (int i = 0; i < 2; i++) ProjectSetupRequests.Tick();
                CollectionAssert.AreEqual(new[] { "First", "Second" }, asked.Gallery.Started);

                EditorSceneManager.SaveScene(asked.Scenes[1]);
                EditorSceneManager.CloseScene(asked.Scenes[1], true);
                var mine = new GameObject("Unsaved work"); SceneManager.MoveGameObjectToScene(mine, asked.Scenes[0]);
                ProjectSetupRequests.Tick();
                Assert.AreEqual(asked.Path("Second"), (string)asked.State["avatars"][1]["Scene"]);
                asked.Scenes[1] = EditorSceneManager.OpenScene(asked.Path("Second"), OpenSceneMode.Additive);
                asked.Gallery.State = "done";
                var said = asked.Result();
                Assert.AreEqual("done", (string)said["status"], (string)said["message"]);
                StringAssert.DoesNotContain("Unsaved work", File.ReadAllText(asked.Path("First")));
            }
        }

        // The item was undone between My Avatar's end and the next look: not done, and that scene is not saved.
        [UnityTest]
        public IEnumerator AnItemThatIsNotOnTheAvatarAnyMoreIsNotDone()
        {
            using (var asked = new Asked("avtr_00000000-1317-4000-8000-000000000003", "First"))
            {
                yield return asked.Answered();
                foreach (var item in asked.Scenes[0].GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<OrbitersAttachment>())) UnityEngine.Object.DestroyImmediate(item.gameObject);
                var mine = new GameObject("Unsaved work"); SceneManager.MoveGameObjectToScene(mine, asked.Scenes[0]);
                asked.Gallery.State = "done";
                var said = asked.Result();
                Assert.AreEqual("failed", (string)said["status"]);
                StringAssert.Contains("is not on the avatar", (string)said["message"]);
                StringAssert.DoesNotContain("Unsaved work", File.ReadAllText(asked.Path("First")));
            }
        }

        // Nothing was added where the item was already, by hand or at the gallery's version: the answer says so, and is done all the same.
        [UnityTest]
        public IEnumerator WhatWasThereAlreadyIsNotCalledAdded([Values("by hand", "same version", "older version", "one of two")] string how)
        {
            using (var asked = how == "one of two" ? new Asked("avtr_00000000-1320-4000-8000-000000000001", "First", "Second") : new Asked("avtr_00000000-1320-4000-8000-000000000001", "First"))
            {
                if (how != "older version") asked.Gallery.There["First"] = how == "same version" ? "1.0.41" : "";
                if (how == "same version" || how == "older version")
                {
                    var item = new GameObject("Placed"); item.transform.SetParent(asked.Scenes[0].GetRootGameObjects().Single().transform, false);
                    item.AddComponent<OrbitersAttachment>().gallery = new OrbitersAttachment.GalleryReceipt { assetId = 30, version = how == "same version" ? "1.0.41" : "1.0.40" };
                }
                yield return asked.Answered();
                asked.Gallery.State = "done";
                var said = asked.Result();
                Assert.AreEqual("done", (string)said["status"]);
                Assert.AreEqual(how == "older version" ? "N4N0 1.0.41 added to First." : how == "one of two" ? "N4N0 1.0.41 added to Second. N4N0 is on First already." : "N4N0 is on First already.", (string)said["message"]);
                Assert.AreEqual(how == "by hand" ? "" : "1.0.41", (string)said["installed"].Single()["version"]);
                Assert.IsTrue(said["avatars"].All(a => (string)a["status"] == "done"));
            }
        }

        // A request for an avatar in saved scenes of the test's own, one each, all open; My Avatar is at work on the first once answered.
        private sealed class Asked : IDisposable
        {
            public readonly FakeGallery Gallery = new FakeGallery { State = "running" };
            public readonly List<Scene> Scenes = new List<Scene>();
            public readonly string Id = "test-" + Guid.NewGuid().ToString("N");
            private readonly string avatarId, folder = "Assets/__OrbitersSetupTest-" + Guid.NewGuid().ToString("N");
            private readonly ProjectSetupRequests.IGalleryItems gallery = ProjectSetupRequests.Gallery;
            private readonly Action<string, string> ask = ProjectSetupRequests.Ask;

            public Asked(string avatarId, params string[] scenes)
            {
                this.avatarId = avatarId;
                AssetDatabase.CreateFolder("Assets", folder.Substring(7));
                ProjectSetupRequests.TestFolder = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "OrbitersSetupTest-" + Guid.NewGuid().ToString("N"));
                foreach (string name in scenes)
                {
                    File.WriteAllText(Path(name), "%YAML 1.1\n%TAG !u! tag:unity3d.com,2011:\n--- !u!29 &1\nOcclusionCullingSettings:\n  m_ObjectHideFlags: 0\n");
                    AssetDatabase.ImportAsset(Path(name));
                    var scene = EditorSceneManager.OpenScene(Path(name), OpenSceneMode.Additive); Scenes.Add(scene);
                    var avatar = new GameObject(name); avatar.AddComponent<PipelineManager>().blueprintId = avatarId;
                    SceneManager.MoveGameObjectToScene(avatar, scene);
                    EditorSceneManager.SaveScene(scene);
                }
            }

            public string Path(string scene) => folder + "/" + scene + ".unity";
            private string At(string end) => System.IO.Path.Combine(ProjectSetupRequests.Folder, Id + end);
            public JObject State => JObject.Parse(File.ReadAllText(At(".state.json")));

            public IEnumerator Answered()
            {
                var finding = ProjectSetupRequests.FindAvatars(avatarId, "?");
                while (!finding.IsCompleted) yield return null;
                Directory.CreateDirectory(ProjectSetupRequests.Folder);
                File.WriteAllText(At(".json"), new JObject
                {
                    ["schema"] = 1, ["id"] = Id, ["server"] = Here, ["avatar"] = new JObject { ["id"] = avatarId, ["name"] = "Canine" },
                    ["items"] = new JArray(new JObject { ["kind"] = "gallery", ["assetId"] = 30, ["name"] = "N4N0" }), ["then"] = new JArray("save-scene"),
                }.ToString());
                ProjectSetupRequests.Gallery = Gallery; ProjectSetupRequests.Ask = (_, __) => { };
                ProjectSetupRequests.Answer(At(".json"), Id, true, finding.Result.OrderBy(p => p.Scene));
                for (int i = 0; i < 3; i++) ProjectSetupRequests.Tick();
                Assert.AreEqual(1, Gallery.Started.Count);
            }

            public JObject Result()
            {
                for (int i = 0; i < 4 && !File.Exists(At(".result.json")); i++) ProjectSetupRequests.Tick();
                return JObject.Parse(File.ReadAllText(At(".result.json")));
            }

            public void Dispose()
            {
                ProjectSetupRequests.Gallery = gallery; ProjectSetupRequests.Ask = ask;
                if (Directory.Exists(ProjectSetupRequests.TestFolder)) Directory.Delete(ProjectSetupRequests.TestFolder, true);
                ProjectSetupRequests.TestFolder = null;
                foreach (var scene in Scenes) if (scene.isLoaded) EditorSceneManager.CloseScene(scene, true);
                AssetDatabase.DeleteAsset(folder);
            }
        }

        // Taken back by Orbiters - N4N0 (Cancel, or Ask again under a new id): its window goes, unanswered; one that is still asked stays,
        // also when the folder of the requests is gone.
        [Test]
        public void TheQuestionOfARequestTakenBackCloses([Values(false, true)] bool askedAgain)
        {
            string folder = ProjectSetupRequests.TestFolder = Path.Combine(Path.GetTempPath(), "OrbitersSetupTest-" + Guid.NewGuid().ToString("N"));
            var ask = ProjectSetupRequests.Ask; ProjectSetupRequests.Ask = SetupRequestWindow.Ask;
            var others = Resources.FindObjectsOfTypeAll<SetupRequestWindow>();
            List<SetupRequestWindow> Windows() => Resources.FindObjectsOfTypeAll<SetupRequestWindow>().Except(others).ToList();
            string Ask(string id)
            {
                var request = Request(Here); request["id"] = id;
                string at = Path.Combine(folder, id + ".json");
                File.WriteAllText(at, request.ToString());
                ProjectSetupRequests.Tick();
                return at;
            }
            try
            {
                Directory.CreateDirectory(folder);
                string first = Ask("test-" + Guid.NewGuid().ToString("N"));
                var window = Windows().Single();
                ProjectSetupRequests.Tick();
                Assert.AreSame(window, Windows().Single(), "still asked");
                File.Delete(first);
                if (askedAgain) Ask("test-" + Guid.NewGuid().ToString("N"));
                else { Directory.Delete(folder, true); ProjectSetupRequests.Tick(); }
                Assert.IsTrue(window == null, "the old one is gone");
                Assert.AreEqual(askedAgain ? 1 : 0, Windows().Count);
                if (askedAgain) Assert.IsEmpty(Directory.GetFiles(folder, "*.result.json"), "closing it answered nothing");
            }
            finally
            {
                foreach (var left in Windows()) UnityEngine.Object.DestroyImmediate(left);
                ProjectSetupRequests.Ask = ask; ProjectSetupRequests.TestFolder = null;
                if (Directory.Exists(folder)) Directory.Delete(folder, true);
            }
        }

        private SetupRequestWindow Window(JObject request)
        {
            File.WriteAllText(path, request.ToString());
            SetupRequestWindow.Ask(path, "test-" + Guid.NewGuid().ToString("N"));
            var window = Resources.FindObjectsOfTypeAll<SetupRequestWindow>().Last();
            if (window.rootVisualElement.childCount == 0) window.CreateGUI();
            return window;
        }
    }
}
