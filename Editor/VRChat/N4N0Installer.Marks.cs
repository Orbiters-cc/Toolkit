using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using VRC.SDK3.Avatars.Components;
using VRC.SDK3.Avatars.ScriptableObjects;
using VRC.SDKBase.Editor.BuildPipeline;
using Object = UnityEngine.Object;

namespace Orbiters.Toolkit.Editor.VRChat
{
    /// <summary>
    /// The camera marks (Orbiters contracts' Docs/camera-marks.md): while Orbiters - N4N0 sets <see cref="CaptureMarks"/>
    /// and the kit does not record, the capture kit draws four round marks at known places of the frames VRChat's handheld
    /// camera shows on its screen, so that Orbiters - N4N0 finds that screen in the headset's view and lays its own tools
    /// exactly on it (Reposition, and while the camera's Translate or QR code mode is on). Only on the wearer's own client,
    /// only in the handheld camera's frames: never in a screenshot's render (photos), a view, a mirror or another player's
    /// picture. The kit's shader draws them (<c>_OrbitersMarks</c>); this layer, added to the build's FX like the hide-self
    /// layer, turns the kit on for them, never culled (its recording bounds), while the parameter is on and nothing records.
    /// <para>
    /// Built from the Toolkit at each PC upload, whichever N4N0 the avatar has, so an avatar has them once it is uploaded
    /// with this Toolkit: the parameter in VRChat's tree is how Orbiters - N4N0 knows. Local and unsynced: no synced bit;
    /// one layer of two states and two clips; no mesh, material, contact or constraint more.
    /// </para>
    /// </summary>
    public static partial class N4N0Installer
    {
        /// <summary>Set by Orbiters - N4N0 while it wants the camera marks (local, unsynced, never saved).</summary>
        public const string CaptureMarks = "N4N0/Capture/Marks";
        internal const string MarksLayer = "Capture marks";

        /// <summary>
        /// Adds the layer at the end of <paramref name="controller"/> for the kits at <paramref name="kitPaths"/> (from the
        /// avatar's root). Its "No marks" state writes only <c>_OrbitersMarks</c> 0, leaving the kit's renderer to the
        /// capture layer (off, or recording); "Marks" turns the kit on, never culled, with <c>_OrbitersMarks</c> 1, which
        /// makes its shader draw the marks and nothing else.
        /// </summary>
        internal static void AddMarksLayer(AnimatorController controller, string[] kitPaths)
        {
            foreach (string name in new[] { CaptureMarks, CaptureRecord, "IsLocal" })
                if (!controller.parameters.Any(p => p.name == name))
                    controller.AddParameter(name, AnimatorControllerParameterType.Bool);
            var layer = HeldPropRig.Layer(controller, MarksLayer);
            var none = new AnimationClip { name = "Capture marks: none" };
            var shown = new AnimationClip { name = "Capture marks: shown" };
            foreach (string path in kitPaths)
            {
                HeldPropRig.Curve(none, path, typeof(SkinnedMeshRenderer), "material._OrbitersMarks", 0);
                HeldPropRig.Curve(shown, path, typeof(SkinnedMeshRenderer), "material._OrbitersMarks", 1);
                HeldPropRig.Curve(shown, path, typeof(SkinnedMeshRenderer), "m_Enabled", 1);
                foreach (string extent in KitExtents) HeldPropRig.Curve(shown, path, typeof(SkinnedMeshRenderer), extent, RecordingBounds / 2);
            }
            var off = HeldPropRig.State(controller, layer, "No marks", none);
            var on = HeldPropRig.State(controller, layer, "Marks", shown);
            layer.defaultState = off;
            Go(controller, off, on, (CaptureMarks, true), (CaptureRecord, false), ("IsLocal", true));
            Go(controller, on, off, (CaptureMarks, false));
            Go(controller, on, off, (CaptureRecord, true));
            Go(controller, on, off, ("IsLocal", false));
        }

