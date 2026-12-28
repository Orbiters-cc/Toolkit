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
using VRC.SDK3.Avatars.Components;
using VRC.SDK3.Avatars.ScriptableObjects;
using Object = UnityEngine.Object;

// The hand player's designs: their catalogue and meshes, Dune Light on a new N4N0, the choice on its card (only the chosen
// ones on the avatar), and Change design in VRChat (N4N0/Player/NextDesign, the fewest synced bits).
public class N4N0DesignTests
{
    private TestUndoSandbox sandbox;
    private string madeIn;
    private Scene scene;
    private PlayableGraph graph;
    private AnimatorControllerPlayable playable;
    private AnimatorController controller;
    private int[] current;

    [OneTimeSetUp] public void MakeShared() => SharedN4N0.MakeBeforeTests((4, 72));

    [SetUp]
    public void SetUp()
    {
        sandbox = TestUndoSandbox.Begin();
        scene = EditorSceneManager.NewPreviewScene();
    }

    [TearDown]
    public void TearDown()
    {
        if (graph.IsValid()) graph.Destroy();
        EditorSceneManager.ClosePreviewScene(scene);
        sandbox.End();
        SharedN4N0.CheckUnchanged();
    }

    private GameObject Placed()
    {
        if (VrcFury.Writer == null) Assert.Ignore("Requires the VRCFury integration.");
        string path = SharedN4N0.Prefab(4, 72);
        madeIn = SharedN4N0.FolderOf(path);
        return (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(path), scene);
    }

    private static List<string> Ids(GameObject n4n0) => N4N0Installer.DesignsOf(n4n0.transform).Select(d => d.Id).ToList();
    private static Transform Frame(GameObject n4n0) => n4n0.transform.Find(N4N0Installer.PlayerScreen).parent;
    private static List<string> Parts(GameObject n4n0) => Frame(n4n0).Cast<Transform>().Select(t => t.name).Where(n => n.StartsWith("Design ", StringComparison.Ordinal)).ToList();

    // The controller and parameters its Full Controller uses.
    private static (AnimatorController controller, VRCExpressionParameters parameters, VRCExpressionsMenu menu) Files(GameObject n4n0)
    {
        var serialized = new SerializedObject(n4n0.GetComponents(VrcFury.Component).Last(c => new SerializedObject(c).FindProperty("content.prms") != null));
        T Of<T>(string list, string value) where T : Object => (T)serialized.FindProperty("content." + list).GetArrayElementAtIndex(0).FindPropertyRelative(value + ".objRef").objectReferenceValue;
        return (Of<AnimatorController>("controllers", "controller"), Of<VRCExpressionParameters>("prms", "parameters"), Of<VRCExpressionsMenu>("menus", "menu"));
    }

    [Test]
    public void EveryDesignIsWholeAndLeavesThePictureClear()
    {
        Assert.AreEqual(24, N4N0Installer.Designs.Count);
        Assert.AreEqual(N4N0Installer.DefaultDesign, N4N0Installer.Designs[0].Id, "Dune Light first");
        Assert.AreEqual(24, N4N0Installer.Designs.Select(d => d.Id).Distinct().Count());
        foreach (var design in N4N0Installer.Designs)
        {
            var mesh = N4N0Installer.DesignMesh(design, Enumerable.Repeat(Matrix4x4.identity, 4).ToArray());
            try
            {
                Assert.AreEqual(design.Triangles, mesh.triangles.Length / 3, design.Id + ": the triangles its card says");
                Assert.LessOrEqual(design.Triangles, 6000, design.Id);
                Assert.That(design.Palette.Count, Is.InRange(1, 4), design.Id + ": colours in its palette");
                Assert.Greater(design.Download, 1000, design.Id + ": its download was measured");
                Assert.IsNotNull(N4N0Installer.DesignPicture(design, false), design.Id); Assert.IsNotNull(N4N0Installer.DesignPicture(design, true), design.Id);
                foreach (var w in mesh.boneWeights) Assert.AreEqual(1, w.weight0 + w.weight1 + w.weight2 + w.weight3, 1e-4f, design.Id);
                foreach (var v in mesh.vertices)
                    if (v.x > .002f && v.x < .598f && Mathf.Abs(v.y) < .3375f / 2 - .002f) Assert.GreaterOrEqual(v.z, -1e-4f, design.Id + ": nothing before the picture");
                // What CONTRACT says of its size.
                Assert.Greater(mesh.bounds.min.x, -.1005f, design.Id); Assert.Less(mesh.bounds.max.x, .7005f, design.Id);
                Assert.Less(Mathf.Max(mesh.bounds.max.y, -mesh.bounds.min.y), .3375f / 2 + .095f, design.Id);
                Assert.Less(mesh.bounds.max.z, .12f, design.Id);
            }
            finally { Object.DestroyImmediate(mesh); }
        }
    }

