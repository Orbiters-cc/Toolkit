using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Orbiters.Toolkit.Editor.Photoshoot;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

// A photoshoot's arrangement kept in the project: everything comes back as it was, it is found again by what it is of, and
// the user's own pose and background travel with it to a computer that does not have them.
public sealed class PhotoshootSetupTests
{
    private const string Root = "Assets/__PhotoshootSetupTests";
    private readonly List<Object> owned = new List<Object>();
    private string library;

    [SetUp]
    public void SetUp()
    {
        library = Path.Combine(Path.GetTempPath(), "OrbitersPhotoshootSetup-" + Guid.NewGuid().ToString("N"));
        PhotoshootLibrary.UserRoot = library;
    }

    [TearDown]
    public void TearDown()
    {
        PhotoshootLibrary.UserRoot = null;
        foreach (var value in owned) if (value != null) Object.DestroyImmediate(value);
        owned.Clear();
        AssetDatabase.DeleteAsset(Root);
        if (Directory.Exists(library)) Directory.Delete(library, true);
    }

    private GameObject Avatar()
    {
        var root = new GameObject("Setup avatar");
        owned.Add(root);
        GameObject.CreatePrimitive(PrimitiveType.Cube).transform.SetParent(root.transform, false);
        return root;
    }

    // Something other than the defaults everywhere.
    private static void Arrange(PhotoshootState state, GameObject avatar)
    {
        state.EnsureCatalog(avatar);
        state.BodyPoseIndex = state.Catalog.bodyPoses.FindIndex(o => o.clip != null && !o.custom);
        state.BackgroundIndex = state.Catalog.backgrounds.FindIndex(o => !o.solidColor && !o.custom);
        state.LightPresetIndex = state.Catalog.lightPresets.Count - 1;
        state.BackgroundColor = new Color(.2f, .4f, .6f, 1f);
        state.AmbientIntensity = 1.7f;
        state.Effects.SetOn(PhotoshootEffect.Bloom, true);
        state.Effects.SetAmount(PhotoshootEffect.Bloom, 2.25f);
        state.Effects.SetOn(PhotoshootEffect.Vignette, true);
        state.Effects.SetAmount(PhotoshootEffect.Vignette, -.4f);
        state.Effects.ComicColors = 7;
        state.Effects.ComicDots = true;
        state.Effects.ComicDotSize = .8f;
        state.Effects.SetOn(PhotoshootEffect.Pencil, true);
        state.Effects.SetAmount(PhotoshootEffect.Pencil, .7f);
        state.Effects.PencilOutline = .25f;
        state.Effects.PencilDarkness = .9f;
        state.Effects.PencilColors = 2;
        state.Effects.InkThreshold = .3f;
        state.Effects.InkGrain = .1f;
        state.Effects.InkColors = 3;
        state.FramingPreset = null;
        state.Zoom = 2.5f;
        state.Placement = new Vector2(.1f, -.2f);
        state.RotationDegrees = 135f;
        state.TiltDegrees = -20f;
        state.Pivot = PhotoshootService.TurnPivot.Head;
        state.LookAtCamera = true;
        state.LookWithEyes = .8f;
        state.Text = new PhotoshootText { value = "Hello", center = new Vector2(.3f, .7f), size = .2f, color = Color.red, style = PhotoshootTextStyle.Clean };
        state.RefSheetBackground = Color.blue;
        state.RefSheetSideFacesRight = true;
        state.RefSheetZoom = 1.5f;
        state.RefSheetLift = .1f;
    }

