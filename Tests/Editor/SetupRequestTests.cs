using System;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using Orbiters.Toolkit.Editor.VRChat;
using UnityEngine;
using UnityEngine.UIElements;

namespace Orbiters.Toolkit.Editor.Tests
{
    /// <summary>Orbiters - N4N0's setup request when Unity's tools use another server. The real switch is never set: every project on the computer shares it.</summary>
    public sealed class SetupRequestTests
    {
        private string path;
        private Action<bool> switchServer;

        [SetUp]
        public void SetUp()
        {
            // Outside the project's own folder: an answer to it is then left alone.
            path = Path.Combine(Path.GetTempPath(), "orbiters-setup-request-" + Guid.NewGuid().ToString("N") + ".json");
            switchServer = SetupRequestWindow.SwitchServer;
        }

        [TearDown]
        public void TearDown()
        {
            SetupRequestWindow.SwitchServer = switchServer;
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
