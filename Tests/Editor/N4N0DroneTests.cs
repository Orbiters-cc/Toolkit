using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Orbiters.Toolkit.Editor.Tests;
using Orbiters.Toolkit.Editor.VRChat;
using Orbiters.Toolkit.Editor.VRChat.Attachments;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using UnityEngine.SceneManagement;
using VRC.Dynamics;
using VRC.SDK3.Avatars.Components;
using VRC.SDK3.Avatars.ScriptableObjects;
using VRC.SDK3.Dynamics.Constraint.Components;
using VRC.SDK3.Dynamics.Contact.Components;
using VRC.SDK3.Dynamics.PhysBone.Components;
using Object = UnityEngine.Object;

// N4N0's drone (the floating N4N0, its panel and its menu) is a choice of its wearer: off unless they turn it on, and off is
// not there, in the avatar built for PC and for phones. Everything else, the hand player's light first, works the same without.
public class N4N0DroneTests
{
    private const string Option = "Floating N4N0 and its menu";

    private TestUndoSandbox sandbox;
    private string folder;
    private Scene scene;
    private PlayableGraph graph;
    private AnimatorControllerPlayable playable;
    private ConstraintSolver solver;
    private readonly List<Object> owned = new List<Object>();

    [OneTimeSetUp]
    public void MakeShared()
    {
        if (VrcFury.Writer == null) Assert.Ignore("Requires the VRCFury integration.");
        SharedN4N0.MakeBeforeTests((8, 72));
        SharedN4N0.Prefab(drone: false);
    }

    [SetUp]
    public void SetUp()
    {
        sandbox = TestUndoSandbox.Begin();
        folder = "Assets/__OrbitersN4N0DroneTest-" + Guid.NewGuid().ToString("N");
        scene = EditorSceneManager.NewPreviewScene();
    }

    [TearDown]
    public void TearDown()
    {
        solver?.Release();
        solver = null;
        if (graph.IsValid()) graph.Destroy();
        foreach (var o in owned) if (o != null) Object.DestroyImmediate(o);
        owned.Clear();
        EditorSceneManager.ClosePreviewScene(scene);
        AssetDatabase.DeleteAsset(folder);
        sandbox.End();
        SharedN4N0.CheckUnchanged();
    }

    // ---- The hand player's light ----

    // The room is lit by the video, as much and from the same place, whether the drone is there, hidden, or left out.
    [Test]
    public void TheHandPlayerLightsItsSurroundingsTheSameWithAndWithoutTheDrone()
    {
        var seen = new List<(string which, Vector3 at, float range, float intensity, Color colour, Vector3 glowAt, Vector3 glowSize)>();
        foreach (var (which, drone, visible) in new[] { ("shown", true, true), ("hidden", true, false), ("left out", false, false) })
        {
            var built = Play(drone, visible);
            playable.SetBool(N4N0Installer.PlayerOpen, true);
            playable.SetFloat(N4N0Installer.PlayerRgb[0], .8f);
            Step(80);
            var light = built.GetComponentsInChildren<Light>(true).Single();
            Assert.IsTrue(light.isActiveAndEnabled, "The drone " + which + ": the video lights the room");
            var glow = light.GetComponentInChildren<MeshRenderer>(true);
            Assert.IsTrue(glow.enabled && glow.gameObject.activeInHierarchy, "The drone " + which + ": and what stands close to it");
            seen.Add((which, light.transform.position, light.range, light.intensity, light.color, glow.transform.position, glow.transform.lossyScale));
            Vector3 End(string name) => built.transform.Find(N4N0Installer.PlayerRoot + "/" + name).position;
            Assert.Less(Vector3.Distance(light.transform.position, (End(HandScreenInstaller.Frame) + End(HandScreenInstaller.Far)) / 2), .07f, "The drone " + which + ": in front of the picture's middle");

            // Closed: dark again.
            playable.SetBool(N4N0Installer.PlayerOpen, false);
            Step(60);
            Assert.IsFalse(light.isActiveAndEnabled, "The drone " + which + ": nothing lit once it is closed");
            Stop();
        }
        var first = seen[0];
        Assert.AreEqual(.8f, first.colour.linear.r, .03f);
        foreach (var other in seen.Skip(1))
        {
            Assert.Less(Vector3.Distance(first.at, other.at), 1e-3f, other.which + ": the same place");
            Assert.AreEqual((first.range, first.intensity), (other.range, other.intensity), other.which);
            Assert.Less(Vector3.Distance((Vector4)first.colour, (Vector4)other.colour), 1e-3f, other.which + ": the same colour");
            Assert.Less(Vector3.Distance(first.glowAt, other.glowAt) + Vector3.Distance(first.glowSize, other.glowSize), 1e-3f, other.which + ": the same glow");
        }
    }

