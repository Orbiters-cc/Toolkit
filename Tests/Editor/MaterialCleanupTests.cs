using System;
using System.IO;
using NUnit.Framework;
using Orbiters.Toolkit.Editor.VRChat.Optimization;

namespace Orbiters.Toolkit.Editor.Tests
{
    public sealed class MaterialCleanupTests
    {
        private string tempRoot;

        [SetUp]
        public void SetUp()
        {
            tempRoot = Path.Combine(Path.GetTempPath(), "OrbitersMatClean-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempRoot);
        }

        [TearDown]
        public void TearDown()
        {
            try
            {
                if (!string.IsNullOrEmpty(tempRoot) && Directory.Exists(MaterialCleanup.OpenablePath(tempRoot)))
                    Directory.Delete(MaterialCleanup.OpenablePath(tempRoot), true);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        [Test]
        public void OpenablePathPrefixesLongWindowsPathsOnly()
        {
            if (Path.DirectorySeparatorChar != '\\')
            {
                string posix = "/tmp/" + new string('a', 260) + ".png";
                Assert.That(MaterialCleanup.OpenablePath(posix), Is.EqualTo(posix));
                return;
            }

            string shortPath = @"C:\Project\Assets\tex.png";
            Assert.That(MaterialCleanup.OpenablePath(shortPath), Is.EqualTo(shortPath));

            string longDrive = @"C:\Project\Assets\" + new string('a', 240) + ".jpg";
            Assert.That(MaterialCleanup.OpenablePath(longDrive), Is.EqualTo(@"\\?\" + longDrive));

            string alreadyPrefixed = @"\\?\" + longDrive;
            Assert.That(MaterialCleanup.OpenablePath(alreadyPrefixed), Is.EqualTo(alreadyPrefixed));

            string longUnc = @"\\server\share\" + new string('b', 245) + ".jpg";
            Assert.That(MaterialCleanup.OpenablePath(longUnc), Is.EqualTo(@"\\?\UNC\server\share\" + new string('b', 245) + ".jpg"));
        }

        [Test]
        public void TryHashFileHandlesPathsOver260CharactersAndMissingFilesWithoutThrowing()
        {
            string missing = Path.Combine(tempRoot, "does-not-exist.png");
            Assert.That(MaterialCleanup.TryHashFile(missing, "missing-key", out string missingHash), Is.False);
            Assert.That(missingHash, Is.Null);

            string deepDir = Path.Combine(tempRoot, new string('d', 80), new string('e', 80));
            string longNameA = new string('x', 120) + "-a.jpg";
            string longNameB = new string('y', 120) + "-b.jpg";
            string fileA = Path.Combine(deepDir, longNameA);
            string fileB = Path.Combine(deepDir, longNameB);
            Assert.That(fileA.Length, Is.GreaterThan(260), "Test path must exceed Windows MAX_PATH (260).");

            Directory.CreateDirectory(MaterialCleanup.OpenablePath(deepDir));
            byte[] bytes = { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10 };
            File.WriteAllBytes(MaterialCleanup.OpenablePath(fileA), bytes);
            File.WriteAllBytes(MaterialCleanup.OpenablePath(fileB), bytes);

            Assert.That(MaterialCleanup.TryHashFile(fileA, "long-a", out string hashA), Is.True);
            Assert.That(MaterialCleanup.TryHashFile(fileB, "long-b", out string hashB), Is.True);
            Assert.That(hashA, Is.Not.Null.And.Not.Empty);
            Assert.That(hashB, Is.EqualTo(hashA));
        }
    }
}