    [Test]
    public void ANewN4N0HasDuneLightAloneAndNothingToChange()
    {
        var n4n0 = Placed();
        CollectionAssert.AreEqual(new[] { "dune-light" }, Ids(n4n0));
        CollectionAssert.AreEqual(new[] { "Design 0" }, Parts(n4n0));
        Assert.IsFalse(Files(n4n0).parameters.parameters.Any(p => p.name.StartsWith("N4N0/Player/Design", StringComparison.Ordinal) || p.name == N4N0Installer.PlayerNextDesign), "no choice, no parameter");
        Assert.IsFalse(Files(n4n0).controller.layers.Any(l => l.name == "Player design"));
        Assert.AreEqual(1, n4n0.transform.Find(N4N0Installer.PlayerScreen).GetComponent<SkinnedMeshRenderer>().sharedMaterials.Length, "the picture alone: the design is the frame");
        var dependencies = AssetDatabase.GetDependencies(SharedN4N0.Prefab(4, 72), true);
        Assert.AreEqual(1, dependencies.Count(p => p.Contains("/Hand player dune-light")), "in N4N0's own folder");
        Assert.IsFalse(dependencies.Any(p => p.StartsWith("Packages/orbiters.", StringComparison.Ordinal)));
        Assert.IsTrue(Frame(n4n0).Find("Left bar") == null && Frame(n4n0).Find("Far/Right bar") == null, "the plain frame's bars are not there");
    }

    [TestCase(1, 0)] [TestCase(2, 1)] [TestCase(3, 2)] [TestCase(4, 2)] [TestCase(5, 3)] [TestCase(8, 3)] [TestCase(9, 4)] [TestCase(16, 4)] [TestCase(17, 5)] [TestCase(24, 5)]
    public void AChoiceTakesTheFewestBits(int designs, int bits) => Assert.AreEqual(bits, N4N0Installer.DesignBits(designs));

