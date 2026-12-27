using System.IO;
using NUnit.Framework;
using Orbiters.Toolkit.Editor;
using UnityEditor;

/// <summary>Unity's import folders come back after a disk cleaner took them (2026-12-27): without them the next import stops Unity.</summary>
public sealed class ImportFoldersTests
{
    [Test]
    public void MissingFoldersComeBackAndNothingElseIsTouched()
    {
        string library = Path.Combine(FileUtil.GetUniqueTempPathInProject(), "Library");
        Assert.That(ImportFolders.Ensure(library), Is.False);
        Assert.That(Directory.Exists(library), Is.False, "a project without a Library gets none");
        Directory.CreateDirectory(Path.Combine(library, "TempArtifacts", "Primary"));
        string kept = Path.Combine(library, "TempArtifacts", "Primary", "a");
        File.WriteAllText(kept, "kept");
        Assert.That(ImportFolders.Ensure(library), Is.True);
        Assert.That(Directory.Exists(Path.Combine(library, "TempArtifacts", "Extra")) && File.ReadAllText(kept) == "kept", Is.True);
        Assert.That(ImportFolders.Ensure(library), Is.False, "nothing missing any more");
    }

    [Test]
    public void ASettingIsSavedAfterTheFoldersWereTaken()
    {
        string name = PlayerSettings.productName;
        try
        {
            Directory.Delete("Library/TempArtifacts", true);
            PlayerSettings.productName = name + " (test)";
            AssetDatabase.SaveAssets();
            Assert.That(Directory.Exists("Library/TempArtifacts/Primary"), Is.True);
        }
        finally
        {
            PlayerSettings.productName = name;
            AssetDatabase.SaveAssets();
        }
    }
}
