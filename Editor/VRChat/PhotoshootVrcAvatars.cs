using Orbiters.Toolkit.Editor.Photoshoot;
using UnityEditor;
using UnityEngine;
using VRC.Core;

namespace Orbiters.Toolkit.Editor.VRChat
{
    /// <summary>
    /// Lets <see cref="PhotoshootRemote"/> find an avatar in a scene by its VRChat <see cref="PipelineManager"/> blueprint ID.
    /// </summary>
    internal static class PhotoshootVrcAvatars
    {
        [InitializeOnLoadMethod]
        private static void Register() => PhotoshootRemote.FindBlueprintId = BlueprintId;

        private static string BlueprintId(GameObject avatar) =>
            avatar != null && avatar.TryGetComponent(out PipelineManager pipeline) ? pipeline.blueprintId?.Trim() : null;
    }
}