        /// <summary>
        /// Gives the avatar being built the marks' layer and parameter, for every N4N0 with a capture kit. An avatar it
        /// cannot be added to uploads without (the parameter missing too, which is how Orbiters - N4N0 knows and falls back
        /// to its own markers); a failure here never stops an upload.
        /// </summary>
        internal static void BuildMarks(GameObject avatarRoot, bool mobile, string root = CaptureKitFolder)
        {
            if (mobile) return;
            var kits = FindAll(avatarRoot).Select(n => n.Find(CaptureKitPath)).Where(k => k != null && k.GetComponent<SkinnedMeshRenderer>() != null).ToList();
            var descriptor = avatarRoot.GetComponent<VRCAvatarDescriptor>();
            if (kits.Count == 0 || descriptor == null) return;
            try
            {
                string folder = root + "/" + SafeFolderName(BuiltAvatarName(avatarRoot));
                EnsureFolder(folder);
                var controller = MarksFx(descriptor, folder);
                if (controller == null)
                {
                    Debug.LogWarning("N4N0: " + avatarRoot.name + "'s FX layer is no animator controller, so it uploads without the camera marks.");
                    return;
                }
                AddMarksLayer(controller, kits.Select(k => AnimationUtility.CalculateTransformPath(k, avatarRoot.transform)).ToArray());
                MarksParameter(descriptor, folder);
                EditorUtility.SetDirty(controller);
            }
            catch (Exception e)
            {
                Debug.LogWarning("N4N0: " + avatarRoot.name + " uploads without the camera marks: " + e.Message);
            }
        }

        // The FX controller of this build alone (as OwnedFx, under a name of its own: the hide-self step copies it again).
        private static AnimatorController MarksFx(VRCAvatarDescriptor descriptor, string folder)
        {
            for (int i = 0; i < descriptor.baseAnimationLayers.Length; i++)
            {
                if (descriptor.baseAnimationLayers[i].type != VRCAvatarDescriptor.AnimLayerType.FX) continue;
                if (!(descriptor.baseAnimationLayers[i].animatorController is AnimatorController controller)) return null;
                string path = AssetDatabase.GetAssetPath(controller);
                if (path.StartsWith("Packages/com.vrcfury.temp", StringComparison.Ordinal)) return controller;
                string copy = folder + "/FX of the build (marks).controller";
                if (path == copy) return controller;
                AssetDatabase.DeleteAsset(copy);
                if (string.IsNullOrEmpty(path))
                {
                    AssetDatabase.CreateAsset(controller, copy);
                    return controller;
                }
                if (!AssetDatabase.CopyAsset(path, copy)) throw new InvalidOperationException("could not copy " + path);
                var owned = AssetDatabase.LoadAssetAtPath<AnimatorController>(copy);
                descriptor.baseAnimationLayers[i].animatorController = owned;
                return owned;
            }
            return null;
        }

        // Local, unsynced, never saved: none of the 256 synced bits. The list of the build: the project's stays as it was.
        private static void MarksParameter(VRCAvatarDescriptor descriptor, string folder)
        {
            var list = descriptor.expressionParameters;
            if (list != null && list.parameters != null && list.parameters.Any(p => p.name == CaptureMarks)) return;
            var copy = list != null ? Object.Instantiate(list) : ScriptableObject.CreateInstance<VRCExpressionParameters>();
            copy.name = "Parameters of the build (marks)";
            copy.parameters = (copy.parameters ?? Array.Empty<VRCExpressionParameters.Parameter>()).Append(HeldPropRig.Parameter(CaptureMarks, synced: false)).ToArray();
            string path = folder + "/Parameters of the build (marks).asset";
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(copy, path);
            descriptor.expressionParameters = copy;
        }
    }

    /// <summary>Gives the avatar being built the camera marks' layer (<see cref="N4N0Installer.BuildMarks"/>).</summary>
    internal sealed class N4N0MarksHook : IVRCSDKPreprocessAvatarCallback
    {
        // After VRCFury (-10000) merged N4N0's controller into FX and the kit was made (-10150), before d4rk's optimizer
        // (-1025, -15) renames the built objects (it rewrites the layer's paths with the rest), and before the hide-self
        // step (9500), which copies the parameter list again.
        public int callbackOrder => -2000;

        public bool OnPreprocessAvatar(GameObject avatarRoot)
        {
            N4N0Installer.BuildMarks(avatarRoot, N4N0Installer.MobileTarget);
            return true;
        }
    }
}