    [Test]
    public void EveryPartOfTheArrangementComesBack()
    {
        var avatar = Avatar();
        using var state = new PhotoshootState();
        Arrange(state, avatar);
        Assert.That(state.BodyPoseIndex, Is.GreaterThan(0), "a built-in pose is chosen");
        Assert.That(state.BackgroundIndex, Is.GreaterThan(0), "a built-in background is chosen");
        string json = PhotoshootSetup.From(state, avatar).ToJson();

        using var back = new PhotoshootState();
        string missing = PhotoshootSetup.FromJson(json).ApplyTo(back, avatar);

        Assert.That(missing, Is.Null);
        Assert.That(back.Catalog.bodyPoses[back.BodyPoseIndex].assetPath, Is.EqualTo(state.Catalog.bodyPoses[state.BodyPoseIndex].assetPath));
        Assert.That(back.Catalog.backgrounds[back.BackgroundIndex].assetPath, Is.EqualTo(state.Catalog.backgrounds[state.BackgroundIndex].assetPath));
        Assert.That(back.LightPresetIndex, Is.EqualTo(state.LightPresetIndex));
        Assert.That(back.BackgroundColor, Is.EqualTo(state.BackgroundColor));
        Assert.That(back.AmbientIntensity, Is.EqualTo(1.7f).Within(1e-5f));
        Assert.That(back.Effects.IsOn(PhotoshootEffect.Bloom) && back.Effects.IsOn(PhotoshootEffect.Vignette), Is.True);
        Assert.That(back.Effects.IsOn(PhotoshootEffect.Grain), Is.False);
        Assert.That(back.Effects.Amount(PhotoshootEffect.Bloom), Is.EqualTo(2.25f).Within(1e-5f));
        Assert.That(back.Effects.Amount(PhotoshootEffect.Vignette), Is.EqualTo(-.4f).Within(1e-5f));
        Assert.That((back.Effects.ComicColors, back.Effects.ComicDots), Is.EqualTo((7, true)));
        Assert.That(back.Effects.ComicDotSize, Is.EqualTo(.8f).Within(1e-5f));
        Assert.That((back.Effects.IsOn(PhotoshootEffect.Pencil), back.Effects.IsOn(PhotoshootEffect.InkBleed)), Is.EqualTo((true, false)));
        Assert.That(back.Effects.Amount(PhotoshootEffect.Pencil), Is.EqualTo(.7f).Within(1e-5f));
        Assert.That((back.Effects.PencilOutline, back.Effects.PencilDarkness, back.Effects.PencilColors), Is.EqualTo((.25f, .9f, 2)));
        Assert.That((back.Effects.InkThreshold, back.Effects.InkGrain, back.Effects.InkColors), Is.EqualTo((.3f, .1f, 3)));
        Assert.That(back.FramingPreset, Is.Null);
        Assert.That(back.Zoom, Is.EqualTo(2.5f).Within(1e-5f));
        Assert.That(back.Placement, Is.EqualTo(new Vector2(.1f, -.2f)));
        Assert.That(back.RotationDegrees, Is.EqualTo(135f).Within(1e-4f));
        Assert.That(back.TiltDegrees, Is.EqualTo(-20f).Within(1e-4f));
        Assert.That(back.Pivot, Is.EqualTo(PhotoshootService.TurnPivot.Head));
        Assert.That(back.LookAtCamera, Is.True);
        Assert.That(back.LookWithEyes, Is.EqualTo(.8f).Within(1e-5f));
        Assert.That(back.Text.ToJson(), Is.EqualTo(state.Text.ToJson()));
        Assert.That((back.RefSheetBackground, back.RefSheetSideFacesRight), Is.EqualTo((Color.blue, true)));
        Assert.That(back.RefSheetZoom, Is.EqualTo(1.5f).Within(1e-5f));
        Assert.That(back.RefSheetLift, Is.EqualTo(.1f).Within(1e-5f));
        Assert.That(PhotoshootSetup.From(back, avatar).SameArrangement(PhotoshootSetup.From(state, avatar)), Is.True);
    }

    [Test]
    public void AnyChangeIsAChangeButAPresetsRefitIsNot()
    {
        var avatar = Avatar();
        using var state = new PhotoshootState();
        Arrange(state, avatar);
        var before = PhotoshootSetup.From(state, avatar);
        Assert.That(PhotoshootSetup.From(state, avatar).SameArrangement(before), Is.True);
        state.TiltDegrees = 5f;
        Assert.That(PhotoshootSetup.From(state, avatar).SameArrangement(before), Is.False);

        state.FramingPreset = PhotoshootService.FramingPreset.HalfBody;
        var preset = PhotoshootSetup.From(state, avatar);
        state.Zoom *= 1.01f;
        Assert.That(PhotoshootSetup.From(state, avatar).SameArrangement(preset), Is.True, "a preset fitted again on a changed avatar is the same choice");
    }

