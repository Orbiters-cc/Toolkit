using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Orbiters.Toolkit.Editor.Photoshoot;
using Orbiters.Toolkit.Editor.Studio;
using UnityEngine;

// The builds kept for Orbiters - N4N0's studio: one per avatar and platform, the newest, with what it was built from, in a
// small folder of the project's Library; and the photoshoot's assets as a player (no asset database) reads them.
public sealed class StudioBuildCopiesTests
{
    private string project;

    [SetUp] public void SetUp() => project = Path.Combine(Path.GetTempPath(), "OrbitersStudioCopies-" + Guid.NewGuid().ToString("N"));

    [TearDown]
    public void TearDown()
    {
        if (Directory.Exists(project)) Directory.Delete(project, true);
    }

    private string Bundle(string name, string text)
    {
        Directory.CreateDirectory(Path.Combine(project, "Temp"));
        string path = Path.Combine(project, "Temp", name);
        File.WriteAllText(path, text);
        return path;
    }

    private StudioBuildCopies.Build Build(string bundle, string blueprint, string platform = "pc", DateTime? when = null) => new StudioBuildCopies.Build
    {
        BundlePath = bundle, AvatarName = "Ultirex", BlueprintId = blueprint, ObjectId = "GlobalObjectId_V1-2-abc-123-0", Scene = "Assets/Avatar.unity",
        HierarchyPath = "Ultirex", Platform = platform, UnityVersion = "2022.3.22f1", When = when ?? DateTime.UtcNow,
        Sources = new List<StudioBuildCopies.Source> { new StudioBuildCopies.Source { path = "Assets/Avatar.unity", full = "C:/x/Assets/Avatar.unity", bytes = 12, modified = 1700000000000 } },
    };

    [Test]
    public void ABuildIsKeptWithWhatItIsAndWhatItWasBuiltFrom()
    {
        StudioBuildCopies.Keep(project, Build(Bundle("a.vrca", "first build"), "avtr_1111"), background: false).Wait();
        var kept = StudioBuildCopies.Read(StudioBuildCopies.Folder(project));
        Assert.AreEqual(1, kept.Count);
        var entry = kept[0].entry;
        Assert.AreEqual("avtr_1111-pc.vrca", entry.bundle);
        Assert.AreEqual("first build", File.ReadAllText(Path.Combine(StudioBuildCopies.Folder(project), entry.bundle)));
        Assert.AreEqual(11, entry.bundleBytes);
        Assert.AreEqual("6d53a5f4c2ea0e1b2a92c5f1ba0d01c1ad0d61ad9f8d4ec6f9d6c58e0c5ba3d9".Length, entry.bundleSha256.Length);
        Assert.AreEqual("2022.3.22f1", entry.unityVersion);
        Assert.AreEqual("Assets/Avatar.unity", entry.scene);
        Assert.AreEqual(1, entry.sources.Count);
        Assert.AreEqual(1700000000000, entry.sources[0].modified);
    }

