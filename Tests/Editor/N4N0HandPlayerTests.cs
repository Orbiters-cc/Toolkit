using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Orbiters.Toolkit.Editor.Tests;
using Orbiters.Toolkit.Editor.VRChat;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using UnityEngine.SceneManagement;
using VRC.SDK3.Avatars.ScriptableObjects;
using VRC.SDK3.Dynamics.Contact.Components;
using VRC.SDK3.Dynamics.Constraint.Components;
using VRC.SDK3.Dynamics.PhysBone.Components;
using Object = UnityEngine.Object;

// N4N0's hand player (screen version 19): Hand screen's rig under N4N0's names, 4 synced bits, its memory from the text
// channel (mode, size, tag and QR), its pointers free of every other block, and Hand screen left out of a build that has it.
public class N4N0HandPlayerTests
{
    private TestUndoSandbox sandbox;
    private string folder;
    // The folder of the N4N0 a test reads: its own, or the shared one (Made).
    private string madeIn;
    private Scene scene;
    private PlayableGraph graph;
    private AnimatorControllerPlayable playable;

    // The shared N4N0s its tests read, made before them (SharedN4N0.MakeBeforeTests).
    [OneTimeSetUp] public void MakeShared() => SharedN4N0.MakeBeforeTests((8, 72), (4, 72));

    [SetUp]
    public void SetUp()
    {
        sandbox = TestUndoSandbox.Begin();
        folder = "Assets/__OrbitersN4N0PlayerTest-" + Guid.NewGuid().ToString("N");
        madeIn = folder;
        System.IO.Directory.CreateDirectory(folder);
        AssetDatabase.ImportAsset(folder);
        scene = EditorSceneManager.NewPreviewScene();
    }

    [TearDown]
    public void TearDown()
    {
        if (graph.IsValid()) graph.Destroy();
        EditorSceneManager.ClosePreviewScene(scene);
        AssetDatabase.DeleteAsset(folder);
        sandbox.End();
        SharedN4N0.CheckUnchanged();
    }

    // The shared N4N0 (SharedN4N0) for a test that only reads it; its files are then madeIn's.
    private string Made(int textSync = N4N0Installer.DefaultTextSync, int thumbnailBytes = N4N0Installer.DefaultThumbnailBytes)
    {
        string path = SharedN4N0.Prefab(textSync, thumbnailBytes);
        madeIn = SharedN4N0.FolderOf(path);
        return path;
    }

    // This test's own folder, for files it makes beside the shared N4N0.
    private void Own()
    {
        if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder("Assets", folder.Substring("Assets/".Length));
    }

    [Test]
    public void ItIsHandScreensRigUnderN4N0sNamesForFourSyncedBits()
    {
        if (VrcFury.Writer == null) Assert.Ignore("Requires the VRCFury integration.");
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Made());
        var player = prefab.transform.Find(N4N0Installer.PlayerRoot);
        Assert.IsNotNull(player, "under Shown, beside the card");
        Assert.IsTrue(N4N0Installer.HasPlayer(prefab.transform));
        foreach (var handle in new[] { HandScreenInstaller.LeftHandle, HandScreenInstaller.RightHandle })
        {
            var follow = player.Find(handle).GetComponent<VRCParentConstraint>();
            Assert.AreEqual(HandScreenInstaller.HandleSources + 2, follow.Sources.Count, handle + ": home, both palms, both carried and two guest grips");
            Assert.IsTrue(follow.RebakeOffsetsWhenUnfrozen);
        }
        CollectionAssert.AreEquivalent(new[] { "N4N0/Player/GrabLeft", "N4N0/Player/GrabRight", "N4N0/Player/GrabLeftGuest", "N4N0/Player/GrabRightGuest" }, player.GetComponentsInChildren<VRCPhysBone>(true).Select(p => p.parameter));
        Assert.IsTrue(player.GetComponentsInChildren<VRCPhysBone>(true).All(p => !p.enabled), "the grabs wait off until it opens");
        var hands = player.GetComponentsInChildren<VRCContactReceiver>(true).ToList();
        Assert.AreEqual(4, hands.Count);
        Assert.IsTrue(hands.All(r => r.localOnly && Mathf.Approximately(r.radius, .12f)), "small local receivers: VRChat's contact cells fill up");
        Assert.IsFalse(HandScreenInstaller.FindAll(prefab).Any(), "never taken for a Hand screen");
        Assert.IsFalse(player.Find(HandScreenInstaller.Frame).gameObject.activeSelf, "hidden until it opens");