    // What people around see comes through the text channel: the colour in the player's memory, read from the late values.
    [TestCase(true)]
    [TestCase(false)]
    public void EveryoneElseSeesTheVideosColourToo(bool drone)
    {
        var built = Play(drone, visible: false);
        playable.SetBool("IsLocal", false);
        playable.SetBool(N4N0Installer.PlayerOpen, true);
        Step(4);
        // Red 0, green full, blue 9 of 15, the picture's size code 2.
        int[] bytes = { 5, 0, 42, 31, 7 | (9 << 3), 127, 0, 0 };
        for (int i = 0; i < bytes.Length; i++) playable.SetFloat(N4N0Installer.TextSync(i), bytes[i] / 127f);
        Step(3);
        playable.SetInteger(N4N0Installer.TextPointer, N4N0Installer.PlayerPointers(8).first);
        Step(200);
        var light = built.GetComponentsInChildren<Light>(true).Single();
        Assert.IsTrue(light.isActiveAndEnabled);
        Assert.AreEqual(1, light.color.linear.g, .03f);
        Assert.AreEqual(.6f, light.color.linear.b, .03f);
        Assert.AreEqual(5, playable.GetFloat(N4N0Installer.PlayerFlags), .01f, "its size and what it shows");
    }

    // The Light option's own light: beside the head without the drone, in N4N0's place; on N4N0 with it; and Stay there holds it.
    [TestCase(true, true)]
    [TestCase(true, false)]
    [TestCase(false, false)]
    public void TheLightIsBesideTheHeadAndStaysWhereItIsLeft(bool drone, bool visible)
    {
        var built = Play(drone, visible);
        var avatar = built.transform.parent;
        playable.SetBool(N4N0Installer.Light, true);
        Step(30);
        var light = built.GetComponentsInChildren<Light>(true).Single();
        Assert.IsTrue(light.isActiveAndEnabled);
        float size = 1.4f / N4N0Installer.ReferenceEyes;
        Assert.AreEqual(N4N0Installer.LightRange * size, light.range, .01f);
        var eyes = avatar.TransformPoint(avatar.GetComponent<VRCAvatarDescriptor>().ViewPosition);
        Assert.Less(Vector3.Distance(eyes + N4N0Installer.N4N0FromEyes * size, light.transform.position), .02f, "Beside the head, where N4N0 floats");

        avatar.position += Vector3.forward * 2;
        Step(5);
        Assert.Less(Vector3.Distance(eyes + N4N0Installer.N4N0FromEyes * size + Vector3.forward * 2, light.transform.position), .02f, "It comes along");
        playable.SetBool(N4N0Installer.LightStay, true);
        Step(5);
        var there = light.transform.position;
        avatar.position += Vector3.forward * 2;
        Step(5);
        Assert.Less(Vector3.Distance(there, light.transform.position), .02f, "Stay there");
        playable.SetBool(N4N0Installer.LightStay, false);
        Step(5);
        Assert.Less(Vector3.Distance(there + Vector3.forward * 2, light.transform.position), .02f, "Following again");
    }

