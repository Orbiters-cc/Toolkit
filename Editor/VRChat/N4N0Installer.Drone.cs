using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using static Orbiters.Toolkit.Editor.VRChat.HeldPropRig;
using Object = UnityEngine.Object;

namespace Orbiters.Toolkit.Editor.VRChat
{
    /// <summary>
    /// N4N0's drone: the N4N0 that floats beside its wearer, on PC and on phones, and what comes with it, its speech panel,
    /// its menu on a screen in VRChat, the link card and the screen mirror. An option of N4N0's card, off unless its wearer
    /// turns it on, for an N4N0 made before the option too.
    /// <para>
    /// A placed N4N0 keeps every object either way, so the switch goes both ways without another install: while the drone is
    /// off they are left out of uploads (EditorOnly, which also keeps them out of the avatar's performance rank) and N4N0's
    /// controller, parameters and menu are the ones without it. A build takes the objects out (<see cref="DropDrone"/>) and
    /// gives an N4N0 from before the option the files without the drone first (<see cref="LeaveDroneOut"/>).
    /// </para>
    /// <para>
    /// The rest of N4N0 needs nothing of it: the hand player and its light, the light, 3D pictures and recordings, the world
    /// anchor, controller input, Talk and calls.
    /// </para>
    /// </summary>
    public static partial class N4N0Installer
    {
        /// <summary>Local, not saved, on: its wearer chose the drone. Only an N4N0 with the drone has it, none from before the option.</summary>
        public const string Drone = "N4N0/Drone";

        /// <summary>The synced bits the drone adds: Visible, State's 3 bits, the text's Visible, the screen's Placed and hands, the card's Out and hands.</summary>
        public const int DroneBits = 1 + PackedBits + 1 + 3 + 3;

        private const string LeftOut = "EditorOnly", Kept = "Untagged";

        // The drone's objects, below N4N0. Head and the eyes (Gaze), the hips' frame and the contact room are not only its own:
        // the world anchor and the light use them (DropDrone).
        internal static readonly IReadOnlyList<string> DroneObjects = new[]
        {
            StayFrame, Panel, ScreenObject, PicturesObject, SyncedFrame, GazePoint, ScreenHome, CardHome,
            Pointers, RoomHead, ScreenPlace, ScreenGlide, ScreenTarget, ScreenGrips, CardRoot, CardHands, Mirror, Mobile,
        };

        /// <summary>Whether a placed N4N0's wearer turned its drone on.</summary>
        public static bool HasDrone(Transform n4n0) => HasParameter(FullController(n4n0, out _), Drone);

        private static bool HasParameter(Found found, string name) => found != null && found.parameters.parameters.Any(p => p.name == name);

        /// <summary>Adds the drone to a placed N4N0's uploads, or leaves it out, its other options kept. Recorded with Undo.</summary>
        public static void SetDrone(Transform n4n0, bool on)
        {
            var now = OptionsOf(n4n0);
            SetOptions(n4n0, now.textSync, now.walkBoost, now.replace, now.thumbnailBytes, now.light, on);
        }

        // Whether the drone's objects are as its option says.
        private static bool DroneObjectsSet(Transform n4n0, bool on) =>
            n4n0.Find(StayFrame).gameObject.activeSelf == on && DroneObjects.Select(n4n0.Find).Where(t => t != null).All(t => t.CompareTag(on ? Kept : LeftOut));

        // The drone's objects kept in uploads and the floating N4N0 shown in the scene, or left out and hidden.
        private static void SetDroneObjects(Transform n4n0, bool on)
        {
            foreach (var part in DroneObjects.Select(n4n0.Find).Where(t => t != null))
            {
                Undo.RecordObject(part.gameObject, "N4N0 options");
                part.tag = on ? Kept : LeftOut;
                if (part == n4n0.Find(StayFrame)) part.gameObject.SetActive(on);
                PrefabUtility.RecordPrefabInstancePropertyModifications(part.gameObject);
            }
        }

        /// <summary>
        /// Gives an N4N0 in a build copy whose wearer never turned the drone on the files without it, when it still has those
        /// from before the option. False when it keeps its drone: turned on, or too old for this Toolkit's files.
        /// </summary>
        private static bool LeaveDroneOut(Transform n4n0)
        {
            var found = FullController(n4n0, out _);
            if (found == null || HasParameter(found, Drone)) return false;
            if (!HasParameter(found, Visible)) return true;
            try
            {
                SetDrone(n4n0, false);
                return true;
            }
            catch (InvalidOperationException e)
            {
                Debug.LogWarning("N4N0: this avatar uploads with the floating N4N0 and its menu: " + e.Message);
                return false;
            }
        }

        /// <summary>
        /// Takes the drone out of a build copy's N4N0: its objects, and those it shared once nothing else uses them (the eyes and
        /// the contact room are the world anchor's too, the hips' frame the light's).
        /// </summary>
        private static void DropDrone(Transform n4n0)
        {
            var gone = DroneObjects.ToList();
            if (!HasWorldAnchor(n4n0)) gone.AddRange(new[] { ContactRoom, WorldAnchor, Head });
            if (!HasLight(n4n0)) gone.Add(HipsFrame);
            foreach (var part in gone.Select(n4n0.Find).Where(t => t != null)) Object.DestroyImmediate(part.gameObject);
        }

        // What a phone's build of an N4N0 without the drone keeps of its controllers: the "hit by a prop" receiver's parameter,
        // which a receiver needs in an animator. One file, shared by every N4N0.
        private static AnimatorController PhoneWithoutDrone()
        {
            const string path = OptionsFolder + "Phone without the drone.controller";
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
            if (controller != null) return controller;
            System.IO.Directory.CreateDirectory(OptionsFolder);
            AssetDatabase.ImportAsset(OptionsFolder.TrimEnd('/'));
            controller = AnimatorController.CreateAnimatorControllerAtPath(path);
            controller.AddParameter(PropHit, AnimatorControllerParameterType.Bool);
            AssetDatabase.SaveAssets();
            return controller;
        }
    }
}
