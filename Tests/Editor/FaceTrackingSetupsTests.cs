using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Orbiters.Toolkit.Editor.VRChat;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using VRC.SDK3.Avatars.Components;
using VRC.SDK3.Avatars.ScriptableObjects;
using Object = UnityEngine.Object;

namespace Orbiters.Toolkit.Editor.Tests
{
    // A face tracking setup is what brings the tracked values to the avatar (declares them, with a controller of its own
    // reading them), never what only reads them: Druffle's eye moods, cheek squish and eye flare read VRCFaceTracking's
    // values and move the face, and are reactions.
    public sealed class FaceTrackingSetupsTests
    {
        private string folder;
        private readonly List<Object> owned = new List<Object>();

        private static readonly string[] Unified = { "FT/v2/EyeLeftX", "FT/v2/EyeRightX", "FT/v2/EyeY", "FT/v2/JawOpen", "FT/v2/MouthClosed", "FT/v2/TongueOut" };

        [SetUp]
        public void SetUp()
        {
            folder = "Assets/__ToolkitFaceTrackingSetups-" + Guid.NewGuid().ToString("N");
            AssetDatabase.CreateFolder("Assets", folder.Substring("Assets/".Length));
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var o in owned) if (o != null) Object.DestroyImmediate(o);
            owned.Clear();
            AssetDatabase.DeleteAsset(folder);
        }

        [TestCase("FT/v2/JawOpen", "v2/JawOpen")]
        [TestCase("FT/v2/JawOpen4", "v2/JawOpen")]
        [TestCase("FT/v2/JawXNegative", "v2/JawX")]
        [TestCase("OSCm/Proxy/FT/v2/EyeY", "v2/EyeY")]
        [TestCase("v2/EyeLidLeft", "v2/EyeLidLeft")]
        [TestCase("LeftEyeX", "LeftEyeX")]
        [TestCase("SmileSadRightNegative", "SmileSadRight")]
        [TestCase("FT/JawOpen", "JawOpen")]
        [TestCase("TongueLongStep1", "TongueLongStep")]
        // OSCmooth's copies: its suffixes, its folders, its first prefix.
        [TestCase("LeftEyeXOSCm_Proxy", "LeftEyeX")]
        [TestCase("SmileSadLeftOSCm_Proxy", "SmileSadLeft")]
        [TestCase("JawOpenSuckOSCm_Proxy", "JawOpenSuck")]
        [TestCase("EyesYOSCm_SmootherRemote", "EyesY")]
        [TestCase("OSCm/Proxy/LeftEyeX", "LeftEyeX")]
        [TestCase("OSCm/Smooth/FT/v2/JawOpen", "v2/JawOpen")]
        [TestCase("OSCm_TongueSteps", "TongueSteps")]
        [TestCase("OSCm_Local", null)]
        [TestCase("OSCmooth_Net", null)]
        // Binary parts up to 128, one part only.
        [TestCase("FT/v2/JawOpen16", "v2/JawOpen")]
        [TestCase("FT/v2/JawOpen64", "v2/JawOpen")]
        [TestCase("FT/v2/JawOpen128", "v2/JawOpen")]
        [TestCase("MouthOverlay", "MouthOverlay")]
        [TestCase("MaxDilation", "MaxDilation")]
        [TestCase("EyeTrackingActive", null)]
        [TestCase("FT/v2/EyeTrackingActive", null)]
        [TestCase("FacialExpressionsDisabled", null)]
        [TestCase("OSCm/BlendSet", null)]
        [TestCase("FT/Hat", null)]
        [TestCase("Go/Float", null)]
        [TestCase("Mouth", null)]
        public void ATrackedValueIsKnownByItsName(string parameter, string value) => Assert.AreEqual(value, FaceTrackingSetups.Value(parameter));

        [Test]
        public void AFullControllerDeclaringTrackedValuesItReadsIsASetup()
        {
            var root = Avatar();
            var tracking = Bringing(root, "Face tracking", Unified, Reading("Template FX", Unified));
            var setup = FaceTrackingSetups.Find(root.transform).Single();
            Assert.AreEqual(tracking, setup.Object);
            Assert.IsFalse(setup.Native);
            CollectionAssert.AreEquivalent(new[] { "v2/EyeLeftX", "v2/EyeRightX", "v2/EyeY", "v2/JawOpen", "v2/MouthClosed", "v2/TongueOut" }, setup.Values);
            Assert.AreEqual("Template FX", setup.Controllers.Single().name);

            tracking.tag = "EditorOnly";
            Assert.IsEmpty(FaceTrackingSetups.Find(root.transform), "left out of uploads, it brings nothing");
        }