    // ---- Off: not there ----

    [TestCase(false, false)]
    [TestCase(true, false)]
    [TestCase(true, true)]
    public void OffNothingOfTheDroneIsInThePcBuild(bool light, bool withoutAnchor)
    {
        var (avatar, n4n0) = Placed(SharedN4N0.Prefab(drone: false));
        if (light) N4N0Installer.SetOptions(n4n0, 8, true, light: true);
        if (withoutAnchor) N4N0Installer.RemoveWorldAnchor(n4n0);
        var copy = Built(avatar, mobile: false);
        var built = N4N0Installer.FindAll(copy).Single();
        foreach (var path in N4N0Installer.DroneObjects) Assert.IsNull(built.Find(path), path);
        Assert.IsEmpty(built.GetComponentsInChildren<Transform>(true).Where(t => t.CompareTag("EditorOnly")), "Nothing left to leave out");
        Assert.AreEqual(!withoutAnchor, N4N0Installer.HasWorldAnchor(built));
        Assert.AreEqual(light, N4N0Installer.HasLight(built));
        Assert.IsTrue(N4N0Installer.HasPlayer(built) && N4N0Installer.HasCapture(built) && N4N0Installer.PropHitReceiver(built) != null, "The rest of N4N0 is whole");

        // Contacts, PhysBones, renderers, cameras: the hand player's, the world anchor's, the prop receiver's and the capture part's.
        var allowed = new[] { "N4N0/Player/", "N4N0/World/", N4N0Installer.PropHit };
        var receivers = built.GetComponentsInChildren<VRCContactReceiver>(true).Select(r => r.parameter).ToList();
        Assert.IsEmpty(receivers.Where(p => !allowed.Any(a => p.StartsWith(a, StringComparison.Ordinal))));
        Assert.AreEqual(withoutAnchor ? 0 : 2, built.GetComponentsInChildren<VRCContactSender>(true).Length, "the world anchor's two points");
        var player = built.Find(N4N0Installer.PlayerRoot);
        Assert.IsTrue(built.GetComponentsInChildren<VRCPhysBone>(true).All(b => b.transform.IsChildOf(player)));
        var capture = built.Find(N4N0Installer.Capture);
        Assert.IsTrue(built.GetComponentsInChildren<Camera>(true).All(c => c.transform.IsChildOf(capture)));
        Assert.IsTrue(built.GetComponentsInChildren<Renderer>(true).All(r => r.transform.IsChildOf(player) || r.transform.IsChildOf(capture) || light && r.transform.IsChildOf(built.Find(N4N0Installer.LightObject))));
        foreach (var constraint in built.GetComponentsInChildren<VRCConstraintBase>(true))
        {
            var placed = n4n0.Find(AnimationUtility.CalculateTransformPath(constraint.transform, built)).GetComponents(constraint.GetType()).Cast<VRCConstraintBase>().First();
            for (int i = 0; i < placed.Sources.Count; i++)
                Assert.AreEqual(placed.Sources[i].SourceTransform != null, constraint.Sources[i].SourceTransform != null, constraint.name + " still has what it follows");
        }

        CheckWithoutDrone(built, light);
    }