    [Test]
    public void EachSourceIsKeptWithItsContentsHash()
    {
        // Unity saves some assets again after a build with the same bytes: N4N0 compares their content, not only their time.
        string scene = Bundle("Avatar.unity", "scene text"), large = Bundle("Big.asset", "0123456789");
        var build = Build(Bundle("a.vrca", "first build"), "avtr_1111");
        build.Sources = new List<StudioBuildCopies.Source>
        {
            new StudioBuildCopies.Source { path = "Assets/Avatar.unity", full = scene.Replace('\\', '/'), bytes = 10, modified = Modified(scene) },
            new StudioBuildCopies.Source { path = "Assets/Gone.mat", full = Path.Combine(project, "Gone.mat"), bytes = 3, modified = 1700000000000 },
            new StudioBuildCopies.Source { path = "Assets/Big.asset", full = large, bytes = StudioBuildCopies.MaxHashedBytes + 1, modified = 1700000000000 },
        };
        StudioBuildCopies.Keep(project, build, background: false).Wait();
        var sources = StudioBuildCopies.Read(StudioBuildCopies.Folder(project))[0].entry.sources;
        Assert.AreEqual("9a2fc9f2e93c2c3bd1d4bb4ba2d7bd78cae3f84ee3bd8fbd73ae6ab1fbcd8e04".Length, sources[0].sha256.Length);
        using (var sha = System.Security.Cryptography.SHA256.Create())
            Assert.AreEqual(BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(scene))).Replace("-", "").ToLowerInvariant(), sources[0].sha256);
        Assert.AreEqual("", sources[1].sha256, "a file gone since has no hash");
        Assert.AreEqual("", sources[2].sha256, "a large file is compared by size and time only");
    }

    private static long Modified(string path) => new DateTimeOffset(File.GetLastWriteTimeUtc(path)).ToUnixTimeMilliseconds();

    // A file saved again after the build with the same size (a material edited before its hash was read): its hash would
    // say the build used the new bytes. Only a file still as the build recorded it gets a hash.
    [Test]
    public void ASourceSavedSinceTheBuildGetsNoHashEvenAtTheSameSize()
    {
        string scene = Bundle("Avatar.unity", "scene text");
        var recorded = new StudioBuildCopies.Source { path = "Assets/Avatar.unity", full = scene, bytes = 10, modified = Modified(scene) };
        Assert.AreEqual(64, StudioBuildCopies.HashOf(recorded).Length, "as built: hashed");
        File.WriteAllText(scene, "other text");
        File.SetLastWriteTimeUtc(scene, File.GetLastWriteTimeUtc(scene).AddSeconds(5));
        Assert.AreEqual("", StudioBuildCopies.HashOf(recorded), "same size, other bytes, saved since: no hash");
    }

    // Two builds of one avatar, the second finishing being kept first: the older one must not take its place.
    [Test]
    public void AnOlderBuildKeptLastNeverReplacesANewerOne()
    {
        var t = new DateTime(2026, 12, 10, 12, 0, 0, DateTimeKind.Utc);
        StudioBuildCopies.Keep(project, Build(Bundle("new.vrca", "newer build"), "avtr_1111", "pc", t.AddMinutes(1)), background: false).Wait();
        StudioBuildCopies.Keep(project, Build(Bundle("old.vrca", "older build"), "avtr_1111", "pc", t), background: false).Wait();
        var kept = StudioBuildCopies.Read(StudioBuildCopies.Folder(project));
        Assert.AreEqual(1, kept.Count);
        Assert.AreEqual("newer build", File.ReadAllText(Path.Combine(StudioBuildCopies.Folder(project), "avtr_1111-pc.vrca")));
        StringAssert.StartsWith("2026-12-10T12:01", kept[0].entry.built);
        Assert.IsEmpty(Directory.GetFiles(StudioBuildCopies.Folder(project), "*.tmp"), "the dropped copy is not left behind");
    }

    [Test]
    public void OnlyTheNewestBuildOfEachAvatarAndPlatformIsKept()
    {
        var t = new DateTime(2026, 12, 10, 12, 0, 0, DateTimeKind.Utc);
        StudioBuildCopies.Keep(project, Build(Bundle("a.vrca", "old pc"), "avtr_1111", "pc", t), background: false).Wait();
        StudioBuildCopies.Keep(project, Build(Bundle("b.vrca", "quest"), "avtr_1111", "android", t.AddMinutes(1)), background: false).Wait();
        StudioBuildCopies.Keep(project, Build(Bundle("c.vrca", "new pc"), "avtr_1111", "pc", t.AddMinutes(2)), background: false).Wait();
        // Never uploaded: kept under its object id.
        StudioBuildCopies.Keep(project, Build(Bundle("d.vrca", "no id yet"), ""), background: false).Wait();
        var kept = StudioBuildCopies.Read(StudioBuildCopies.Folder(project));
        CollectionAssert.AreEquivalent(new[] { "avtr_1111-pc.vrca", "avtr_1111-android.vrca", StudioBuildCopies.Key("", "GlobalObjectId_V1-2-abc-123-0", "pc") + ".vrca" },
            kept.Select(k => k.entry.bundle).ToArray());
        Assert.AreEqual("new pc", File.ReadAllText(Path.Combine(StudioBuildCopies.Folder(project), "avtr_1111-pc.vrca")));
        StringAssert.StartsWith("obj-", StudioBuildCopies.Key("", "GlobalObjectId_V1-2-abc-123-0", "pc"));
        // A blueprint ID that is not one is never a file name.
        StringAssert.StartsWith("obj-", StudioBuildCopies.Key("../evil", "x", "pc"));
    }

    [Test]
    public void TheFolderStaysSmall()
    {
        var t = new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc);
        for (int i = 0; i < StudioBuildCopies.MaxEntries + 3; i++)
            StudioBuildCopies.Keep(project, Build(Bundle("b" + i + ".vrca", "build " + i), "avtr_" + i.ToString("D4"), "pc", t.AddMinutes(i)), background: false).Wait();
        string folder = StudioBuildCopies.Folder(project);
        var kept = StudioBuildCopies.Read(folder);
        Assert.AreEqual(StudioBuildCopies.MaxEntries, kept.Count);
        Assert.IsFalse(kept.Any(k => k.entry.blueprintId == "avtr_0000"), "the oldest went");
        // A bundle without its .json, and a copy cut short long ago, go; one being written now stays.
        File.WriteAllText(Path.Combine(folder, "stray.vrca"), "x");
        string old = Path.Combine(folder, "cut.vrca.1234.tmp");
        File.WriteAllText(old, "x");
        File.SetLastWriteTimeUtc(old, DateTime.UtcNow.AddHours(-2));
        string fresh = Path.Combine(folder, "now.vrca.5678.tmp");
        File.WriteAllText(fresh, "x");
        StudioBuildCopies.Prune(folder);
        Assert.IsFalse(File.Exists(Path.Combine(folder, "stray.vrca")));
        Assert.IsFalse(File.Exists(old));
        Assert.IsTrue(File.Exists(fresh));
        Assert.AreEqual(StudioBuildCopies.MaxEntries * 2 + 1, Directory.GetFiles(folder).Length);
    }

    [Test]
    public void APlayerNamesThingsAsTheEditorDoes()
    {
        var differ = new System.Collections.Generic.List<string>();
        foreach (string name in new[] { "bow", "hands_on_hips", "VictorySign", "m_lookAt", "kHello", "peace2", "TPose", "UIScale", "_private", "a_B", "Hand_On_Hip", "pose_2", "x1y2", "ABCdef", "Inter-Regular", "Noto Sans JP", "wave hello", "m_", "k", "__x", "OK_go" })
        {
            string editor = UnityEditor.ObjectNames.NicifyVariableName(name), player = PhotoshootAssets.NicifyLikeTheEditor(name);
            if (editor != player) differ.Add($"'{name}': editor '{editor}', player '{player}'");
        }
        Assert.IsEmpty(differ, string.Join("; ", differ));
    }
}
