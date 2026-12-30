using System.IO;
using NUnit.Framework;
using Orbiters.Toolkit.Storage;

namespace Orbiters.Toolkit.Editor.Tests
{
    /// <summary>A new file taking an old one's place: the old one is never lost before the new one is there.</summary>
    public sealed class PutInPlaceTests
    {
        private string folder, path, temp;

        [SetUp] public void SetUp()
        {
            folder = Path.Combine(Path.GetTempPath(), "OrbitersPutInPlace-" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            path = Path.Combine(folder, "a.bin"); temp = path + ".tmp";
            File.WriteAllText(path, "old"); File.WriteAllText(temp, "new");
        }

        [TearDown] public void TearDown() => Directory.Delete(folder, true);

        [Test] public void ANewerFileOnItsWayKeepsThisOneOut()
        {
            Assert.That(SafePaths.PutInPlace(temp, path, new object(), () => false), Is.False);
            Assert.That(File.ReadAllText(path), Is.EqualTo("old"));
            Assert.That(File.Exists(temp), Is.True, "the caller's to delete");
        }

        [Test] public void AFileHeldThroughoutStaysWholeAndTheNewOneToo()
        {
            if (UnityEngine.Application.platform != UnityEngine.RuntimePlatform.WindowsEditor) Assert.Ignore("Only Windows refuses it.");
            using (new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
                Assert.That(() => SafePaths.PutInPlace(temp, path), Throws.InstanceOf<IOException>().Or.InstanceOf<System.UnauthorizedAccessException>());
            Assert.That(File.ReadAllText(path), Is.EqualTo("old"));
            Assert.That(File.ReadAllText(temp), Is.EqualTo("new"));
        }

        [Test] public void TheOldFileComesBackWhenTheProgramEndedBetweenTheTwoMoves()
        {
            File.Move(path, path + ".previous");
            SafePaths.TakeBack(path);
            Assert.That(File.ReadAllText(path), Is.EqualTo("old"));
            File.WriteAllText(path + ".previous", "older");
            SafePaths.TakeBack(path);
            Assert.That(File.ReadAllText(path), Is.EqualTo("old"), "a file that is there is not touched");
            SafePaths.DeleteForGood(path);
            SafePaths.TakeBack(path);
            Assert.That(File.Exists(path), Is.False, "deleted for good");
        }
    }
}
