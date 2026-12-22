using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Orbiters.Toolkit.Editor.VRChat.Attachments;
using Orbiters.Toolkit.VRChat;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using VRC.SDK3.Avatars.Components;
using VRC.SDK3.Dynamics.Contact.Components;
using Object = UnityEngine.Object;

// Item settings (Jacket.settings.json beside Jacket.prefab): offered on a placed item's card, read back from the item,
// applied in place, and checked against the prefab for the publishing window.
public sealed class ItemSettingsTests
{
    private string folder;
    private Scene scene;
    private GameObject prefab, placed;
    private Material red, blue;

    private const string Settings = @"{
    ""schema"": 1,
    ""settings"": [
        { ""label"": ""Hood"", ""type"": ""toggle"", ""on"": { ""show"": [""Hood""] } },
        { ""label"": ""Style"", ""type"": ""choice"", ""choices"": [
            { ""label"": ""Long"", ""show"": [""Long""] },
            { ""label"": ""Short"", ""show"": [""Short""], ""picture"": ""Pictures/short.png"" }
        ] },
        { ""label"": ""Colour"", ""type"": ""choice"", ""choices"": [
            { ""label"": ""Red"", ""materials"": [{ ""renderer"": ""Body"", ""slot"": 0, ""material"": ""Materials/Red.mat"" }] },
            { ""label"": ""Blue"", ""materials"": [{ ""renderer"": ""Body"", ""slot"": 0, ""material"": ""Materials/Blue.mat"" }] }
        ] },
        { ""label"": ""Fit"", ""type"": ""choice"", ""choices"": [
            { ""label"": ""Regular"", ""blendshapes"": [{ ""renderer"": ""Skin"", ""name"": ""Slim"", ""weight"": 0 }] },
            { ""label"": ""Slim"", ""blendshapes"": [{ ""renderer"": ""Skin"", ""name"": ""Slim"", ""weight"": 100 }] }
        ] }
    ]
}";

    [SetUp] public void SetUp()
    {
        folder = "Assets/__Item settings test " + System.Guid.NewGuid().ToString("N").Substring(0, 8);
        AssetDatabase.CreateFolder("Assets", folder.Substring("Assets/".Length));
        AssetDatabase.CreateFolder(folder, "Materials");
        AssetDatabase.CreateFolder(folder, "Pictures");
        var shader = Shader.Find("Standard");
        red = new Material(shader) { name = "Red" };
        blue = new Material(shader) { name = "Blue" };
        AssetDatabase.CreateAsset(red, folder + "/Materials/Red.mat");
        AssetDatabase.CreateAsset(blue, folder + "/Materials/Blue.mat");
        var picture = new Texture2D(4, 4);
        File.WriteAllBytes(folder + "/Pictures/short.png", picture.EncodeToPNG());
        Object.DestroyImmediate(picture);
        AssetDatabase.ImportAsset(folder + "/Pictures/short.png");

        var mesh = new Mesh { name = "Skin", vertices = new[] { Vector3.zero, Vector3.right, Vector3.up }, triangles = new[] { 0, 1, 2 } };
        mesh.AddBlendShapeFrame("Slim", 100f, new[] { Vector3.zero, Vector3.left * .1f, Vector3.zero }, null, null);
        AssetDatabase.CreateAsset(mesh, folder + "/Skin.asset");

        var root = new GameObject("Jacket");
        new GameObject("Hood").transform.SetParent(root.transform);
        new GameObject("Long").transform.SetParent(root.transform);
        new GameObject("Short").transform.SetParent(root.transform);
        var body = new GameObject("Body");
        body.transform.SetParent(root.transform);
        body.AddComponent<MeshFilter>();
        body.AddComponent<MeshRenderer>().sharedMaterial = red;
        var skin = new GameObject("Skin");
        skin.transform.SetParent(root.transform);
        skin.AddComponent<SkinnedMeshRenderer>().sharedMesh = mesh;
        prefab = PrefabUtility.SaveAsPrefabAsset(root, folder + "/Jacket.prefab");
        Object.DestroyImmediate(root);
        File.WriteAllText(ItemSettings.PathFor(folder + "/Jacket.prefab"), Settings);
        AssetDatabase.ImportAsset(ItemSettings.PathFor(folder + "/Jacket.prefab"));

        // Placed on an avatar as My Avatar places it: a copy that remembers its prefab.
        scene = EditorSceneManager.NewPreviewScene();
        placed = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
        var attachment = placed.AddComponent<OrbitersAttachment>();
        attachment.source = AssetDatabase.AssetPathToGUID(folder + "/Jacket.prefab");
        attachment.variant = folder + "/Jacket.prefab";
    }

    [TearDown] public void TearDown()
    {
        if (placed != null) Object.DestroyImmediate(placed);
        EditorSceneManager.ClosePreviewScene(scene);
        AssetDatabase.DeleteAsset(folder);
    }

    private AttachmentOption Setting(string label) => AttachmentHooks.Options(placed).Single(o => o.Label == label);

    [Test] public void TheCardOffersTheSettingsAndReadsThemBackFromTheItem()
    {
        var labels = AttachmentHooks.Options(placed).Select(o => o.Label).ToList();
        CollectionAssert.IsSubsetOf(new[] { "Hood", "Style", "Colour", "Fit" }, labels);
        var hood = Setting("Hood");
        Assert.IsTrue(hood.IsToggle);
        CollectionAssert.AreEqual(new[] { "Off", "On" }, hood.Choices);
        Assert.AreEqual(1, hood.Current, "The hood is shown: on");
        hood.Choose(0);
        Assert.IsFalse(placed.transform.Find("Hood").gameObject.activeSelf);
        Assert.AreEqual(0, Setting("Hood").Current);

        var colour = Setting("Colour");
        Assert.IsFalse(colour.IsToggle);
        Assert.AreEqual(0, colour.Current, "Red is on the body");
        colour.Choose(1);
        Assert.AreEqual(blue, placed.transform.Find("Body").GetComponent<Renderer>().sharedMaterial);
        Assert.AreEqual(1, Setting("Colour").Current);

        var skin = placed.transform.Find("Skin").GetComponent<SkinnedMeshRenderer>();
        Setting("Fit").Choose(1);
        Assert.AreEqual(100f, skin.GetBlendShapeWeight(0));
        Assert.AreEqual(1, Setting("Fit").Current);
    }

    [Test] public void AChoicesOptionsTakeTurnsShowingTheirObjects()
    {
        var style = Setting("Style");
        Assert.AreEqual(-1, style.Current, "Both shown: neither option holds");
        style.Choose(1);
        Assert.IsTrue(placed.transform.Find("Short").gameObject.activeSelf);
        Assert.IsFalse(placed.transform.Find("Long").gameObject.activeSelf, "What another option shows is hidden");
        Assert.AreEqual(1, Setting("Style").Current);
        Assert.IsNotNull(Setting("Style").ChoicePictures[1], "The option's picture, beside the file");
        Assert.IsNull(Setting("Style").ChoicePictures[0]);
    }

    [Test] public void TheChecksSayWhatIsWrongAndAPackageGetsTheAssetsTheSettingsUse()
    {
        string path = ItemSettings.PathFor(folder + "/Jacket.prefab");
        var problems = new List<string>();
        var definition = ItemSettings.Read(path, prefab, problems);
        CollectionAssert.IsEmpty(problems);
        CollectionAssert.AreEquivalent(new[] { folder + "/Pictures/short.png", folder + "/Materials/Red.mat", folder + "/Materials/Blue.mat" },
            ItemSettings.AssetsOf(path, definition));

        File.WriteAllText(path, @"{ ""settings"": [
            { ""label"": ""Hood"", ""type"": ""toggle"", ""on"": { ""show"": [""Hod""] } },
            { ""label"": ""Hood"", ""type"": ""choice"", ""choices"": [ { ""label"": ""A"", ""materials"": [{ ""renderer"": ""Body"", ""slot"": 3, ""material"": ""Materials/Green.mat"" }] } ] },
            { ""label"": ""Fit"", ""type"": ""choice"", ""choices"": [ { ""label"": ""A"" }, { ""label"": ""B"", ""blendshapes"": [{ ""renderer"": ""Skin"", ""name"": ""Wide"", ""weight"": 50 }] } ] }
        ] }");
        problems.Clear();
        ItemSettings.Read(path, prefab, problems);
        string all = string.Join("\n", problems);
        StringAssert.Contains("no object \"Hod\"", all);
        StringAssert.Contains("two settings have this label", all);
        StringAssert.Contains("needs at least two options", all);
        StringAssert.Contains("no material slot 3", all);
        StringAssert.Contains("no material at Materials/Green.mat", all);
        StringAssert.Contains("no blendshape \"Wide\"", all);

        File.WriteAllText(path, "{ not json");
        problems.Clear();
        Assert.IsNull(ItemSettings.Read(path, prefab, problems));
        StringAssert.Contains("not valid JSON", problems.Single());
    }

    [Test] public void AssetPathsAreBesideTheFileUnderAssetsOrByGuid()
    {
        string path = folder + "/Jacket.settings.json";
        Assert.AreEqual(folder + "/Materials/Red.mat", ItemSettings.AssetPath(path, "Materials/Red.mat"));
        Assert.AreEqual("Assets/Other/Red.mat", ItemSettings.AssetPath(path, "Assets/Other/Red.mat"));
        Assert.AreEqual(folder + "/Materials/Red.mat", ItemSettings.AssetPath(path, "guid:" + AssetDatabase.AssetPathToGUID(folder + "/Materials/Red.mat")));
        Assert.AreEqual("Assets/Shared/Red.mat", ItemSettings.AssetPath(path, "../Shared/Red.mat"));
    }
    // ---- Capabilities (heldInHand, fitToBody, keepOne; ItemSettings.Fit.cs) ----

    // A prop with a receiver made for an avatar whose eyes are 1.6 m up, and its settings file.
    private (GameObject prefab, string settingsPath) Prop(string name, string json)
    {
        var root = new GameObject(name);
        var receiver = new GameObject("Receiver").AddComponent<VRCContactReceiver>();
        receiver.transform.SetParent(root.transform);
        receiver.transform.localPosition = new Vector3(0, .95f, 0);
        receiver.shapeType = VRC.Dynamics.ContactBase.ShapeType.Capsule;
        receiver.radius = .45f;
        receiver.height = 2.3f;
        receiver.parameter = "Prop/Hit";
        receiver.collisionTags = new List<string> { "PropTag" };
        string prefabPath = folder + "/" + name + ".prefab";
        var saved = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
        Object.DestroyImmediate(root);
        string settingsPath = ItemSettings.PathFor(prefabPath);
        File.WriteAllText(settingsPath, json);
        AssetDatabase.ImportAsset(settingsPath);
        return (saved, settingsPath);
    }

    private GameObject Place(GameObject prefabAsset, Transform parent)
    {
        var copy = (GameObject)PrefabUtility.InstantiatePrefab(prefabAsset, scene);
        copy.transform.SetParent(parent, false);
        var attachment = copy.AddComponent<OrbitersAttachment>();
        attachment.source = AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(prefabAsset));
        attachment.variant = AssetDatabase.GetAssetPath(prefabAsset);
        return copy;
    }

    [Test] public void AnItemThatDeclaresNothingIsLeftAsItIs()
    {
        Assert.IsFalse(AttachmentHooks.Fits(prefab), "Settings alone: nothing is fitted");
        var avatar = new GameObject("Avatar");
        SceneManager.MoveGameObjectToScene(avatar, scene);
        placed.transform.SetParent(avatar.transform, false);
        var before = placed.GetComponentsInChildren<Transform>(true).Select(t => (t.name, t.localPosition, t.localScale)).ToList();
        AttachmentHooks.Prepare(placed, avatar.transform);
        CollectionAssert.AreEqual(before, placed.GetComponentsInChildren<Transform>(true).Select(t => (t.name, t.localPosition, t.localScale)).ToList());
        Assert.AreEqual(0, ItemSettings.KeepOne(avatar));
    }

    [Test] public void AContactFittedToTheBodyGrowsWithTheAvatarsEyes()
    {
        var (prop, _) = Prop("Prop", @"{ ""schema"": 1, ""fitToBody"": [""Receiver""] }");
        Assert.IsTrue(AttachmentHooks.Fits(prop), "It declares a fit: its package needs the Toolkit");
        var avatar = new GameObject("Tall avatar");
        SceneManager.MoveGameObjectToScene(avatar, scene);
        avatar.transform.position = new Vector3(5, 0, 0);
        avatar.AddComponent<VRCAvatarDescriptor>().ViewPosition = new Vector3(0, 3.2f, 0);
        var copy = Place(prop, avatar.transform);
        AttachmentHooks.Prepare(copy, avatar.transform);
        var receiver = copy.GetComponentInChildren<VRCContactReceiver>();
        Assert.AreEqual(.9f, receiver.radius, 1e-4f, "Twice the reference eyes: twice the radius");
        Assert.AreEqual(4.6f, receiver.height, 1e-4f);
        Assert.AreEqual(Vector3.zero, receiver.position);
        Assert.AreEqual(new Vector3(5, 1.9f, 0).ToString("F3"), receiver.transform.position.ToString("F3"), "Upright from the avatar's feet, twice as high");
    }

    [Test] public void AnUploadKeepsOneOfTheSameContactsTheFirstShown()
    {
        var (a, _) = Prop("Prop A", @"{ ""schema"": 1, ""keepOne"": [""Receiver""] }");
        var (b, _) = Prop("Prop B", @"{ ""schema"": 1, ""keepOne"": [""Receiver""] }");
        var avatar = new GameObject("Avatar");
        SceneManager.MoveGameObjectToScene(avatar, scene);
        var first = Place(a, avatar.transform);
        var second = Place(b, avatar.transform);
        first.SetActive(false);
        Assert.AreEqual(1, ItemSettings.KeepOne(avatar), "Two items doing the same: one left out");
        Assert.IsNull(first.GetComponentInChildren<VRCContactReceiver>(true), "The hidden one goes");
        Assert.IsNotNull(second.GetComponentInChildren<VRCContactReceiver>(true), "The shown one stays");

        // A contact doing something else (another parameter) is never touched.
        var (c, _) = Prop("Prop C", @"{ ""schema"": 1, ""keepOne"": [""Receiver""] }");
        var third = Place(c, avatar.transform);
        third.GetComponentInChildren<VRCContactReceiver>().parameter = "Other/Hit";
        Assert.AreEqual(0, ItemSettings.KeepOne(avatar));
        Assert.IsNotNull(third.GetComponentInChildren<VRCContactReceiver>(true));
    }

    // Whatever the order they were added in, an upload never loses its only working contact, and of two that work the first stays.
    [Test] public void OnlyAContactThatWorksOverTheSamePlaceMakesAnotherGo()
    {
        var (a, _) = Prop("Prop A", @"{ ""schema"": 1, ""keepOne"": [""Receiver""] }");
        var (b, _) = Prop("Prop B", @"{ ""schema"": 1 }");
        var (c, _) = Prop("Prop C", @"{ ""schema"": 1, ""keepOne"": [""Receiver""] }");
        var avatar = new GameObject("Avatar");
        SceneManager.MoveGameObjectToScene(avatar, scene);
        VRCContactReceiver Of(GameObject item) => item.GetComponentInChildren<VRCContactReceiver>(true);
        var working = Place(a, avatar.transform);
        var other = Place(b, avatar.transform);

        Of(other).enabled = false;
        Assert.AreEqual(0, ItemSettings.KeepOne(avatar), "The other is disabled");
        Of(other).enabled = true;
        other.tag = "EditorOnly";
        Assert.AreEqual(0, ItemSettings.KeepOne(avatar), "The other is left out of uploads");
        other.tag = "Untagged";
        other.transform.localPosition = new Vector3(3, 0, 0);
        Assert.AreEqual(0, ItemSettings.KeepOne(avatar), "The other is somewhere else");
        other.transform.localPosition = Vector3.zero;
        Of(other).radius = .01f;
        Assert.AreEqual(0, ItemSettings.KeepOne(avatar), "The other is much smaller");
        Of(other).radius = .45f;
        Of(other).transform.localRotation = Quaternion.Euler(10, 0, 0);
        Assert.AreEqual(0, ItemSettings.KeepOne(avatar), "The other is tilted");
        Of(other).transform.localRotation = Quaternion.identity;
        // Whatever else it stores: what it lets in (SDK 3.8.1 on), its threshold.
        using (var stored = new SerializedObject(Of(other)))
        {
            var lets = stored.FindProperty("contentTypes");
            if (lets != null)
            {
                int all = lets.intValue;
                lets.intValue = 1; stored.ApplyModifiedPropertiesWithoutUndo();
                Assert.AreEqual(0, ItemSettings.KeepOne(avatar), "The other lets in something else");
                lets.intValue = all; stored.ApplyModifiedPropertiesWithoutUndo();
            }
        }
        Of(other).minVelocity = 50;
        Assert.AreEqual(0, ItemSettings.KeepOne(avatar), "The other needs a faster hit");
        Of(other).minVelocity = Of(working).minVelocity;
        Of(other).radius = .46f;
        Assert.AreEqual(1, ItemSettings.KeepOne(avatar), "The other works over the same place");
        Assert.IsNull(Of(working));
        Assert.IsNotNull(Of(other));

        Object.DestroyImmediate(other);
        Object.DestroyImmediate(working);
        var first = Place(a, avatar.transform);
        var second = Place(c, avatar.transform);
        Assert.AreEqual(1, ItemSettings.KeepOne(avatar));
        Assert.IsNotNull(Of(first), "Both work: the first stays");
        Assert.IsNull(Of(second));
    }

    [Test] public void TheChecksRefuseNumbersAndAnchorsThatCannotPlaceAnItem()
    {
        var (prop, path) = Prop("Prop", @"{ ""schema"": 1,
            ""heldInHand"": { ""object"": ""Receiver"", ""handLength"": 0.09, ""grip"": [""oops"", false, null],
                ""desktop"": { ""object"": ""Receiver"", ""fromEyes"": [1e30, 0, 0] } },
            ""settings"": [ { ""label"": ""Aim"", ""type"": ""toggle"", ""on"": { ""controllers"": [{ ""object"": ""."", ""controller"": ""Left.controller"" }] } } ] }");
        var root = PrefabUtility.LoadPrefabContents(AssetDatabase.GetAssetPath(prop));
        var hold = root.transform.Find("Receiver").gameObject.AddComponent<VRC.SDK3.Dynamics.Constraint.Components.VRCParentConstraint>();
        for (int i = 0; i < 3; i++) hold.Sources.Add(new VRC.Dynamics.VRCConstraintSource(null, 1, Vector3.zero, Vector3.zero));
        PrefabUtility.SaveAsPrefabAsset(root, AssetDatabase.GetAssetPath(prop));
        PrefabUtility.UnloadPrefabContents(root);
        prop = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GetAssetPath(prop));
        var problems = new List<string>();
        Assert.IsNotNull(ItemSettings.Read(path, prop, problems));
        string all = string.Join("\n", problems);
        StringAssert.Contains("heldInHand: \"grip\" is three numbers in metres, each between -2 and 2.", all);
        StringAssert.Contains("heldInHand › desktop: \"fromEyes\" is three numbers in metres, each between -2 and 2.", all);
        StringAssert.Contains("heldInHand › desktop: \"object\" is an anchor of its own, beside Receiver", all);
        StringAssert.Contains("Aim: every option names the controller the prefab's root plays with it (missing in Off).", all);
    }

    [Test] public void TheChecksRefuseOptionsAndPlacementsThatCannotWork()
    {
        var (prop, path) = Prop("Prop", @"{ ""schema"": 1,
            ""heldInHand"": { ""object"": ""Receiver"", ""handLength"": ""0.09"", ""grip"": ""bad"", ""desktop"": { ""fromEyes"": [0, 0, 1] } },
            ""settings"": [
                { ""label"": ""Same"", ""type"": ""toggle"", ""on"": { ""controllers"": [{ ""object"": ""."", ""controller"": ""Right.controller"" }] },
                  ""off"": { ""controllers"": [{ ""object"": """", ""controller"": ""Right.controller"" }] } },
                { ""label"": ""Twice"", ""type"": ""toggle"", ""on"": { ""controllers"": [{ ""object"": ""."", ""controller"": ""Left.controller"" }, { ""object"": ""."", ""controller"": ""Right.controller"" }] },
                  ""off"": { ""controllers"": [{ ""object"": ""."", ""controller"": ""Right.controller"" }] } } ] }");
        var problems = new List<string>();
        Assert.IsNotNull(ItemSettings.Read(path, prop, problems));
        string all = string.Join("\n", problems);
        StringAssert.Contains("heldInHand: \"handLength\" is a number, without quotes.", all);
        StringAssert.Contains("heldInHand: \"grip\" is three numbers in metres", all);
        StringAssert.Contains("heldInHand › desktop: \"object\" names the anchor", all);
        StringAssert.Contains("Same: Off and On name the same controller", all);
        StringAssert.Contains("Twice › On: names more than one controller for the prefab's root.", all);
    }

    [Test] public void TheChecksSayWhatADeclarationGetsWrong()
    {
        var (prop, path) = Prop("Prop", @"{ ""schema"": 1,
            ""heldInHand"": { ""object"": ""Receiver"", ""handLength"": 9, ""grip"": [1, 2], ""scaleWithHand"": [""Nothing""] },
            ""fitToBody"": [""../Jacket""], ""keepOne"": [""""], ""keepAll"": [""Receiver""],
            ""settings"": [ { ""label"": ""Hand"", ""type"": ""choice"", ""choices"": [
                { ""label"": ""Right"", ""controllers"": [{ ""object"": ""Receiver"", ""controller"": ""Missing.controller"" }], ""colour"": ""red"" },
                { ""label"": ""Left"" } ] } ] }");
        var problems = new List<string>();
        Assert.IsNotNull(ItemSettings.Read(path, prop, problems));
        string all = string.Join("\n", problems);
        StringAssert.Contains("\"keepAll\" is not something an item can declare here", all);
        StringAssert.Contains("an option has \"colour\" is not something an item can declare", all);
        StringAssert.Contains("heldInHand: Receiver needs a VRC Parent Constraint with 2 sources", all);
        StringAssert.Contains("\"handLength\" is the length in metres", all);
        StringAssert.Contains("\"grip\" is three numbers", all);
        StringAssert.Contains("heldInHand: no object \"Nothing\" below Prop.", all);
        StringAssert.Contains("fitToBody: no object \"../Jacket\" below Prop.", all, "Never outside the item's own objects");
        StringAssert.Contains("keepOne: no object \"\" below Prop.", all);
        StringAssert.Contains("no animator controller at Missing.controller", all);
        StringAssert.Contains("Receiver has no VRCFury Full Controller", all);
    }
}