        [Test]
        public void WhatOnlyReadsTrackedValuesIsAReaction()
        {
            var root = Avatar();
            // Druffle's cheek squish: its own parameters, none of them tracked; it moves two shapes with the eyelids.
            Bringing(root, "Cheek Squish", new[] { "CheekSquish" }, Reading("T_CheekSquish_FX", new[] { "OSCm/Proxy/FT/v2/EyeLidLeft", "OSCm/Proxy/FT/v2/EyeLidRight" }));
            // Its eye flare: four tracked values on twelve shapes, still declared by something else.
            Bringing(root, "Idle Eye Flare", new[] { "EyeFlare" }, Reading("I_IdleEyeFlare_FX", new[] { "FT/v2/EyeSquintLeft", "FT/v2/EyeSquintRight", "FT/v2/SmileFrownLeft", "FT/v2/SmileFrownRight" }, 12));
            // Only the switches saying whether tracking is on.
            Bringing(root, "Gestures", new[] { "EyeTrackingActive", "LipTrackingActive", "FacialExpressionsDisabled" }, Reading("G_Gestures_FX", new[] { "EyeTrackingActive", "LipTrackingActive" }));
            // Two values: under the few a setup declares.
            Bringing(root, "Brows", new[] { "FT/v2/BrowExpressionLeft", "FT/v2/BrowExpressionRight" }, Reading("Brows FX", new[] { "FT/v2/BrowExpressionLeft", "FT/v2/BrowExpressionRight" }));
            // An Animator below the avatar can never receive tracking: nothing declares its parameters.
            var animator = new GameObject("Own FT"); animator.transform.SetParent(root.transform, false);
            animator.AddComponent<Animator>().runtimeAnimatorController = Reading("Own FT", Unified, 20);
            // The avatar's own FX reading them, its parameters not declaring them.
            Layer(root, Reading("Creator FX", Unified, 20));
            Assert.IsEmpty(FaceTrackingSetups.Find(root.transform));
        }

        [Test]
        public void ParametersDeclaredOnOneObjectAndReadBelowItAreOneSetup()
        {
            var root = Avatar();
            var parent = Bringing(root, "FT Params", Unified, Reading("Params Only FX", new[] { "Hat" }));
            Assert.IsEmpty(FaceTrackingSetups.Find(root.transform), "declared, read by nothing");
            Bringing(parent, "FT Logic", new[] { "Hat2" }, Reading("FT Logic FX", Unified));
            var setup = FaceTrackingSetups.Find(root.transform).Single();
            Assert.AreEqual(parent, setup.Object, "what leaves it out is the object declaring them");
            CollectionAssert.Contains(setup.Controllers.Select(c => c.name).ToList(), "FT Logic FX");
        }

        [Test]
        public void TwoFullControllersOnOneObjectAreOneSetup()
        {
            var root = Avatar();
            var host = Bringing(root, "FT", Unified, Reading("Params Only FX", new[] { "Hat" }));
            FullController(host, new[] { "Hat2" }, Reading("FT Logic FX", Unified), true);
            var setup = FaceTrackingSetups.Find(root.transform).Single();
            Assert.AreEqual(host, setup.Object);
            Assert.AreEqual("FT Logic FX", setup.Controllers.Single().name);
        }

        [Test]
        public void TheAvatarsOwnParametersReadByAFullControllerAreASetup()
        {
            var root = Avatar();
            var descriptor = root.GetComponent<VRCAvatarDescriptor>();
            descriptor.customExpressions = true;
            descriptor.expressionParameters = Parameters("Avatar Params", Unified);
            Assert.IsEmpty(FaceTrackingSetups.Find(root.transform), "stale: declared, read by nothing");
            // Renamed by VRCFury (not global): it reads its own copies, not the avatar's.
            var renamed = Bringing(root, "Local Logic", new[] { "Hat" }, Reading("Local Logic FX", Unified), global: false);
            Assert.IsEmpty(FaceTrackingSetups.Find(root.transform), "a Full Controller reads its own names unless they are global");
            // Its deprecated "all non-synced are global": what its parameters don't declare is the avatar's.
            AllNonsyncedAreGlobal(renamed);
            var setup = FaceTrackingSetups.Find(root.transform).Single();
            Assert.AreEqual(root, setup.Object);
            Assert.AreEqual(descriptor, setup.By);
            Assert.AreEqual("Local Logic FX", setup.Controllers.Single().name);
        }