    // Its files: no parameter, layer or menu entry of the drone, its bits given back, and nothing that points at what is gone.
    private static void CheckWithoutDrone(Transform built, bool light)
    {
        var full = built.GetComponents(VrcFury.Component).Single();
        var parameters = Entries<VRCExpressionParameters>(full, "prms", "parameters").Single();
        var controller = Entries<AnimatorController>(full, "controllers", "controller").Single();
        var gone = new[]
        {
            N4N0Installer.Visible, N4N0Installer.State, N4N0Installer.Touch, N4N0Installer.TextVisible, N4N0Installer.Menu, N4N0Installer.CallMenu, N4N0Installer.CallPick,
            N4N0Installer.Drone, "N4N0/Screen/", "N4N0/Card/", "N4N0/Mirror/", "N4N0/Picture/", "N4N0/Mobile/", "N4N0/Anger", "N4N0/Text/Cell", "N4N0/Text/Block", "N4N0/Text/Value",
        };
        bool Of(string name) => gone.Any(g => name == g || g.EndsWith("/", StringComparison.Ordinal) && name.StartsWith(g, StringComparison.Ordinal)) || name.StartsWith(N4N0Installer.State + "Bit", StringComparison.Ordinal);
        Assert.IsEmpty(parameters.parameters.Select(p => p.name).Where(Of), "Expression parameters");
        Assert.IsEmpty(controller.parameters.Select(p => p.name).Where(Of), "Animator parameters");
        Assert.AreEqual(N4N0Installer.Bits(8) + (light ? N4N0Installer.LightBits : 0), parameters.CalcTotalCost());
        Assert.AreEqual(76 + (light ? 13 : 0), parameters.CalcTotalCost(), "11 bits fewer than with the drone");
        var names = Enumerable.Range(0, new SerializedObject(full).FindProperty("content.globalParams").arraySize)
            .Select(i => new SerializedObject(full).FindProperty("content.globalParams").GetArrayElementAtIndex(i).stringValue).ToList();
        CollectionAssert.AreEquivalent(parameters.parameters.Select(p => p.name), names);

        var layers = controller.layers.Select(l => l.name).ToList();
        Assert.IsEmpty(layers.Where(l => l.StartsWith("Screen", StringComparison.Ordinal) || l.StartsWith("Card", StringComparison.Ordinal) || l.StartsWith("Mirror", StringComparison.Ordinal) || l.StartsWith("Picture", StringComparison.Ordinal) ||
            new[] { "Base Layer", "State", "Colour", "Facing", "Text visible", "Text block", "Gaze dot", "Capture hide" }.Contains(l)), "Layers");
        Assert.IsTrue(controller.layers.All(l => l.stateMachine.states.Length > 0), "No empty layer");
        // Every curve finds its object, and every parameter the animator reads or drives exists.
        var known = controller.parameters.Select(p => p.name).ToList();
        foreach (var clip in controller.animationClips.Distinct())
        foreach (var binding in AnimationUtility.GetCurveBindings(clip))
        {
            if (binding.type == typeof(Animator)) CollectionAssert.Contains(known, binding.propertyName, clip.name);
            // The anchor's layer is in every N4N0's controller, its objects not (AddWorldAnchor).
            else if (binding.path != N4N0Installer.WorldAnchor && binding.path != N4N0Installer.ContactRoom) Assert.IsNotNull(built.Find(binding.path), clip.name + ": " + binding.path);
        }
        foreach (var layer in controller.layers)
        {
            var transitions = layer.stateMachine.anyStateTransitions.Concat(layer.stateMachine.states.SelectMany(s => s.state.transitions));
            CollectionAssert.IsSubsetOf(transitions.SelectMany(t => t.conditions).Select(c => c.parameter).Distinct(), known, layer.name);
            foreach (var state in layer.stateMachine.states)
            {
                CollectionAssert.IsSubsetOf(Read(state.state.motion).Distinct(), known, layer.name);
                CollectionAssert.IsSubsetOf(state.state.behaviours.OfType<VRCAvatarParameterDriver>().SelectMany(d => d.parameters).Select(p => p.name), known, layer.name);
            }
        }

        var menu = Entries<VRCExpressionsMenu>(full, "menus", "menu").Single().controls.Single().subMenu;
        Assert.LessOrEqual(menu.controls.Count, VRCExpressionsMenu.MAX_CONTROLS);
        var controls = All(menu).ToList();
        CollectionAssert.IsSubsetOf(new[] { "Talk", "3D picture of people", "3D picture of the world", "Call", "Call / Answer", "Hang up", "Record", "Hand player" }, controls.Select(c => c.name).ToList());
        Assert.IsEmpty(controls.Where(c => new[] { "Show N4N0", "Menu", "Stay here", "Contacts", "Choose" }.Contains(c.name)));
        var used = controls.SelectMany(c => new[] { c.parameter?.name }.Concat((c.subParameters ?? new VRCExpressionsMenu.Control.Parameter[0]).Select(p => p.name))).Where(n => !string.IsNullOrEmpty(n));
        CollectionAssert.IsSubsetOf(used.Distinct(), parameters.parameters.Select(p => p.name).ToList(), "Every entry sets a parameter the avatar has");
    }