    // Only the chosen ones are on the avatar, in the catalogue's order; two bits for three; back to one, nothing is left; Undo.
    [Test]
    public void OnlyTheChosenDesignsAreOnTheAvatar()
    {
        var n4n0 = Placed();
        int before = Files(n4n0).parameters.CalcTotalCost();
        N4N0Installer.SetDesigns(n4n0.transform, new[] { "paper-fox", "dune-light", "octopus" });
        CollectionAssert.AreEqual(new[] { "dune-light", "octopus", "paper-fox" }, Ids(n4n0));
        CollectionAssert.AreEqual(new[] { "Design 0", "Design 1", "Design 2" }, Parts(n4n0));
        CollectionAssert.AreEqual(new[] { true, false, false }, Parts(n4n0).Select(p => Frame(n4n0).Find(p).gameObject.activeSelf).ToArray());
        var (animator, parameters, menu) = Files(n4n0);
        Assert.AreEqual(before + 2, parameters.CalcTotalCost());
        var bits = parameters.parameters.Where(p => p.name.StartsWith("N4N0/Player/DesignBit", StringComparison.Ordinal)).ToList();
        CollectionAssert.AreEqual(new[] { "N4N0/Player/DesignBit0", "N4N0/Player/DesignBit1" }, bits.Select(p => p.name).ToList());
        Assert.IsTrue(bits.All(p => p.networkSynced && p.saved && p.valueType == VRCExpressionParameters.ValueType.Bool && p.defaultValue == 0));
        var next = parameters.parameters.Single(p => p.name == N4N0Installer.PlayerNextDesign);
        Assert.IsTrue(!next.networkSynced && !next.saved && next.valueType == VRCExpressionParameters.ValueType.Bool);
        var controls = menu.controls.Single().subMenu.controls;
        var change = controls.Concat(controls.Where(c => c.subMenu != null).SelectMany(c => c.subMenu.controls)).Single(c => c.name == "Change design");
        Assert.AreEqual((VRCExpressionsMenu.Control.ControlType.Button, N4N0Installer.PlayerNextDesign), (change.type, change.parameter.name));
        Assert.LessOrEqual(controls.Count, 8);
        // What an upload would carry: the prefab's own Dune Light mesh was put aside for the shared files.
        var carried = EditorUtility.CollectDependencies(new Object[] { n4n0 }).OfType<Mesh>().Select(m => m.name).Where(m => N4N0Installer.Designs.Any(d => m == "Hand player " + d.Id)).Distinct().ToList();
        CollectionAssert.AreEquivalent(new[] { "Hand player dune-light", "Hand player octopus", "Hand player paper-fox" }, carried);

        // Another setting keeps the choice.
        N4N0Installer.SetOptions(n4n0.transform, 4, true);
        CollectionAssert.AreEqual(new[] { "dune-light", "octopus", "paper-fox" }, Ids(n4n0));
        Assert.IsTrue(Files(n4n0).parameters.parameters.Any(p => p.name == N4N0Installer.PlayerNextDesign));

        N4N0Installer.SetDesigns(n4n0.transform, new[] { "octopus" });
        CollectionAssert.AreEqual(new[] { "octopus" }, Ids(n4n0));
        CollectionAssert.AreEqual(new[] { "Design 0" }, Parts(n4n0));
        Assert.IsTrue(Frame(n4n0).Find("Design 0").gameObject.activeSelf);
        Assert.AreEqual(before, Files(n4n0).parameters.CalcTotalCost());
        Assert.IsFalse(Files(n4n0).parameters.parameters.Any(p => p.name == N4N0Installer.PlayerNextDesign));

        Assert.Throws<ArgumentException>(() => N4N0Installer.SetDesigns(n4n0.transform, new string[0]));
        Assert.Throws<ArgumentException>(() => N4N0Installer.SetDesigns(n4n0.transform, new[] { "no such design" }));
        CollectionAssert.AreEqual(new[] { "octopus" }, Ids(n4n0));
    }

    [Test]
    public void UndoTakesAChoiceBackInOneStep()
    {
        var n4n0 = Placed();
        Undo.IncrementCurrentGroup();
        N4N0Installer.SetDesigns(n4n0.transform, new[] { "dune-light", "tape-deck" });
        Assert.AreEqual(2, Parts(n4n0).Count);
        sandbox.PerformUndo();
        CollectionAssert.AreEqual(new[] { "dune-light" }, Ids(n4n0));
        CollectionAssert.AreEqual(new[] { "Design 0" }, Parts(n4n0));
        Assert.IsFalse(Files(n4n0).parameters.parameters.Any(p => p.name == N4N0Installer.PlayerNextDesign));
    }