    [Test]
    public void ItIsFoundByBlueprintIdThenByObjectId()
    {
        var avatar = Avatar();
        using var state = new PhotoshootState();
        Arrange(state, avatar);
        void Store(string folder, string blueprint, string objectId, float zoom)
        {
            state.Zoom = zoom;
            var setup = PhotoshootSetup.From(state, avatar);
            setup.blueprintId = blueprint;
            setup.objectId = objectId;
            PhotoshootSetupStore.Save(Root + "/" + folder + "/" + PhotoshootSetupStore.FileName, setup);
        }
        Store("A", "", "GlobalObjectId_V1-2-aaa-1-0", 1f);
        Store("B", "avtr_b", "GlobalObjectId_V1-2-bbb-2-0", 2f);

        Assert.That(PhotoshootSetupStore.Find(Root, "", "GlobalObjectId_V1-2-aaa-1-0"), Is.EqualTo(Root + "/A/photoshoot.json"));
        Assert.That(PhotoshootSetupStore.Find(Root, "avtr_b", "GlobalObjectId_V1-2-other-0-0"), Is.EqualTo(Root + "/B/photoshoot.json"),
            "the blueprint id finds it from a copy of the avatar elsewhere");
        Assert.That(PhotoshootSetupStore.Find(Root, "avtr_a", "GlobalObjectId_V1-2-aaa-1-0"), Is.EqualTo(Root + "/A/photoshoot.json"),
            "an avatar uploaded since finds the setup saved before it had a blueprint id");
        Assert.That(PhotoshootSetupStore.Find(Root, "avtr_c", "GlobalObjectId_V1-2-bbb-2-0"), Is.Null,
            "another VRChat avatar never takes a setup of an avatar with its own blueprint id");
        Assert.That(PhotoshootSetupStore.Load(Root + "/B/photoshoot.json").zoom, Is.EqualTo(2f));

        string text = File.ReadAllText(Path.Combine(Path.GetDirectoryName(Application.dataPath), Root, "B", "photoshoot.json"));
        StringAssert.Contains("\n    \"zoom\": 2.0", text.Replace("\r\n", "\n"), "readable, one value a line");
        Assert.That(AssetDatabase.LoadAssetAtPath<TextAsset>(Root + "/B/photoshoot.json"), Is.Not.Null, "an asset of the project");
    }

    [Test]
    public void TheUsersOwnPoseAndBackgroundTravelWithTheSetup()
    {
        var avatar = Avatar();
        // A pose and a picture of the user's own, in their (here temporary) library.
        var clip = new AnimationClip();
        owned.Add(clip);
        AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve("", typeof(Animator), "Spine Front-Back"), AnimationCurve.Constant(0f, 1f, .4f));
        Directory.CreateDirectory(PhotoshootLibrary.UserFolder("Poses"));
        string poseFile = Path.Combine(PhotoshootLibrary.UserFolder("Poses"), "Lean.json");
        PhotoshootPoses.Write(clip, poseFile);
        var picture = new Texture2D(4, 4);
        owned.Add(picture);
        string pictureFile = Path.Combine(library, "Beach.png");
        Directory.CreateDirectory(library);
        File.WriteAllBytes(pictureFile, picture.EncodeToPNG());
        string background = PhotoshootBackgrounds.Add(pictureFile);

        using var state = new PhotoshootState();
        state.EnsureCatalog(avatar);
        state.BodyPoseIndex = state.Catalog.bodyPoses.FindIndex(o => o.custom && o.assetPath == poseFile);
        state.BackgroundIndex = state.Catalog.backgrounds.FindIndex(o => o.custom && o.assetPath == background);
        Assert.That(state.BodyPoseIndex, Is.GreaterThan(0));
        Assert.That(state.BackgroundIndex, Is.GreaterThan(0));
        const string path = Root + "/Mine/" + PhotoshootSetupStore.FileName;
        PhotoshootSetupStore.Save(path, PhotoshootSetup.From(state, avatar));
        var stored = PhotoshootSetupStore.Load(path);
        Assert.That((stored.pose, stored.poseInLibrary, stored.poseCopy), Is.EqualTo(("Lean.json", true, "photoshoot pose.json")));
        Assert.That((stored.background, stored.backgroundInLibrary, stored.backgroundCopy), Is.EqualTo(("Beach.png", true, "photoshoot background.png")));

        // Another computer: an empty library.
        PhotoshootPoses.Remove(poseFile);
        PhotoshootBackgrounds.Remove(background);
        Assert.That(PhotoshootPoses.Files(), Is.Empty);