        [Test]
        public void AnOverrideControllerReadsWhatItsControllerReads()
        {
            var root = Avatar();
            var descriptor = root.GetComponent<VRCAvatarDescriptor>();
            descriptor.customExpressions = true;
            descriptor.expressionParameters = Parameters("Avatar Params", Unified);
            Layer(root, Override("Avatar FX", Reading("Avatar Base FX", Unified)));
            Assert.AreEqual("Avatar Base FX", FaceTrackingSetups.Find(root.transform).Single().Controllers.Single().name, "in the descriptor");

            var other = Avatar();
            Bringing(other, "FT", Unified, Override("Template FX", Reading("Template Base FX", Unified)));
            Assert.AreEqual("Template Base FX", FaceTrackingSetups.Find(other.transform).Single().Controllers.Single().name, "in a Full Controller");
        }

        [Test]
        public void VrcFuryRenamesWhatItDoesNotKeepGlobal()
        {
            var root = Avatar();
            Bringing(root, "Local", Unified, Reading("Local FX", Unified), global: false);
            Assert.IsEmpty(FaceTrackingSetups.Find(root.transform), "renamed VF##_…, no OSC app reaches them");
        }

        [Test]
        public void TheAvatarsOwnParametersReadByItsControllersAreASetup()
        {
            var root = Avatar();
            var descriptor = root.GetComponent<VRCAvatarDescriptor>();
            descriptor.customExpressions = true;
            descriptor.expressionParameters = Parameters("Avatar Params", new[] { "LeftEyeX", "RightEyeX", "EyesY", "JawOpenSuck", "Hat" });
            Assert.IsEmpty(FaceTrackingSetups.Find(root.transform), "declared, read by nothing");
            Layer(root, Reading("Avatar FX", new[] { "LeftEyeX", "RightEyeX", "EyesY", "JawOpenSuck" }));
            var setup = FaceTrackingSetups.Find(root.transform).Single();
            Assert.AreEqual(root, setup.Object);
            Assert.AreEqual(descriptor, setup.By);
            Assert.AreEqual(4, setup.Values.Count);
        }

        [Test]
        public void OneTemplatesPartsCountOnceAsTheOutermost()
        {
            var root = Avatar();
            var face = Bringing(root, "VF_UE_VRCFT", Unified, Reading("UE FX", Unified));
            Bringing(face, "VF_EyeRotation", Unified.Take(3), Reading("Eye Rotation", Unified.Take(3)));
            var setup = FaceTrackingSetups.Find(root.transform).Single();
            Assert.AreEqual(face, setup.Object);
            CollectionAssert.AreEquivalent(new[] { "UE FX", "Eye Rotation" }, setup.Controllers.Select(c => c.name));
        }

        [Test]
        public void NativeFaceTrackingIsASetupAndAnAvatarUnderTheAvatarIsNotPartOfIt()
        {
            var root = Avatar();
            using (var serialized = new SerializedObject(root.GetComponent<VRCAvatarDescriptor>()))
            {
                var on = serialized.FindProperty("enableFaceTracking");
                if (on == null) Assert.Ignore("This VRChat SDK has no native face tracking.");
                on.boolValue = true;
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }
            Assert.IsTrue(FaceTrackingSetups.Find(root.transform).Single().Native);

            var other = Avatar();
            var inner = new GameObject("Inner avatar"); inner.transform.SetParent(other.transform, false);
            inner.AddComponent<VRCAvatarDescriptor>();
            Bringing(inner, "Inner FT", Unified, Reading("Inner FX", Unified));
            Assert.IsEmpty(FaceTrackingSetups.Find(other.transform));
            Assert.AreEqual(1, FaceTrackingSetups.Find(inner.transform).Count, "it is the inner avatar's");
        }

        // ---- Fixtures ---------------------------------------------------------------------------------------------