    private static IEnumerable<string> Read(Motion motion)
    {
        if (!(motion is BlendTree tree)) yield break;
        if (tree.blendType != BlendTreeType.Direct) yield return tree.blendParameter;
        foreach (var child in tree.children)
        {
            if (tree.blendType == BlendTreeType.Direct) yield return child.directBlendParameter;
            foreach (var name in Read(child.motion)) yield return name;
        }
    }

    private static IEnumerable<VRCExpressionsMenu.Control> All(VRCExpressionsMenu menu) =>
        menu.controls.SelectMany(c => c.subMenu != null ? new[] { c }.Concat(All(c.subMenu)) : new[] { c });

    // Phones: the floating N4N0 is all they show of N4N0; without it, only what other players' props reach.
    [Test]
    public void OffNothingOfTheDroneIsInAPhonesBuild()
    {
        var (avatar, n4n0) = Placed(SharedN4N0.Prefab(drone: false));
        N4N0Installer.SetOptions(n4n0, 8, false, light: true);
        var pc = Built(avatar, mobile: false).transform.Find(n4n0.name);
        var phone = Built(avatar, mobile: true).transform.Find(n4n0.name);
        Assert.AreEqual(1, phone.childCount);
        Assert.IsNotNull(N4N0Installer.PropHitReceiver(phone));
        var full = phone.GetComponents(VrcFury.Component).Single();
        var controller = Entries<AnimatorController>(full, "controllers", "controller").Single();
        CollectionAssert.AreEqual(new[] { N4N0Installer.PropHit }, controller.parameters.Select(p => p.name));
        // The same parameters in the same order on both platforms, which VRChat matches by their place.
        CollectionAssert.AreEqual(Entries<VRCExpressionParameters>(pc.GetComponents(VrcFury.Component).Single(), "prms", "parameters"), Entries<VRCExpressionParameters>(full, "prms", "parameters"));
    }