    // The owner's client: one design on for each pulse, a held one counting once, round to the first. Everyone else's shows
    // what the bits say, a number past the last (saved with more designs) as the first.
    [Test]
    public void APulseShowsTheNextDesignForEveryone()
    {
        var n4n0 = Placed();
        N4N0Installer.SetDesigns(n4n0.transform, new[] { "dune-light", "paper-fox", "octopus" });
        Play(n4n0);
        int Shown() => Parts(n4n0).Select(p => Frame(n4n0).Find(p).gameObject.activeSelf).ToList().IndexOf(true);
        int Lit() => Parts(n4n0).Count(p => Frame(n4n0).Find(p).gameObject.activeSelf);
        int Bits() => (playable.GetBool("N4N0/Player/DesignBit0") ? 1 : 0) + (playable.GetBool("N4N0/Player/DesignBit1") ? 2 : 0);
        playable.SetBool("IsLocal", true);
        Tick(3);
        Assert.AreEqual((0, 1), (Shown(), Lit()));
        foreach (int expected in new[] { 1, 2, 0, 1 })
        {
            playable.SetBool(N4N0Installer.PlayerNextDesign, true);
            Tick(12);
            Assert.AreEqual((expected, expected, 1), (Shown(), Bits(), Lit()), "held: one step");
            playable.SetBool(N4N0Installer.PlayerNextDesign, false);
            Tick(3);
            Assert.AreEqual(expected, Shown());
        }

        playable.SetBool("IsLocal", false);
        foreach (var (low, high, shown) in new[] { (false, false, 0), (false, true, 2), (true, true, 0), (true, false, 1) })
        {
            playable.SetBool("N4N0/Player/DesignBit0", low); playable.SetBool("N4N0/Player/DesignBit1", high);
            Tick(3);
            Assert.AreEqual((shown, 1), (Shown(), Lit()));
        }
        // A pulse is its owner's.
        playable.SetBool(N4N0Installer.PlayerNextDesign, true);
        Tick(5);
        Assert.AreEqual(1, Shown());
        // Its owner's again, on a number no design has: the pulse goes on from the first.
        playable.SetBool(N4N0Installer.PlayerNextDesign, false);
        playable.SetBool("N4N0/Player/DesignBit0", true); playable.SetBool("N4N0/Player/DesignBit1", true);
        playable.SetBool("IsLocal", true);
        Tick(3);
        playable.SetBool(N4N0Installer.PlayerNextDesign, true);
        Tick(3);
        Assert.AreEqual(1, Shown());
    }