        using var there = new PhotoshootState();
        string missing = stored.ApplyTo(there, avatar, PhotoshootSetupStore.CopiesFolder(path));

        Assert.That(missing, Is.Null);
        Assert.That(Path.GetFileName(there.Catalog.bodyPoses[there.BodyPoseIndex].assetPath), Is.EqualTo("Lean.json"), "the pose is back in the library, under its name");
        Assert.That(there.Catalog.bodyPoses[there.BodyPoseIndex].custom, Is.True);
        Assert.That(there.Catalog.backgrounds[there.BackgroundIndex].custom, Is.True, "the background is back in the library");
        Assert.That(Path.GetFileName(there.Catalog.backgrounds[there.BackgroundIndex].assetPath), Is.EqualTo("Beach.png"));

        // The pose chosen again, then the default: the copy no longer needed goes.
        there.BodyPoseIndex = 0;
        var plain = PhotoshootSetup.From(there, avatar);
        PhotoshootSetupStore.Save(path, plain);
        Assert.That(PhotoshootSetupStore.Load(path).poseCopy, Is.Empty);
        Assert.That(File.Exists(Path.Combine(PhotoshootSetupStore.CopiesFolder(path), "photoshoot pose.json")), Is.False);
        Assert.That(File.Exists(Path.Combine(PhotoshootSetupStore.CopiesFolder(path), "photoshoot background.png")), Is.True);
    }

    [Test]
    public void AReadOnlyPictureIsKeptAndCanBeReplacedAtTheNextSave()
    {
        var avatar = Avatar();
        var picture = new Texture2D(4, 4);
        owned.Add(picture);
        Directory.CreateDirectory(library);
        string pictureFile = Path.Combine(library, "Beach.png");
        File.WriteAllBytes(pictureFile, picture.EncodeToPNG());
        string background = PhotoshootBackgrounds.Add(pictureFile);
        const string path = Root + "/ReadOnly/" + PhotoshootSetupStore.FileName;
        string copy = Path.Combine(PhotoshootSetupStore.CopiesFolder(path), "photoshoot background.png");
        File.SetAttributes(background, File.GetAttributes(background) | FileAttributes.ReadOnly);
        try
        {
            using var state = new PhotoshootState();
            state.EnsureCatalog(avatar);
            state.BackgroundIndex = state.Catalog.backgrounds.FindIndex(o => o.custom && o.assetPath == background);
            Assert.That(state.BackgroundIndex, Is.GreaterThan(0));
            PhotoshootSetupStore.Save(path, PhotoshootSetup.From(state, avatar));
            Assert.That(File.GetAttributes(copy) & FileAttributes.ReadOnly, Is.EqualTo((FileAttributes)0), "the project's copy can be replaced");
            // A copy an earlier version left read-only.
            File.SetAttributes(copy, File.GetAttributes(copy) | FileAttributes.ReadOnly);
            Assert.DoesNotThrow(() => PhotoshootSetupStore.Save(path, PhotoshootSetup.From(state, avatar)));
            Assert.That(File.GetAttributes(background) & FileAttributes.ReadOnly, Is.EqualTo(FileAttributes.ReadOnly), "the user's own file stays as it was");
        }
        finally
        {
            foreach (string file in new[] { background, copy })
                if (File.Exists(file)) File.SetAttributes(file, FileAttributes.Normal);
        }
    }

    [Test]
    public void WhatIsGoneIsSaidAndTheRestComesBack()
    {
        var avatar = Avatar();
        using var state = new PhotoshootState();
        Arrange(state, avatar);
        var setup = PhotoshootSetup.From(state, avatar);
        setup.pose = "Packages/orbiters.toolkit/Editor/Photoshoot/BodyPoses/gone_pose.anim";
        setup.poseGuid = "00000000000000000000000000000000";
        setup.light = "Moonlight that never was";

        using var back = new PhotoshootState();
        string missing = setup.ApplyTo(back, avatar);

        StringAssert.Contains("the pose gone_pose", missing);
        StringAssert.Contains("the light Moonlight that never was", missing);
        Assert.That(back.BodyPoseIndex, Is.EqualTo(0), "the default pose");
        Assert.That(back.Zoom, Is.EqualTo(2.5f).Within(1e-5f), "the framing is back");
    }
}