    // What later build steps look for by N4N0: they still find it, and its marks and hide-self reach the capture kit.
    [Test]
    public void ABuildWithoutTheDroneIsStillFoundAndReplacesHandScreen()
    {
        var (avatar, n4n0) = Placed(SharedN4N0.Prefab(drone: false));
        var copy = Built(avatar, mobile: false);
        Assert.AreEqual(n4n0.name, N4N0Installer.FindAll(copy).Single().name);
        System.IO.Directory.CreateDirectory(folder);
        AssetDatabase.ImportAsset(folder);
        Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(HandScreenInstaller.CreatePrefab(folder)), copy.transform);
        Assert.AreEqual(1, N4N0Installer.DropHandScreens(copy), "The hand player replaces Hand screen");
        Assert.IsFalse(N4N0Installer.HideSelfRenderers(copy).Any(r => r.transform.IsChildOf(N4N0Installer.FindAll(copy).Single().Find(N4N0Installer.Capture))), "Recording without the wearer keeps the kit");
    }

    // ---- The switch ----

    [Test]
    public void ANewN4N0HasNoDroneUntilItsWearerTurnsItOn()
    {
        var (avatar, n4n0) = Placed(SharedN4N0.Prefab(drone: false));
        var now = Options(n4n0);
        Assert.AreEqual(Option, now[0].Label, "The first setting on N4N0's card");
        Assert.AreEqual((true, 0), (now[0].IsToggle, now[0].Current), "Off by default");
        CollectionAssert.AreEqual(new[] { Option, "Text slots", "Add walk boost in menu", "World anchor", "Light" }, now.Select(o => o.Label).ToArray(), "No setting of what is not there");
        Assert.IsFalse(n4n0.Find(N4N0Installer.StayFrame).gameObject.activeInHierarchy, "Not in the scene either");
        // The parts N4N0's menu and body are made of are no part of the avatar's rank: the SDK leaves EditorOnly objects out.
        Assert.IsTrue(N4N0Installer.DroneObjects.All(p => n4n0.Find(p).CompareTag("EditorOnly")));

        now[0].Choose(1);
        Assert.IsTrue(N4N0Installer.HasDrone(n4n0));
        CollectionAssert.AreEqual(new[] { Option, "Text slots", "Add walk boost in menu", "Replace Orbiters overlay", "Thumbnail size", "World anchor", "Light" }, Options(n4n0).Select(o => o.Label).ToArray());
        Assert.AreEqual(1, Options(n4n0)[0].Current);
        Assert.IsTrue(n4n0.Find(N4N0Installer.StayFrame).gameObject.activeInHierarchy);
        Assert.IsFalse(n4n0.GetComponentsInChildren<Transform>(true).Any(t => t.CompareTag("EditorOnly")));
        var with = Built(avatar, mobile: false).transform.Find(n4n0.name);
        foreach (var path in N4N0Installer.DroneObjects.Where(p => p != N4N0Installer.Mobile)) Assert.IsNotNull(with.Find(path), path);
        Assert.AreEqual(N4N0Installer.Bits(8) + N4N0Installer.DroneBits, Entries<VRCExpressionParameters>(with.GetComponents(VrcFury.Component).Single(), "prms", "parameters").Single().CalcTotalCost());

        // Its other settings change nothing of it, and off again is as before.
        Options(n4n0).Single(o => o.Label == "Light").Choose(1);
        Assert.IsTrue(N4N0Installer.HasDrone(n4n0) && N4N0Installer.HasLight(n4n0));
        Options(n4n0)[0].Choose(0);
        Assert.IsFalse(N4N0Installer.HasDrone(n4n0));
        Assert.IsTrue(N4N0Installer.HasLight(n4n0), "The light stays");
        CheckWithoutDrone(N4N0Installer.FindAll(Built(avatar, mobile: false)).Single(), light: true);
    }

    // ---- From before the option ----

    // An avatar set up when every N4N0 had the drone: it uploads without, and its light with it, before its N4N0 is updated too.
    [TestCase(false)]
    [TestCase(true)]
    public void AnN4N0FromBeforeTheOptionUploadsWithoutTheDrone(bool light)
    {
        var (avatar, n4n0) = Placed(Older(light));
        Assert.AreEqual(0, Options(n4n0)[0].Current, "Off: nobody chose it");
        var copy = Built(avatar, mobile: false);
        var built = N4N0Installer.FindAll(copy).Single();
        foreach (var path in N4N0Installer.DroneObjects) Assert.IsNull(built.Find(path), path);
        CheckWithoutDrone(built, light);
        Assert.AreEqual(light, built.Find(N4N0Installer.LightObject) != null);
        Assert.IsNotNull(n4n0.Find(N4N0Installer.Body), "The scene keeps its N4N0 as it was");
        Assert.IsTrue(N4N0Installer.FindAll(Built(avatar, mobile: true)).Count() == 0);
    }

    // My Avatar's update puts the new N4N0 in place of the old one with its settings: the drone goes unless it was chosen.
    [Test]
    public void AnUpdateTurnsTheDroneOffUnlessItWasChosen()
    {
        var (_, old) = Placed(Older(light: true));
        var (_, update) = Placed(SharedN4N0.Prefab(drone: false));
        AttachmentHooks.CarryOptions(old.gameObject, update.gameObject);
        Assert.IsFalse(N4N0Installer.HasDrone(update));
        Assert.IsTrue(N4N0Installer.HasLight(update), "Its other settings are kept");

        var (_, chosen) = Placed(SharedN4N0.Prefab(drone: false));
        N4N0Installer.SetOptions(chosen, 8, true, true, 128, drone: true);
        var (_, next) = Placed(SharedN4N0.Prefab(drone: false));
        AttachmentHooks.CarryOptions(chosen.gameObject, next.gameObject);
        Assert.IsTrue(N4N0Installer.HasDrone(next), "Chosen, it stays through an update");
        Assert.AreEqual((8, true, true, 128, false), N4N0Installer.OptionsOf(next), "with its menu's settings");
    }

    // An N4N0 as Toolkit 0.5.33 made it: the drone without the option's mark, and the light under the floating N4N0.
    private string Older(bool light)
    {
        string path = N4N0Installer.CreatePrefab(folder, drone: true);
        if (light)
        {
            var with = PrefabUtility.LoadPrefabContents(path);
            N4N0Installer.SetOptions(with.transform, 8, false, light: true);
            var lamp = with.transform.Find(N4N0Installer.LightObject);
            lamp.SetParent(with.transform.Find(N4N0Installer.Hop), false);
            Object.DestroyImmediate(with.transform.Find(N4N0Installer.LightPlace).gameObject);
            var full = new SerializedObject(with.GetComponents(VrcFury.Component).Single());
            string own = folder + "/With the light.asset";
            var parameters = Object.Instantiate(Entries<VRCExpressionParameters>(full.targetObject as Component, "prms", "parameters")[0]);
            Unmark(parameters);
            AssetDatabase.CreateAsset(parameters, own);
            VrcFury.Reference(full.FindProperty("content.prms").GetArrayElementAtIndex(0).FindPropertyRelative("parameters"), parameters);
            full.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.SaveAsPrefabAsset(with, path);
            PrefabUtility.UnloadPrefabContents(with);
        }
        else
        {
            var parameters = AssetDatabase.LoadAssetAtPath<VRCExpressionParameters>(folder + "/Parameters.asset");
            Unmark(parameters);
            EditorUtility.SetDirty(parameters);
        }
        AssetDatabase.SaveAssets();
        Assert.IsTrue(N4N0Installer.HasLight(AssetDatabase.LoadAssetAtPath<GameObject>(path).transform) == light);
        return path;
    }

    private static void Unmark(VRCExpressionParameters parameters) => parameters.parameters = parameters.parameters.Where(p => p.name != N4N0Installer.Drone).ToArray();

    // ---- Helpers ----

    private static IReadOnlyList<AttachmentOption> Options(Transform n4n0) => AttachmentHooks.Options(n4n0.gameObject);

    private static List<T> Entries<T>(Component fullController, string list, string field) where T : Object
    {
        var entries = new SerializedObject(fullController).FindProperty("content." + list);
        return Enumerable.Range(0, entries.arraySize).Select(i => entries.GetArrayElementAtIndex(i).FindPropertyRelative(field + ".objRef").objectReferenceValue as T).ToList();
    }

    private (Transform avatar, Transform n4n0) Placed(string prefab)
    {
        var avatar = Humanoid(1.4f);
        var n4n0 = ((GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(prefab), avatar)).transform;
        AttachmentHooks.Prepare(n4n0.gameObject, avatar);
        return (avatar, n4n0);
    }

    // What the SDK builds: a plain copy of the avatar, N4N0's build step run on it.
    private GameObject Built(Transform avatar, bool mobile)
    {
        var holder = new GameObject("Build copies");
        SceneManager.MoveGameObjectToScene(holder, scene);
        var copy = Object.Instantiate(avatar.gameObject, holder.transform);
        copy.name = avatar.name;
        N4N0Installer.KeepPlatformPart(copy, mobile);
        return copy;
    }

    // The avatar as built for PC, with the light, its N4N0's controller playing and its constraints solved.
    private GameObject Play(bool drone, bool visible)
    {
        var (avatar, n4n0) = Placed(SharedN4N0.Prefab(drone: false));
        N4N0Installer.SetOptions(n4n0, 8, false, light: true, drone: drone);
        var built = N4N0Installer.FindAll(Built(avatar, mobile: false)).Single().gameObject;
        Object.DestroyImmediate(avatar.gameObject);
        graph = PlayableGraph.Create("N4N0 drone test");
        playable = AnimatorControllerPlayable.Create(graph, Entries<AnimatorController>(built.GetComponents(VrcFury.Component).Single(), "controllers", "controller").Single());
        AnimationPlayableOutput.Create(graph, "N4N0", built.AddComponent<Animator>()).SetSourcePlayable(playable);
        graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
        graph.Play();
        playable.SetBool("IsLocal", true);
        if (drone) playable.SetBool(N4N0Installer.Visible, visible);
        solver = new ConstraintSolver();
        solver.Track(built);
        return built;
    }

    private void Stop()
    {
        solver.Release();
        solver = null;
        graph.Destroy();
    }

    private void Step(int updates)
    {
        for (int i = 0; i < updates; i++) { graph.Evaluate(.02f); solver.Solve(); }
    }

    private Transform Humanoid(float eyes)
    {
        var root = new GameObject("Drone test avatar");
        SceneManager.MoveGameObjectToScene(root, scene);
        float k = eyes / 1.6f;
        var bones = new Dictionary<string, Transform>();
        void Add(string name, string parent, float x, float y, float z = 0)
        {
            var bone = new GameObject(name).transform;
            bone.SetParent(parent == null ? root.transform : bones[parent], false);
            bone.localPosition = new Vector3(x, y, z) * k;
            bones[name] = bone;
        }
        Add("Hips", null, 0, 1); Add("Spine", "Hips", 0, .1f); Add("Chest", "Spine", 0, .15f); Add("Neck", "Chest", 0, .2f); Add("Head", "Neck", 0, .07f);
        foreach (var (side, x) in new[] { ("Left", -1), ("Right", 1) })
        {
            Add(side + "UpperArm", "Chest", .15f * x, .15f); Add(side + "LowerArm", side + "UpperArm", .25f * x, 0); Add(side + "Hand", side + "LowerArm", .25f * x, 0);
            Add(side + " Index Proximal", side + "Hand", .08f * x, 0, .02f); Add(side + " Index Intermediate", side + " Index Proximal", .03f * x, 0); Add(side + " Index Distal", side + " Index Intermediate", .02f * x, 0);
            Add(side + "UpperLeg", "Hips", .1f * x, -.05f); Add(side + "LowerLeg", side + "UpperLeg", 0, -.45f); Add(side + "Foot", side + "LowerLeg", 0, -.45f);
        }
        var description = new HumanDescription
        {
            human = bones.Keys.Select(n => new HumanBone { humanName = n, boneName = n, limit = new HumanLimit { useDefaultValues = true } }).ToArray(),
            skeleton = root.GetComponentsInChildren<Transform>().Select(t => new SkeletonBone { name = t.name, position = t.localPosition, rotation = t.localRotation, scale = t.localScale }).ToArray(),
            upperArmTwist = .5f, lowerArmTwist = .5f, upperLegTwist = .5f, lowerLegTwist = .5f, armStretch = .05f, legStretch = .05f,
        };
        var human = AvatarBuilder.BuildHumanAvatar(root, description);
        owned.Add(human);
        Assert.IsTrue(human.isValid && human.isHuman);
        root.AddComponent<Animator>().avatar = human;
        root.AddComponent<VRCAvatarDescriptor>().ViewPosition = new Vector3(0, eyes, .07f * k);
        return root.transform;
    }
}