    // An N4N0 from before the designs keeps its plain frame when its other options change; one design needs no new controller.
    [Test]
    public void AnOlderN4N0KeepsItsPlainFrameUntilADesignIsChosen()
    {
        var n4n0 = Placed();
        PrefabUtility.UnpackPrefabInstance(n4n0, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        Object.DestroyImmediate(Frame(n4n0).Find("Design 0").gameObject);
        foreach (var (parent, name) in new[] { (Frame(n4n0), "Left bar"), (Frame(n4n0).Find("Far"), "Right bar") }) new GameObject(name).transform.SetParent(parent, false);
        var picker = AttachmentHooks.Pickers(n4n0).Single();
        Assert.IsEmpty(picker.Chosen);
        N4N0Installer.SetOptions(n4n0.transform, 4, true);
        Assert.IsEmpty(Ids(n4n0));
        var files = Files(n4n0);
        picker.Choose(new[] { 3 });
        CollectionAssert.AreEqual(new[] { N4N0Installer.Designs[3].Id }, Ids(n4n0));
        Assert.AreSame(files.controller, Files(n4n0).controller);
        foreach (var bar in new[] { "Left bar", "Far/Right bar" }) Assert.IsTrue(Frame(n4n0).Find(bar).CompareTag("EditorOnly") && !Frame(n4n0).Find(bar).gameObject.activeSelf, bar + ": left out of the upload");
        Assert.AreEqual(n4n0.transform.Find(N4N0Installer.PlayerScreen).GetComponent<SkinnedMeshRenderer>().bones, Frame(n4n0).Find("Design 0").GetComponent<SkinnedMeshRenderer>().bones);
    }

    // The gallery's update puts a new N4N0 in the older one's place: the choice comes along.
    [Test]
    public void AnUpdateKeepsTheChoice()
    {
        var older = Placed();
        AttachmentHooks.Pickers(older).Single().Choose(new[] { 5, 0 });
        var newer = Placed();
        AttachmentHooks.CarryOptions(older, newer);
        CollectionAssert.AreEqual(Ids(older), Ids(newer));
        Assert.AreEqual(2, Ids(newer).Count);
        Assert.AreSame(Files(older).controller, Files(newer).controller);
    }

    // At every width the player opens at: the corners and handles keep their size, the body spans the picture, all in its bounds.
    [Test]
    public void ADesignFollowsThePicturesWidth()
    {
        var n4n0 = Placed();
        var body = Frame(n4n0).Find("Design 0").GetComponent<SkinnedMeshRenderer>();
        Assert.AreEqual(SkinQuality.Bone4, body.quality);
        var rest = body.sharedMesh.bounds;
        var baked = new Mesh();
        try
        {
            foreach (float width in N4N0Installer.PlayerWidths)
            {
                Frame(n4n0).Find("Far").localPosition = Vector3.right * width;
                foreach (var corner in body.bones) corner.localPosition = Vector3.right * width;
                body.BakeMesh(baked);
                baked.RecalculateBounds();
                Assert.AreEqual(rest.min.x, baked.bounds.min.x, 1e-3f, width + ": the left handle's size");
                Assert.AreEqual(rest.max.x - .6f, baked.bounds.max.x - width, 1e-3f, width + ": the right handle's size");
                Assert.AreEqual(rest.max.y - .6f * 9 / 32, baked.bounds.max.y - width * 9 / 32, 1e-3f, width + ": past the top");
                Assert.AreEqual(rest.size.z, baked.bounds.size.z, 1e-3f, width + ": as deep");
                Assert.IsTrue(body.localBounds.Contains(baked.bounds.min) && body.localBounds.Contains(baked.bounds.max), width + ": within its bounds");
            }
        }
        finally { Object.DestroyImmediate(baked); }
    }

    // ---- Helpers ----

    private void Play(GameObject root)
    {
        controller = Files(root).controller;
        graph = PlayableGraph.Create("N4N0 designs test");
        current = new int[controller.layers.Length];
        playable = AnimatorControllerPlayable.Create(graph, controller);
        AnimationPlayableOutput.Create(graph, "N4N0", root.AddComponent<Animator>()).SetSourcePlayable(playable);
        graph.SetTimeUpdateMode(DirectorUpdateMode.Manual); graph.Play();
    }

    // One update at a time, with the drivers of the states it entered, as VRChat runs them (local ones on the owner's client).
    private void Tick(int updates)
    {
        for (int i = 0; i < updates; i++)
        {
            graph.Evaluate(.02f);
            for (int layer = 0; layer < current.Length; layer++)
            {
                int state = playable.GetCurrentAnimatorStateInfo(layer).shortNameHash;
                if (state == current[layer]) continue;
                current[layer] = state;
                var active = controller.layers[layer].stateMachine.states.Select(s => s.state).FirstOrDefault(s => Animator.StringToHash(s.name) == state);
                if (active == null) continue;
                foreach (var driver in active.behaviours.OfType<VRCAvatarParameterDriver>().Where(d => !d.localOnly || playable.GetBool("IsLocal")))
                foreach (var set in driver.parameters)
                    if (controller.parameters.First(p => p.name == set.name).type == AnimatorControllerParameterType.Bool) playable.SetBool(set.name, set.value > .5f);
                    else if (controller.parameters.First(p => p.name == set.name).type == AnimatorControllerParameterType.Int) playable.SetInteger(set.name, (int)set.value);
                    else playable.SetFloat(set.name, set.value);
            }
        }
    }
}
