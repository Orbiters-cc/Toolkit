using System.IO;
using System.Linq;
using NUnit.Framework;
using Orbiters.Toolkit.Editor.Photoshoot;
using UnityEditor;
using UnityEngine;

// N4N0's studio player reads a pose from an .anim file without Unity's importer: it must find the same values the editor
// samples, on every pose the Toolkit ships.
public sealed class PhotoshootAnimFileTests
{
    private const string Folder = "Packages/orbiters.toolkit/Editor/Photoshoot/BodyPoses";

    [Test]
    public void ThePlayerReadsEveryBuiltInPoseAsTheEditorDoes()
    {
        string[] files = Directory.GetFiles(Path.GetFullPath(Folder), "*.anim");
        Assert.That(files, Is.Not.Empty);
        foreach (string file in files)
        {
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(Folder + "/" + Path.GetFileName(file));
            var expected = AnimationUtility.GetCurveBindings(clip)
                .Where(b => b.type == typeof(Animator) || b.type == typeof(SkinnedMeshRenderer))
                .ToDictionary(b => b.path + "|" + b.type.Name + "|" + b.propertyName, b => AnimationUtility.GetEditorCurve(clip, b).Evaluate(0f));
            var pose = PhotoshootAnimFile.Read(file);
            var actual = pose.Values.ToDictionary(v => v.Path + "|" + v.Type.Name + "|" + v.Property, v => v.Value);

            Assert.That(pose.Humanoid, Is.EqualTo(clip.humanMotion), file);
            Assert.That(actual.Keys, Is.EquivalentTo(expected.Keys), file);
            foreach (var pair in expected) Assert.That(actual[pair.Key], Is.EqualTo(pair.Value).Within(1e-5f), file + " " + pair.Key);
        }
    }

    [Test]
    public void ABinaryAnimationSaysWhatToDo()
    {
        string file = Path.Combine(Path.GetTempPath(), "OrbitersAnimFile-" + System.Guid.NewGuid().ToString("N") + ".anim");
        File.WriteAllBytes(file, new byte[] { 0, 0, 0, 0x14, 1, 2, 3 });
        try
        {
            var ex = Assert.Throws<System.InvalidOperationException>(() => PhotoshootAnimFile.Read(file));
            StringAssert.Contains("Force Text", ex.Message);
        }
        finally { File.Delete(file); }
    }
}