        var screen = prefab.transform.Find(N4N0Installer.PlayerScreen).GetComponent<SkinnedMeshRenderer>();
        var (face, back) = (screen.sharedMaterials[0], screen.sharedMaterials[2]);
        Assert.AreEqual("Orbiters/N4N0 Hand Player", face.shader.name);
        Assert.IsFalse(ShaderUtil.ShaderHasError(face.shader), "the shader compiles");
        Assert.AreEqual((1f, 0f), (face.GetFloat("_Video"), back.GetFloat("_Video")));
        // VRChat refuses an avatar with mipmapped textures that do not stream their mips.
        foreach (var texture in face.GetTexturePropertyNames().Select(face.GetTexture).Where(t => t != null && AssetDatabase.Contains(t)))
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(texture));
            Assert.IsTrue(!importer.mipmapEnabled || importer.streamingMipmaps, texture.name + " streams its mips");
        }
        Assert.IsNotNull(face.GetTexture("_MainTex"), "a fallback card for hidden shaders");
        Assert.IsFalse(face.HasProperty("_Mark"), "the card draws the flat mark without the menu icon");
        var shaderText = System.IO.File.ReadAllText(AssetDatabase.GetAssetPath(face.shader));
        StringAssert.Contains("if (letter || four || zero) colour = Dark;", shaderText);
        StringAssert.Contains("if ((flags & 8) && _Arrived > .98)", shaderText);
        Assert.AreEqual("Unlit", face.GetTag("VRCFallback", false));
        Assert.IsFalse(AssetDatabase.GetDependencies(AssetDatabase.GetAssetPath(prefab), true).Any(p => p.StartsWith("Packages/orbiters.", StringComparison.Ordinal)),
            "its shader and pictures are in N4N0's folder");

        var parameters = AssetDatabase.LoadAssetAtPath<VRCExpressionParameters>(madeIn + "/Parameters.asset").parameters;
        var mine = parameters.Where(p => p.name.StartsWith("N4N0/Player/", StringComparison.Ordinal)).ToList();
        CollectionAssert.AreEqual(new[] { N4N0Installer.PlayerOpen, N4N0Installer.PlayerHeldLeft, N4N0Installer.PlayerHeldRight, N4N0Installer.PlayerCrossed, N4N0Installer.PlayerDrop, N4N0Installer.PlayerHolder },
            mine.Select(p => p.name).ToArray());
        CollectionAssert.AreEqual(new[] { true, true, true, true, false, false }, mine.Select(p => p.networkSynced).ToArray(), "4 synced bits, Drop local");
        Assert.IsTrue(mine.All(p => p.valueType == (p.name == N4N0Installer.PlayerHolder ? VRCExpressionParameters.ValueType.Int : VRCExpressionParameters.ValueType.Bool) && !p.saved && p.defaultValue == 0));
        CollectionAssert.AreEqual(N4N0Installer.HandPlayerReserved.ToList(), mine.Where(p => p.networkSynced).Select(p => p.name).ToList(), "the room the budget kept");

        var more = AssetDatabase.LoadAssetAtPath<VRCExpressionsMenu>(madeIn + "/Menu.asset").controls.Single().subMenu.controls.Single(c => c.name == "More").subMenu;
        var toggle = more.controls.Single(c => c.name == "Hand player");
        Assert.AreEqual((VRCExpressionsMenu.Control.ControlType.Toggle, N4N0Installer.PlayerOpen), (toggle.type, toggle.parameter.name));
        var full = VrcFury.Features(prefab).Single(f => f.kind == "FullController").feature;
        Assert.IsTrue(VrcFury.IsGlobalParameter(full, N4N0Installer.PlayerHolder), "OSC receives the holder under its public name");
        Assert.IsTrue(VrcFury.IsGlobalParameter(full, N4N0Installer.PlayerOpen), "OSC finds it by its name");
    }

    // Contracts n4n0::player: the clear, the first block, how many. Below the place block, past the card's last block, below the
    // full pictures', and never a screen block.
    [TestCase(4, 72, 247, 248, 2)]
    [TestCase(8, 72, 173, 174, 12)]
    [TestCase(8, 128, 173, 174, 12)]
    [TestCase(16, 128, 179, 180, 6)]
    public void ItsPointersAreTheContractsAndFree(int textSync, int thumbnailBytes, int clear, int first, int blocks)
    {
        Assert.AreEqual((clear, first, blocks), N4N0Installer.PlayerPointers(textSync));
        Assert.GreaterOrEqual(blocks * textSync, N4N0Installer.PlayerBytes(textSync), "every byte has a block");
        var (screenFirst, screenBlocks) = N4N0Installer.ScreenPointers(textSync, thumbnailBytes);
        var (cardFirst, cardBlocks) = N4N0Installer.CardPointers(textSync, thumbnailBytes, N4N0Installer.CardPictureFits(textSync, thumbnailBytes));
        var (quiet, settles) = N4N0Installer.PlacePointers(textSync);
        for (int p = clear; p < first + blocks; p++)
        {
            Assert.Greater(p, N4N0Installer.Cells / textSync, "past the text's");
            Assert.IsFalse(p >= screenFirst && p < screenFirst + screenBlocks, p + ": not a screen block");
            Assert.GreaterOrEqual(p, cardFirst + cardBlocks, p + ": past the card");
            Assert.Less(p, quiet, "below the place block");
            Assert.AreNotEqual(settles, p);
            if (N4N0Installer.PicturesReachEveryone(textSync, thumbnailBytes)) Assert.Less(p, N4N0Installer.PictureFirstPointer, "below the full pictures'");
        }
        Assert.AreEqual(quiet - 1, first + blocks - 1, "its last block right below the place block");
    }

    // Everyone's client (its owner's too) keeps the memory from the text channel: a block's words while it is pointed at, kept
    // after, which blocks arrived, the clear emptying it all. The face's flags, tag and QR come from those words.
    [TestCase(8)]
    [TestCase(4)]
    public void ItsMemoryComesThroughTheTextChannel(int textSync)
    {
        var root = Play(textSync);
        var (clear, first, blocks) = N4N0Installer.PlayerPointers(textSync);
        int words = N4N0Installer.PlayerBytes(textSync) / 2;
        Tick(3);
        Assert.AreEqual(0, playable.GetFloat(N4N0Installer.PlayerWord(0)), "world video, default size, before anything");

        // Block 1: my video at 0.9 m with a QR (flags 1 + 2·2 + 8 = 13), tag 0x2A5B (id 42, CRC 0x5B) and the QR's first bytes.
        int tag = 0x2A5B;
        var header = new[] { 13, 0, tag & 127, (tag >> 7) & 127, ((tag >> 14) & 3) | 4, 0, 85, 42 };
        // The header's 8 bytes: one block with 8 values or more, two with 4.
        int headerBlocks = (header.Length + textSync - 1) / textSync;
        for (int b = 1; b <= headerBlocks; b++)
        {
            Send(first + b - 1, header.Skip((b - 1) * textSync).ToArray());
            Tick(Lag);
        }
        Assert.AreEqual(13, playable.GetFloat(N4N0Installer.PlayerWord(0)), 1e-3f, "flags");
        // A word adds 256 × its high byte in a float: within 0.01 of it, and the face rounds it (N4N0HandPlayer.shader, Byte).
        Assert.AreEqual(header[2] + 256 * header[3], playable.GetFloat(N4N0Installer.PlayerWord(1)), .01f, "the tag's low bytes");
        Assert.AreEqual(header[4], playable.GetFloat(N4N0Installer.PlayerWord(2)), 1e-3f, "the tag's last bits, set");
        Assert.AreEqual(1, playable.GetFloat(N4N0Installer.PlayerArrived(0)), 1e-3f);
        if (textSync >= 8) Assert.AreEqual(85 + 256 * 42, playable.GetFloat(N4N0Installer.PlayerWord(3)), .01f, "the QR's first word");

        // The pointer moves on to a text block: what was written stays.
        Send(1, 99, 99, 99, 99, 99, 99, 99, 99);
        Tick(Lag);
        Assert.AreEqual(13, playable.GetFloat(N4N0Installer.PlayerWord(0)), 1e-3f, "kept after its pointer left");

        // Every other block: each word as sent, every block arrived.
        for (int b = headerBlocks + 1; b <= blocks; b++)
        {
            Send(first + b - 1, Enumerable.Range(0, textSync).Select(i => (b * 7 + i) % 128).ToArray());
            Tick(Lag);
        }
        for (int b = headerBlocks + 1; b <= blocks; b++)
        for (int k = 0; k < textSync / 2; k++)
        {
            int j = (b - 1) * textSync / 2 + k;
            if (j >= words) break;
            Assert.AreEqual((b * 7 + 2 * k) % 128 + 256 * ((b * 7 + 2 * k + 1) % 128), playable.GetFloat(N4N0Installer.PlayerWord(j)), .01f, "word " + j);
        }
        Assert.AreEqual(blocks, Enumerable.Range(0, blocks).Sum(b => playable.GetFloat(N4N0Installer.PlayerArrived(b))), 1e-3f, "every block arrived");
        Assert.AreEqual(1, Face("_Arrived"), 1e-3f, "the face knows it can draw the QR");
        Assert.AreEqual(13, Face("_P0"), 1e-3f, "the face's flags");

        // The clear: everything empty again (world video, default size, no tag, no QR).
        Send(clear);
        Tick(Lag);
        Assert.IsTrue(Enumerable.Range(0, words).All(j => Mathf.Abs(playable.GetFloat(N4N0Installer.PlayerWord(j))) < .01f), "cleared");
        Assert.AreEqual(0, Face("_Arrived"), 1e-3f);
        Object.DestroyImmediate(root);
    }

    // The size code sets the home's handles apart (the first is the default), and a new size brings the open player back home
    // on every client.
    [Test]
    public void PlayerBoundsTravelWithTheDroppedFrameAndCoverEverySize()
    {
        if (VrcFury.Writer == null) Assert.Ignore("Requires the VRCFury integration.");
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Made());
        var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
        var screen = instance.transform.Find(N4N0Installer.PlayerScreen).GetComponent<SkinnedMeshRenderer>();
        var frame = screen.transform.parent;
        Assert.AreSame(frame, screen.rootBone);
        Assert.Less(screen.localBounds.size.magnitude, 2f, "the old eight-metre cube hurts avatar rank");
        var baked = new Mesh();
        try
        {
            foreach (float width in N4N0Installer.PlayerWidths)
            {
                instance.transform.position = new Vector3(15, 0, -30);
                frame.SetPositionAndRotation(new Vector3(0, 1, 2), Quaternion.Euler(14, 53, -9));
                frame.Find("Far").localPosition = Vector3.right * width;
                foreach (var corner in screen.bones) corner.localPosition = Vector3.right * width;
                screen.BakeMesh(baked);
                Assert.AreEqual(12, baked.vertexCount);
                var world = screen.bounds;
                Assert.IsFalse(world.Contains(instance.transform.position));
                foreach (var vertex in baked.vertices)
                {
                    Assert.IsTrue(screen.localBounds.Contains(vertex), $"width {width}, local vertex {vertex}");
                    Assert.IsTrue(world.Contains(screen.transform.TransformPoint(vertex)), $"width {width}, world vertex {vertex}");
                }
            }
        }
        finally { Object.DestroyImmediate(baked); }
    }

    [Test]
    public void ASizeCodeOpensItAtThatWidth()
    {
        var root = Play(8);
        var (_, first, _) = N4N0Installer.PlayerPointers(8);
        var right = root.transform.Find(N4N0Installer.PlayerRoot + "/Spawn/Right home");
        var left = root.transform.Find(N4N0Installer.PlayerRoot + "/Spawn/Left home");
        playable.SetBool(N4N0Installer.PlayerOpen, true);
        Tick(5);
        Assert.AreEqual(.3f, right.localPosition.x, 1e-4f, "0.6 m before anything arrived");
        Assert.IsFalse(playable.GetBool(N4N0Installer.PlayerRespawn), "opened at home");
        for (int code = 1; code < N4N0Installer.PlayerWidths.Length; code++)
        {
            Send(first, code << 1, 0, 0, 0, 0, 0, 0, 0);
            Tick(Lag);
            Assert.AreEqual(N4N0Installer.PlayerWidths[code] / 2, right.localPosition.x, 1e-4f, "code " + code);
            Assert.AreEqual(-N4N0Installer.PlayerWidths[code] / 2, left.localPosition.x, 1e-4f);
            Assert.IsFalse(playable.GetBool(N4N0Installer.PlayerRespawn), "back home, then resting there");
        }
        // Mode and QR bits leave the size alone.
        Send(first, (3 << 1) | 1 | 8, 0, 0, 0, 0, 0, 0, 0);
        Tick(Lag);
        Assert.AreEqual(1.3f / 2, right.localPosition.x, 1e-4f);
        // A placed player goes home through two unfrozen updates: VRChat measures the offsets on the one it unfreezes.
        var place = controller.layers.Single(l => l.name == N4N0Installer.PlayerRig.Layers + "Place").stateMachine;
        var respawn = place.states.Single(s => s.state.name == "Respawn").state;
        var spawn = place.states.Single(s => s.state.name == "Spawn").state;
        var dropped = place.states.Single(s => s.state.name == "Dropped").state;
        Assert.IsTrue(dropped.transitions.Any(t => t.destinationState == respawn), "a placed player starts home through Respawn");
        Assert.IsFalse(dropped.transitions.Any(t => t.destinationState == spawn), "never straight to Spawn, which freezes the next update");
        Assert.IsTrue(respawn.transitions.Any(t => t.destinationState == spawn));
        foreach (var state in new[] { respawn, spawn })
        {
            var freeze = AnimationUtility.GetCurveBindings((AnimationClip)state.motion).Where(b => b.propertyName == "FreezeToWorld").ToArray();
            Assert.IsTrue(freeze.Length > 0 && freeze.All(b => AnimationUtility.GetEditorCurve((AnimationClip)state.motion, b).keys[0].value == 0), state.name + " unfrozen");
        }
        Object.DestroyImmediate(root);
    }

    [Test]
    public void HolderFollowsTheCarryingHandAcrossTwoHandedGrabsAndGuests()
    {
        var root = Play(8);
        var rig = N4N0Installer.PlayerRig;
        playable.SetBool("IsLocal", true);
        playable.SetBool(rig.Enabled, true);
        void Expect(int holder)
        {
            Tick(8);
            Assert.AreEqual(holder, playable.GetInteger(rig.Holder));
        }
        Expect(0);
        foreach (var side in new[] { 0, 1 })
        {
            var guest = root.transform.Find(rig.Prefix + HandScreenInstaller.GuestBase(side) + "/Grab").GetComponent<VRCPhysBone>();
            Assert.IsFalse(guest.grabFilter.allowSelf);
            Assert.IsTrue(guest.grabFilter.allowOthers);
            playable.SetBool(guest.parameter + "_IsGrabbed", true);
            Expect(3);
            foreach (var handle in new[] { HandScreenInstaller.LeftHandle, HandScreenInstaller.RightHandle })
            {
                var constraint = root.transform.Find(rig.Prefix + handle).GetComponent<VRCParentConstraint>();
                Assert.AreEqual(1, constraint.Sources[HandScreenInstaller.HandleSources + side].Weight);
                Assert.IsFalse(constraint.FreezeToWorld);
            }
            playable.SetBool(guest.parameter + "_IsGrabbed", false);
            Expect(0);
        }
        playable.SetInteger("GestureRight", 1);
        playable.SetBool(rig.GrabRightHandle + "_IsGrabbed", true);
        playable.SetBool(rig.RightAtRight, true);
        Expect(2);
        playable.SetInteger("GestureLeft", 1);
        playable.SetBool(rig.GrabLeftHandle + "_IsGrabbed", true);
        playable.SetBool(rig.LeftAtLeft, true);
        Expect(2);
        playable.SetInteger("GestureRight", 0);
        Expect(1);
        playable.SetBool(rig.Enabled, false);
        Expect(0);
        Object.DestroyImmediate(root);
    }

    // Batch 1216 (Enzo: "always turned towards the player's head ... make its movements and rotation as free as the overlay
    // screen"): one hand carries it by the palm itself, so it turns with the wrist as Orbiters - N4N0's video does on the
    // controller; two hands never stretch it (the app knows its width from the size code alone). Hand screen is unchanged.
    [Test]
    public void OneHandCarriesItTurningWithTheWristAndTwoNeverStretchIt()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Made());
        var player = prefab.transform.Find(N4N0Installer.PlayerRoot);
        var grips = new[] { player.Find(HandScreenInstaller.LeftGrip), player.Find(HandScreenInstaller.RightGrip) };
        foreach (var handle in new[] { HandScreenInstaller.LeftHandle, HandScreenInstaller.RightHandle })
        {
            var follow = player.Find(handle).GetComponent<VRCParentConstraint>();
            Assert.AreSame(grips[0], follow.Sources[HandScreenInstaller.CarriedLeft].SourceTransform, handle + ": carried by the left palm itself");
            Assert.AreSame(grips[1], follow.Sources[HandScreenInstaller.CarriedRight].SourceTransform, handle + ": carried by the right palm itself");
        }
        var controller = AssetDatabase.FindAssets("t:AnimatorController", new[] { madeIn }).Select(AssetDatabase.GUIDToAssetPath)
            .Select(AssetDatabase.LoadAssetAtPath<AnimatorController>).First(c => c.layers.Any(l => l.name == N4N0Installer.PlayerRig.Layers + "Place"));
        var place = controller.layers.Single(l => l.name == N4N0Installer.PlayerRig.Layers + "Place").stateMachine;
        var names = place.states.Select(s => s.state.name).ToList();
        Assert.IsFalse(names.Any(n => n.StartsWith("Both hands", StringComparison.Ordinal)), "no stretch: " + string.Join(", ", names));
        CollectionAssert.IsSubsetOf(new[] { "Left hand", "Right hand", "Left hand catch", "Right hand catch", "Dropped" }, names);
        // Both hands at once from where it lies: the left one carries it.
        var dropped = place.states.Single(s => s.state.name == "Dropped").state;
        var left = place.states.Single(s => s.state.name == "Left hand").state;
        Assert.IsTrue(dropped.transitions.Any(t => t.destinationState == left && t.conditions.Count(c => c.mode == AnimatorConditionMode.If) == 2));

        // Hand screen keeps its rig: carried by the palms' frames that face the head, stretched by both hands.
        string screenFolder = folder;
        Own();
        var screenPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(HandScreenInstaller.CreatePrefab(screenFolder));
        var screenFollow = screenPrefab.transform.Find(HandScreenInstaller.LeftHandle).GetComponent<VRCParentConstraint>();
        Assert.AreEqual(HandScreenInstaller.Carry, screenFollow.Sources[HandScreenInstaller.CarriedLeft].SourceTransform.name);
        var screenPlace = AssetDatabase.LoadAssetAtPath<AnimatorController>(screenFolder + "/Hand screen.controller").layers[0].stateMachine;
        Assert.IsTrue(screenPlace.states.Any(s => s.state.name == "Both hands"));
    }

    // The card of my video says the light it stands in on eight patches of its free strips (Docs/n4n0.md): three greys that are
    // always the same, and the light, which changes with the world and touches nothing else of the card, so that an Orbiters -
    // N4N0 from before them finds it as ever. The card that says there is no world video has none.
    [Test]
    public void TheCardSaysTheLightItStandsInAndNothingElseOfItChanges()
    {
        if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) Assert.Ignore("No graphics.");
        var shader = AssetDatabase.LoadAssetAtPath<Shader>(System.IO.Path.GetDirectoryName(Made()).Replace('\\', '/') + "/N4N0 hand player.shader");
        Assert.IsNotNull(shader); Assert.IsFalse(ShaderUtil.ShaderHasError(shader));
        const int Wide = 960, Tall = 540;
        var material = new Material(shader); var screen = GameObject.CreatePrimitive(PrimitiveType.Quad); var eye = new GameObject("Eye").AddComponent<Camera>();
        SceneManager.MoveGameObjectToScene(screen, scene); SceneManager.MoveGameObjectToScene(eye.gameObject, scene);
        var target = new RenderTexture(Wide, Tall, 24, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear); var read = new Texture2D(Wide, Tall, TextureFormat.RGBAFloat, false, true);
        try
        {
            screen.transform.localScale = new Vector3(16 / 9f, 1, 1);
            var face = screen.GetComponent<Renderer>(); face.sharedMaterial = material; face.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.CustomProvided;
            eye.scene = scene; eye.enabled = false; eye.orthographic = true; eye.orthographicSize = .5f; eye.allowHDR = true; eye.targetTexture = target; eye.clearFlags = CameraClearFlags.SolidColor;
            eye.transform.position = Vector3.back * 2; eye.nearClipPlane = .1f; eye.farClipPlane = 5;
            Color[] Card(Color light, bool mine)
            {
                material.SetFloat("_Video", 1); material.SetFloat("_Local", 1); material.SetFloat("_P0", mine ? 1 : 0); material.SetFloat("_P2", 4);
                var probe = new UnityEngine.Rendering.SphericalHarmonicsL2(); probe.AddAmbientLight(light);
                var block = new MaterialPropertyBlock(); block.CopySHCoefficientArraysFrom(new[] { probe }); face.SetPropertyBlock(block);
                eye.Render(); RenderTexture.active = target; read.ReadPixels(new Rect(0, 0, Wide, Tall), 0, 0); RenderTexture.active = null;
                return read.GetPixels();
            }
            // u across, v down, as the contract gives them.
            Color At(Color[] card, float u, float v) => card[(int)((1 - v) * Tall) * Wide + (int)(u * Wide)];
            var dim = Card(new Color(.02f, .02f, .02f), true); var warm = Card(new Color(1.2f, .5f, .1f), true);
            foreach (var card in new[] { dim, warm })
                foreach (var (part, grey) in new[] { (.17f, .35f), (.5f, .15f), (.81f, .045f) })
                    Assert.AreEqual(grey, At(card, .11f + .195f * (2 + part), .07f).g, .002f, "the grey " + grey);
            float Coded(float light) => .03f + .55f * Mathf.Sqrt(light / (1 + light));
            var falls = At(warm, .11f + .195f * 1.5f, .07f); var linear = new Color(1.2f, .5f, .1f);
            for (int c = 0; c < 3; c++) Assert.AreEqual(Coded(linear[c]), falls[c], .03f, "the light falling on the screen, channel " + c);
            int changed = 0;
            for (int y = 0; y < Tall; y++) for (int x = 0; x < Wide; x++)
            {
                float u = (x + .5f) / Wide, v = (y + .5f) / Tall, edge = Mathf.Min(v, 1 - v);
                var difference = warm[y * Wide + x] - dim[y * Wide + x];
                if (Mathf.Abs(difference.r) + Mathf.Abs(difference.g) + Mathf.Abs(difference.b) < .002f) continue;
                // The rim takes the light's colour, as before.
                bool strip = edge > .033f && edge < .107f && u > .108f && u < .892f, rim = Mathf.Min(edge, Mathf.Min(u, 1 - u) * 16 / 9f) < .016f;
                Assert.IsTrue(strip || rim, "only the patches change with the light: u " + u + ", v " + v);
                if (strip) changed++;
            }
            Assert.Greater(changed, 500, "the light shows");
            var none = Card(new Color(1.2f, .5f, .1f), false);
            Assert.AreEqual(.745f, At(none, .11f + .195f * 2.81f, .07f).g, .002f, "no patches where there is no video to light");
        }
        finally
        {
            eye.targetTexture = null; Object.DestroyImmediate(material); Object.DestroyImmediate(screen); Object.DestroyImmediate(eye.gameObject); Object.DestroyImmediate(target); Object.DestroyImmediate(read);
        }
    }

    // Batch 1216: world video with no picture from the world. Its owner's client shows the card whose tag says so (0x165, id 0,
    // the CRC turned over: never a broadcast's), which the app reads; every other client the idle screen (`_Local` from IsLocal).
    [Test]
    public void WithNoWorldPictureItsOwnerSeesTheCardThatSaysSo()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Made());
        var face = prefab.transform.Find(N4N0Installer.PlayerScreen).GetComponent<SkinnedMeshRenderer>().sharedMaterials[0];
        Assert.IsTrue(face.HasProperty("_Local"));
        Assert.AreEqual(0f, face.GetFloat("_Local"), "everyone else's client by default");
        string source = System.IO.File.ReadAllText(AssetDatabase.GetAssetPath(face.shader));
        // 0x165 << 16 | id 0 << 8 | CRC-8 (poly 7, init 0xFF) of the 17 high bits, turned over.
        uint high = 0x165u << 8, crc = 0xFF;
        for (int i = 16; i >= 0; i--) { crc ^= ((high >> i) & 1) << 7; crc = (crc & 0x80) != 0 ? ((crc << 1) ^ 0x07) & 0xFF : (crc << 1) & 0xFF; }
        uint noWorldVideo = (high << 8) | (crc ^ 0xFF);
        Assert.AreEqual(0x1650089u, noWorldVideo);
        StringAssert.Contains("NoWorldVideoTag = 0x" + noWorldVideo.ToString("x7") + "u", source);
        StringAssert.Contains("_Local > .5 ? Card(uv, true) : Idle(uv)", source);

        var controller = AssetDatabase.FindAssets("t:AnimatorController", new[] { madeIn }).Select(AssetDatabase.GUIDToAssetPath)
            .Select(AssetDatabase.LoadAssetAtPath<AnimatorController>).First(c => c.layers.Any(l => l.name == "Player local"));
        var local = controller.layers.Single(l => l.name == "Player local").stateMachine;
        Assert.AreEqual("Remote", local.defaultState.name);
        foreach (var (state, value) in new[] { ("Remote", 0f), ("Local", 1f) })
        {
            var clip = (AnimationClip)local.states.Single(s => s.state.name == state).state.motion;
            var binding = AnimationUtility.GetCurveBindings(clip).Single();
            Assert.AreEqual((N4N0Installer.PlayerScreen, "material._Local"), (binding.path, binding.propertyName));
            Assert.AreEqual(value, AnimationUtility.GetEditorCurve(clip, binding).keys[0].value);
        }
        var own = local.states.Single(s => s.state.name == "Local").state;
        Assert.IsTrue(local.states.Single(s => s.state.name == "Remote").state.transitions.Any(t => t.destinationState == own && t.conditions.Single().parameter == "IsLocal"));
    }

    // The owner's ruling: an avatar with N4N0's hand player and Hand screen uploads without Hand screen; one whose N4N0 has no
    // player keeps it. Only build copies change.
    [Test]
    public void TheHandPlayerReplacesHandScreenInABuild()
    {
        if (VrcFury.Writer == null) Assert.Ignore("Requires the VRCFury integration.");
        var n4n0Prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Made());
        Own();
        string screenFolder = folder + "/Hand screen";
        System.IO.Directory.CreateDirectory(screenFolder); AssetDatabase.ImportAsset(screenFolder);
        var screenPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(HandScreenInstaller.CreatePrefab(screenFolder));
        GameObject Avatar(bool player)
        {
            var avatar = new GameObject("Avatar");
            SceneManager.MoveGameObjectToScene(avatar, scene);
            var n4n0 = Object.Instantiate(n4n0Prefab, avatar.transform);
            if (!player) Object.DestroyImmediate(n4n0.transform.Find(N4N0Installer.PlayerRoot).gameObject);
            Object.Instantiate(screenPrefab, avatar.transform);
            return avatar;
        }
        var both = Avatar(true);
        Assert.AreEqual(1, N4N0Installer.DropHandScreens(both));
        Assert.IsFalse(HandScreenInstaller.FindAll(both).Any(), "Hand screen left out");
        Assert.IsTrue(N4N0Installer.HasPlayer(N4N0Installer.FindAll(both).Single()), "the player stays");
        var older = Avatar(false);
        Assert.AreEqual(0, N4N0Installer.DropHandScreens(older), "an N4N0 without the player keeps Hand screen");
        Assert.AreEqual(1, HandScreenInstaller.FindAll(older).Count());
        Object.DestroyImmediate(both); Object.DestroyImmediate(older);
    }

    // An N4N0 placed before the hand player (no player under it) keeps no player when its options change: none of its
    // parameters, 4 bits fewer, and screen version 18, so Orbiters - N4N0 counts its bits right and offers no player.
    [Test]
    public void AnN4N0WithoutThePlayerChangesOptionsWithoutIt()
    {
        if (VrcFury.Writer == null) Assert.Ignore("Requires the VRCFury integration.");
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Made());
        var placed = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
        PrefabUtility.UnpackPrefabInstance(placed, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        Object.DestroyImmediate(placed.transform.Find(N4N0Installer.PlayerRoot).gameObject);
        Assert.IsFalse(N4N0Installer.HasPlayer(placed.transform));
        N4N0Installer.SetOptions(placed.transform, 8, false, false, 72, light: true);
        var parameters = AssetDatabase.LoadAssetAtPath<VRCExpressionParameters>(N4N0Installer.OptionsFolder + "Text slots 8 + light + no hand player/Parameters.asset");
        Assert.IsNotNull(parameters, "its own options folder");
        Assert.IsFalse(parameters.parameters.Any(p => p.name.StartsWith("N4N0/Player/", StringComparison.Ordinal)));
        Assert.AreEqual(N4N0Installer.Bits(8) + N4N0Installer.DroneBits + N4N0Installer.LightBits - 4, parameters.CalcTotalCost(), "96 with the light");
        Assert.AreEqual(N4N0Installer.ScreenPackedLayout, (int)parameters.parameters.Single(p => p.name == N4N0Installer.ScreenVersionParameter).defaultValue);
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(N4N0Installer.OptionsFolder + "Text slots 8 + light + no hand player/N4N0.controller");
        Assert.AreEqual(N4N0Installer.ScreenPackedLayout, controller.parameters.Single(p => p.name == N4N0Installer.ScreenVersionParameter).defaultInt);
        Assert.IsFalse(controller.layers.Any(l => l.name.StartsWith("Player", StringComparison.Ordinal)));
    }

    // ---- Helpers ----

    // Values read three updates after their pointer (ValueLag), with room to spare.
    private static int Lag => N4N0Installer.ValueLag + 6;

    private SkinnedMeshRenderer face;

    private GameObject Play(int textSync)
    {
        if (VrcFury.Writer == null) Assert.Ignore("Requires the VRCFury integration.");
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Made(textSync, 72));
        var root = Object.Instantiate(prefab);
        SceneManager.MoveGameObjectToScene(root, scene);
        face = root.transform.Find(N4N0Installer.PlayerScreen).GetComponent<SkinnedMeshRenderer>();
        graph = PlayableGraph.Create("N4N0 hand player test");
        controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(madeIn + "/N4N0.controller");
        current = new int[controller.layers.Length];
        playable = AnimatorControllerPlayable.Create(graph, controller);
        AnimationPlayableOutput.Create(graph, "N4N0", root.AddComponent<Animator>()).SetSourcePlayable(playable);
        graph.SetTimeUpdateMode(DirectorUpdateMode.Manual); graph.Play();
        playable.SetBool("IsLocal", false);
        return root;
    }

    private AnimatorController controller;
    private int[] current;

    // One animator update at a time, and the SDK drivers of the states it entered, as VRChat runs them: local-only ones on
    // the owner's client, the others on every client (this one is everyone else's, IsLocal off).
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
                foreach (var driver in active.behaviours.OfType<VRC.SDK3.Avatars.Components.VRCAvatarParameterDriver>())
                    if (!driver.localOnly || playable.GetBool("IsLocal"))
                        foreach (var set in driver.parameters)
                            switch (controller.parameters.First(p => p.name == set.name).type)
                            {
                                case AnimatorControllerParameterType.Int: playable.SetInteger(set.name, (int)set.value); break;
                                case AnimatorControllerParameterType.Float: playable.SetFloat(set.name, set.value); break;
                                default: playable.SetBool(set.name, set.value > .5f); break;
                            }
            }
        }
    }

    // The desktop's three steps: pointer 0, the values, the pointer.
    private void Send(int pointer, params int[] bytes)
    {
        int sync = playable.GetParameterCount() > 0 ? Enumerable.Range(0, 16).Count(i => HasFloat(N4N0Installer.TextSync(i))) : 8;
        playable.SetInteger(N4N0Installer.TextPointer, 0);
        Tick(2);
        for (int i = 0; i < sync; i++) playable.SetFloat(N4N0Installer.TextSync(i), Value(i < bytes.Length ? bytes[i] : 0));
        Tick(2);
        playable.SetInteger(N4N0Installer.TextPointer, pointer);
    }

    private bool HasFloat(string name)
    {
        for (int i = 0; i < playable.GetParameterCount(); i++)
            if (playable.GetParameter(i).name == name) return true;
        return false;
    }

    private static float Value(int b) => b <= 127 ? b / 127f : (b - 256) / 127f;

    private float Face(string property)
    {
        var block = new MaterialPropertyBlock();
        face.GetPropertyBlock(block);
        return block.GetFloat(property);
    }
}
