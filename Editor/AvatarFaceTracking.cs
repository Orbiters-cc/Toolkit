using System.Collections.Generic;
using UnityEngine;

namespace Orbiters.Toolkit.Editor
{
    /// <summary>A tool that sets up face tracking for an avatar's body (My Avatar).</summary>
    public interface IAvatarFaceTrackingTool
    {
        /// <summary>
        /// Shows the tool's face tracking for the avatar, where face tracking made for another body is replaced with one
        /// for this body (as the tool's own card offers it).
        /// </summary>
        void ShowReplace(GameObject avatarRoot);

        /// <summary>
        /// Replaces face tracking made for another body with one for this body, in one Undo step, when nothing needs the
        /// person's say (a download, an SDK update, a review of the avatar's own assets, something else the old setup
        /// carries); otherwise shows the tool's face tracking (<see cref="ShowReplace"/>) and changes nothing.
        /// </summary>
        AvatarFaceTrackingReplace Replace(GameObject avatarRoot);

        /// <summary>
        /// Whether the tool matches <paramref name="setup"/> to the avatar's face itself at upload (its own template, whose
        /// shape names follow the face): such a setup never names another body's shapes.
        /// </summary>
        bool MatchesAtUpload(GameObject setup, Transform avatarRoot);
    }

    /// <summary>What a replace asked from another tool did.</summary>
    public sealed class AvatarFaceTrackingReplace
    {
        /// <summary>Face tracking for this body is on; false when the tool showed its card instead (<see cref="Why"/>).</summary>
        public bool Replaced;
        /// <summary>The old setups, kept in the scene and left out of uploads.</summary>
        public readonly List<GameObject> LeftOut = new List<GameObject>();
        /// <summary>Why the tool asks first instead ("Pawlygon VRC Facetracking needs downloading first."), or what went wrong.</summary>
        public string Why;
    }

    /// <summary>
    /// The face tracking tool registered at load, for tools that find face tracking made for another body (MCB after a
    /// version swap) and hand the person to the fix without referencing that tool.
    /// </summary>
    public static class AvatarFaceTracking
    {
        private static IAvatarFaceTrackingTool tool;

        /// <summary>VRChat's guide to face tracking: how it works on an avatar, and how to turn it on in VRChat.</summary>
        public const string VrchatGuideUrl = "https://creators.vrchat.com/avatars/face-tracking/";

        public static void Register(IAvatarFaceTrackingTool faceTracking) => tool = faceTracking;

        /// <summary>A tool can replace face tracking (My Avatar is installed).</summary>
        public static bool CanReplace => tool != null;

        /// <summary>Opens the tool's replace for the avatar; false when no tool is installed.</summary>
        public static bool ShowReplace(GameObject avatarRoot)
        {
            if (tool == null || avatarRoot == null) return false;
            tool.ShowReplace(avatarRoot);
            return true;
        }

        /// <summary>Replaces the avatar's face tracking for this body (<see cref="IAvatarFaceTrackingTool.Replace"/>); null when no tool is installed.</summary>
        public static AvatarFaceTrackingReplace Replace(GameObject avatarRoot) => tool == null || avatarRoot == null ? null : tool.Replace(avatarRoot);

        /// <summary>Whether the installed tool matches <paramref name="setup"/> to the face at upload (<see cref="IAvatarFaceTrackingTool.MatchesAtUpload"/>).</summary>
        public static bool MatchesAtUpload(GameObject setup, Transform avatarRoot) =>
            tool != null && setup != null && avatarRoot != null && tool.MatchesAtUpload(setup, avatarRoot);
    }
}