        private GameObject Avatar()
        {
            var root = new GameObject("Avatar"); owned.Add(root);
            var descriptor = root.AddComponent<VRCAvatarDescriptor>();
            descriptor.customizeAnimationLayers = true;
            descriptor.baseAnimationLayers = new[] { new VRCAvatarDescriptor.CustomAnimLayer { type = VRCAvatarDescriptor.AnimLayerType.FX, isDefault = true } };
            return root;
        }

        private static void Layer(GameObject root, RuntimeAnimatorController controller)
        {
            var descriptor = root.GetComponent<VRCAvatarDescriptor>();
            descriptor.baseAnimationLayers[0].isDefault = false;
            descriptor.baseAnimationLayers[0].animatorController = controller;
        }

        // A controller whose Direct blend tree reads each parameter, moving <paramref name="shapes"/> face shapes in all.
        private AnimatorController Reading(string name, IEnumerable<string> parameters, int shapes = 0)
        {
            var controller = AnimatorController.CreateAnimatorControllerAtPath(folder + "/" + name + ".controller");
            var tree = new BlendTree { name = "Face", blendType = BlendTreeType.Direct }; owned.Add(tree);
            var list = parameters.ToList();
            for (int i = 0; i < list.Count; i++)
            {
                controller.AddParameter(list[i], AnimatorControllerParameterType.Float);
                var clip = new AnimationClip { name = list[i] }; owned.Add(clip);
                for (int s = i; s < Math.Max(shapes, list.Count); s += list.Count)
                    AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve("Body", typeof(SkinnedMeshRenderer), "blendShape.Shape" + s), AnimationCurve.Constant(0, 1, 100));
                tree.AddChild(clip);
                var children = tree.children;
                children[i].directBlendParameter = list[i];
                tree.children = children;
            }
            controller.layers[0].stateMachine.AddState("Face").motion = tree;
            return controller;
        }

        private AnimatorOverrideController Override(string name, AnimatorController controller)
        {
            var overrides = new AnimatorOverrideController(controller) { name = name };
            AssetDatabase.CreateAsset(overrides, folder + "/" + name + ".overrideController");
            return overrides;
        }

        private static void AllNonsyncedAreGlobal(GameObject host)
        {
            using (var serialized = new SerializedObject(host.GetComponent(VrcFury.Component)))
            {
                var all = serialized.FindProperty("content.allNonsyncedAreGlobal");
                if (all == null) Assert.Ignore("This VRCFury has no “all non-synced are global”.");
                all.boolValue = true;
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private VRCExpressionParameters Parameters(string name, IEnumerable<string> names)
        {
            var asset = ScriptableObject.CreateInstance<VRCExpressionParameters>();
            asset.parameters = names.Select(n => new VRCExpressionParameters.Parameter { name = n, valueType = VRCExpressionParameters.ValueType.Float, networkSynced = true }).ToArray();
            AssetDatabase.CreateAsset(asset, folder + "/" + name + ".asset");
            return asset;
        }

        // A VRCFury Full Controller on a new object under <paramref name="parent"/>, declaring <paramref name="declared"/>
        // (kept global unless said otherwise) and merging <paramref name="controller"/>.
        private GameObject Bringing(GameObject parent, string name, IEnumerable<string> declared, RuntimeAnimatorController controller, bool global = true)
        {
            var host = new GameObject(name); host.transform.SetParent(parent.transform, false);
            FullController(host, declared, controller, global);
            return host;
        }

        private void FullController(GameObject host, IEnumerable<string> declared, RuntimeAnimatorController controller, bool global)
        {
            var api = VrcFury.Find("com.vrcfury.api.FuryComponents");
            if (!VrcFury.Installed || api == null) Assert.Ignore("VRCFury is not installed.");
            var full = api.GetMethod("CreateFullController").Invoke(null, new object[] { host });
            full.GetType().GetMethod("AddController").Invoke(full, new object[] { controller, VRCAvatarDescriptor.AnimLayerType.FX });
            full.GetType().GetMethod("AddParams").Invoke(full, new object[] { Parameters(host.name + " Params " + Guid.NewGuid().ToString("N").Substring(0, 6), declared) });
            if (global) full.GetType().GetMethod("AddGlobalParam").Invoke(full, new object[] { "*" });
        }
    }
}
