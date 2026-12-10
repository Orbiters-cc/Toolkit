using System;
using System.IO;
using Orbiters.Toolkit.Editor.Studio;
using UnityEditor;
using UnityEngine;

namespace Orbiters.Toolkit.Editor.VRChat
{
    /// <summary>
    /// Each avatar build the VRChat SDK finishes here (Build &amp; Test, Build &amp; Publish) is kept for Orbiters - N4N0's studio
    /// (<see cref="StudioBuildCopies"/>): the bundle is copied in the background, the files it was built from are noted at once.
    /// </summary>
    [InitializeOnLoad]
    internal static class StudioBuildKeeper
    {
        static StudioBuildKeeper()
        {
            VrcSdkBuilds.Succeeded -= Keep;
            VrcSdkBuilds.Succeeded += Keep;
        }

        private static void Keep(VrcSdkBuilds.Build build)
        {
            if (build == null || string.IsNullOrEmpty(build.BundlePath)) return;
            try
            {
                var avatar = build.Avatar;
                string objectId = StudioBuildCopies.ObjectId(avatar);
                if (string.IsNullOrEmpty(build.BlueprintId) && string.IsNullOrEmpty(objectId))
                {
                    // Every such build would share one copy: the studio would show one avatar for another.
                    Debug.Log("[Orbiters] The studio did not keep this build: the avatar it was made from is not known.");
                    return;
                }
                StudioBuildCopies.Keep(Path.GetDirectoryName(Application.dataPath), new StudioBuildCopies.Build
                {
                    BundlePath = build.BundlePath,
                    AvatarName = build.AvatarName,
                    BlueprintId = build.BlueprintId,
                    ObjectId = objectId,
                    Scene = avatar != null ? avatar.scene.path : "",
                    HierarchyPath = avatar != null ? StudioBuildCopies.HierarchyPath(avatar.transform) : "",
                    Platform = build.Platform,
                    UnityVersion = Application.unityVersion,
                    When = build.When,
                    Sources = StudioBuildCopies.SourcesOf(avatar),
                });
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[Orbiters] The studio's copy of this build was not kept: " + ex.Message);
            }
        }
    }
}
