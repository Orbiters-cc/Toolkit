using System;
using System.Collections.Generic;
using System.Linq;
using Orbiters.Toolkit.Editor.VRChat.Attachments;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using VRC.SDK3.Avatars.ScriptableObjects;
using Object = UnityEngine.Object;

namespace Orbiters.Toolkit.Editor.VRChat
{
    public static partial class N4N0Installer
    {
        /// <summary>The optional Walk boost radial's parameter (local, saved): Orbiters - N4N0's walk boost, 0 off to 1 strongest.</summary>
        public const string WalkBoost = "N4N0/WalkBoost";
        /// <summary>
        /// The menu's two 3D picture buttons (local, no synced bit): Orbiters - N4N0 takes a 3D picture of the people here, or of
        /// the world without the avatars, with VRChat's camera, at the length chosen in the app. Flat names: VRChat's OSCQuery
        /// tree would make "N4N0/Photo3D/..." a folder. Avatars uploaded earlier keep N4N0/Photo3D, whose one button takes the
        /// picture last chosen; nothing builds it any more.
        /// </summary>
        public const string Photo3DPeople = "N4N0/Photo3DPeople", Photo3DWorld = "N4N0/Photo3DWorld";
        /// <summary>
        /// The menu's Menu toggle (local): N4N0's menu open (the projected screen when N4N0 has one, else Orbiters -
        /// N4N0's SteamVR overlay); the desktop turns it off when the menu closes on its own. The one direct trigger.
        /// </summary>
        public const string Menu = "N4N0/Menu";
        /// <summary>N4N0 › Call (local): the contacts on the panel, the chosen one, call or answer, decline or hang up.</summary>
        public const string CallMenu = "N4N0/Call/Menu", CallPick = "N4N0/Call/Pick", CallGo = "N4N0/Call/Go", CallEnd = "N4N0/Call/End";
        /// <summary>The text slots a person picks between on N4N0's card: 4 cost 44 synced bits in all and 8 cost 76 (<see cref="DroneBits"/> more with the drone, whose panel 8 fill twice as fast).</summary>
        public static readonly IReadOnlyList<int> OfferedTextSync = new[] { 4, 8 };
        // The controller, parameters and menu of each choice of options, shared by every N4N0 switched to it (they name no
        // object of their own: their curves follow paths below N4N0).
        // A new menu or parameters get a new folder: N4N0s switched earlier keep the files they use. (Menu 28: screen version
        // 18's synced bits; an avatar switched since gets the new layout at its next switch or install. Menu 29: the hand
        // player and its toggle under More. Menu 30: holder and video lighting. Menu 31: short-range spill.
        // Menu 32: front-only lamp and graduated video spill. Menu 33: the video light reaches the floor.
        // Menu 34: the video light matches the manual lamp's room reach and brightness. Menu 35: with or without the drone,
        // and a light that is no part of it.)
        internal const string OptionsFolder = "Assets/Orbiters/N4N0/Menu 35/";

        [InitializeOnLoadMethod]
        private static void RegisterN4N0Options() => AttachmentHooks.RegisterOptions(root => FindAll(root).SelectMany(n4n0 =>
        {
            var current = OptionsOf(n4n0);
            var target = n4n0;
            bool drone = HasDrone(n4n0);
            return new[]
            {
                new AttachmentOption
                {
                    Label = "Floating N4N0 and its menu",
                    Tooltip = "N4N0 floats next to your shoulder, on PC and on phones, writes on a panel you and people around you can read, and opens its menu on a screen " +
                              "in VRChat. Off, your avatar carries none of it: no object, menu entry or parameter, and " + DroneBits + " synced bits fewer. " +
                              "The hand player, its light, 3D pictures, recordings and talking to N4N0 work the same without it.",
                    IsToggle = true,
                    Choices = new[] { "Off", "On" },
                    ChoiceTooltips = new[] { "No floating N4N0 and no menu screen on your avatar: Orbiters - N4N0 shows its menu in its overlay", "N4N0 beside you, its panel, its menu screen, link cards and the screen mirror: " + DroneBits + " synced bits" },
                    Current = drone ? 1 : 0,
                    Choose = index => SetDrone(target, index == 1),
                },
                new AttachmentOption
                {
                    Label = "Text slots",
                    Tooltip = drone
                        ? "How many characters of N4N0's panel are sent at once. More fill the panel sooner and cost more of the avatar's synced parameter bits."
                        : "How much N4N0 sends people around you at once: what your hand player shows, and its QR code with 8. More cost more of the avatar's synced parameter bits.",
                    Choices = OfferedTextSync.Select(n => n.ToString()).ToList(),
                    ChoiceTooltips = OfferedTextSync.Select(n => drone
                        ? $"{n} slots: {Bits(n) + DroneBits} synced bits, a full panel in about {SecondsPerPanel(n)} s"
                        : $"{n} slots: {Bits(n)} synced bits").ToList(),
                    Current = OfferedTextSync.ToList().IndexOf(current.textSync),
                    // 4 slots can't carry 128-byte thumbnails: they go back to 72.
                    Choose = index =>
                    {
                        var now = OptionsOf(target);
                        int textSync = OfferedTextSync[index];
                        SetOptions(target, textSync, now.walkBoost, now.replace, ScreenFits(textSync, now.thumbnailBytes) ? now.thumbnailBytes : DefaultThumbnailBytes, now.light);
                    },
                },
                new AttachmentOption
                {
                    Label = "Add walk boost in menu",
                    Tooltip = "A Walk boost radial in N4N0's menu: how much faster Orbiters - N4N0 makes you walk in VR. No synced bits.",
                    IsToggle = true,
                    Choices = new[] { "Off", "On" },
                    ChoiceTooltips = new[] { "No radial", "N4N0 › Walk boost in your menu sets Orbiters - N4N0's walk boost" },
                    Current = current.walkBoost ? 1 : 0,
                    Choose = index => { var now = OptionsOf(target); SetOptions(target, now.textSync, index == 1, now.replace, now.thumbnailBytes, now.light); },
                },
                // The drone's own settings, while it is on.
                !drone ? null : new AttachmentOption
                {
                    Label = "Replace Orbiters overlay",
                    Tooltip = "N4N0's menu (fast walk, YouTube, calls, a 3D picture) opens on a screen in front of you in VRChat, touched with your index finger, " +
                              "where people around see it too. In desktop mode it always does: look at a button (a small dot shows where) and left-click. " +
                              "In VR it opens in Orbiters - N4N0's SteamVR overlay unless this is on. No synced bits; its contacts are local and don't count in VRChat's performance rank.",
                    IsToggle = true,
                    Choices = new[] { "Off", "On" },
                    ChoiceTooltips = new[] { "In VR, N4N0's menu opens in Orbiters - N4N0's SteamVR overlay", "In VR too, N4N0's menu opens on a screen in front of you in VRChat" },
                    Current = current.replace ? 1 : 0,
                    Choose = index => { var now = OptionsOf(target); SetOptions(target, now.textSync, now.walkBoost, index == 1, now.thumbnailBytes, now.light); },
                },
                !drone ? null : new AttachmentOption
                {
                    Label = "Thumbnail size",
                    Tooltip = "How many bytes each YouTube thumbnail on N4N0's screen takes. Both sizes show in colour, blurred at first and " +
                              "sharper as the rest arrives. 128 B end sharper but take longer to send, and need 8 text slots. No synced bits either way.",
                    Choices = OfferedThumbnailBytes.Select(n => n + " B").ToList(),
                    ChoiceTooltips = OfferedThumbnailBytes.Select(n => $"{n} bytes a thumbnail: five of them sent in {Seconds(n, ScreenLocalValues, .084f)} s for you, " +
                                                                        $"{Seconds(n, DefaultTextSync, .3f)} s for people around").ToList(),
                    Current = OfferedThumbnailBytes.ToList().IndexOf(current.thumbnailBytes),
                    // 128 bytes need 8 text slots or more: 4 go up to 8.
                    Choose = index =>
                    {
                        var now = OptionsOf(target);
                        int bytes = OfferedThumbnailBytes[index];
                        SetOptions(target, ScreenFits(now.textSync, bytes) ? now.textSync : DefaultTextSync, now.walkBoost, now.replace, bytes, now.light);
                    },
                },
                new AttachmentOption
                {
                    Label = "World anchor",
                    Tooltip = "Lets Orbiters - N4N0 keep a 3D picture shown in VR where it is in VRChat's world as you walk, turn, jump or fall " +
                              "(two points it drops in the world and reads over OSC). No synced bits; its 10 contacts are local and don't count in VRChat's " +
                              "performance rank; it adds 5 constraints. On when placed unless those would lower the avatar's rank on PC or mobile. " +
                              "Without it, Orbiters - N4N0 estimates from your movement alone.",
                    IsToggle = true,
                    Choices = new[] { "Off", "On" },
                    ChoiceTooltips = new[] { "No anchor: 5 fewer constraints", "The anchor: 5 constraints, nothing synced" },
                    // An N4N0 made before the anchor has no choice to carry to its update (CarryOptions skips -1).
                    Current = WorldAnchorChoice(target),
                    Choose = index => { if (index == 1) AddWorldAnchor(target); else RemoveWorldAnchor(target); },
                },
                new AttachmentOption
                {
                    Label = "Light",
                    Tooltip = "A light beside your head, for a dark world or a photo: on or off, eight colours and a brightness, from N4N0 › Light in your menu, " +
                              "where Stay there leaves it as a steady light. Your hand player lights what is around it in the video's colours with it. " +
                              "Everyone around sees both. Costs " + LightBits + " synced bits, and any light makes the avatar's PC performance rank Poor (Quest leaves it out).",
                    IsToggle = true,
                    Choices = new[] { "Off", "On" },
                    ChoiceTooltips = new[] { "No light, and none from the hand player", "N4N0 › Light in your menu, and the hand player's glow" },
                    Current = current.light ? 1 : 0,
                    Choose = index => { var now = OptionsOf(target); SetOptions(target, now.textSync, now.walkBoost, now.replace, now.thumbnailBytes, index == 1); },
                },
            }.Where(option => option != null);
        }).ToList());

        /// <summary>
        /// The synced bits N4N0 with <paramref name="textSync"/> text slots costs (screen version 19): the text's Pointer and its
        /// values, the hand player's Open and hands (<see cref="HandPlayerReserved"/>). The drone costs <see cref="DroneBits"/>
        /// more, the light <see cref="LightBits"/>.
        /// </summary>
        public static int Bits(int textSync) => 8 + 8 * textSync + 4;

        /// <summary>The synced bits of the Light option (On, the colour's 3 bits, Level, Stay there).</summary>
        public const int LightBits = 1 + PackedBits + 8 + 1;

        /// <summary>
        /// The hand player's synced parameters (screen version 19, <see cref="ScreenPlayer"/>): open, and its owner's latch (a
        /// hand at each handle, the hands crossed). Its mode, size and codes go through the text channel, as the screen's
        /// place does. The budget test counts them on top of <see cref="Bits"/>.
        /// </summary>
        public static readonly IReadOnlyList<string> HandPlayerReserved = new[]
        {
            "N4N0/Player/Open", "N4N0/Player/HeldLeft", "N4N0/Player/HeldRight", "N4N0/Player/Crossed",
        };

        // A full page is Cells / N blocks, one per 300 ms step (Docs/n4n0.md).
        private static int SecondsPerPanel(int textSync) => Mathf.CeilToInt(Cells / textSync * .3f);

        // Five thumbnails of `bytes` sent in blocks of `block` bytes, one per `step` seconds (Docs/n4n0.md, Screen).
        private static string Seconds(int bytes, int block, float step) => ((5 * bytes + block - 1) / block * step).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);

        /// <summary>The number of text slots of a placed N4N0, 0 when its VRCFury Full Controller can't be read.</summary>
        public static int TextSyncOf(Transform n4n0) => OptionsOf(n4n0).textSync;

        /// <summary>
        /// A placed N4N0's text slots (0 when its VRCFury Full Controller can't be read), whether it has the Walk boost radial,
        /// whether its projected screen replaces Orbiters - N4N0's overlay in VR (<see cref="ScreenReplace"/>), the
        /// bytes of each thumbnail its screen keeps (<see cref="ScreenThumbnailBytes"/>; 72 for N4N0 made before it) and
        /// whether it has the light (<see cref="Light"/>).
        /// </summary>
        public static (int textSync, bool walkBoost, bool replace, int thumbnailBytes, bool light) OptionsOf(Transform n4n0)
        {
            var parameters = FullController(n4n0, out _)?.parameters;
            if (parameters == null) return (0, false, false, DefaultThumbnailBytes, false);
            var thumbnails = parameters.parameters.FirstOrDefault(p => p.name == ScreenThumbnailBytes);
            // A size N4N0 doesn't offer (the parameter's default changed or lost) reads as the default: SetOptions takes
            // only offered sizes, and every option change passes the current size on.
            int bytes = thumbnails != null ? Mathf.RoundToInt(thumbnails.defaultValue) : DefaultThumbnailBytes;
            if (!OfferedThumbnailBytes.Contains(bytes)) bytes = DefaultThumbnailBytes;
            return (parameters.parameters.Count(p => p.name != null && p.name.StartsWith(TextSyncPrefix, StringComparison.Ordinal)), parameters.parameters.Any(p => p.name == WalkBoost),
                parameters.parameters.Any(p => p.name == ScreenReplace && p.defaultValue > .5f), bytes,
                parameters.parameters.Any(p => p.name == Light));
        }

        /// <summary>Switches a placed N4N0 to <paramref name="textSync"/> text slots, its other options kept.</summary>
        public static void SetTextSync(Transform n4n0, int textSync)
        {
            var now = OptionsOf(n4n0);
            SetOptions(n4n0, textSync, now.walkBoost, now.replace, now.thumbnailBytes, now.light);
        }

        /// <summary>
        /// Switches a placed N4N0 to <paramref name="textSync"/> text slots (4, 8 or 16), with or without the Walk boost
        /// radial, its projected screen replacing Orbiters - N4N0's overlay in VR or not, keeping thumbnails of
        /// <paramref name="thumbnailBytes"/> (72 or 128; 128 needs 8 text slots or more), with or without the light
        /// (<paramref name="light"/>): its VRCFury Full Controller takes the controller, parameters and menu made for that
        /// choice and its global parameters follow (N4N0 made without a screen gets one), its screen the current material
        /// for that thumbnail size (an older screen's pages go too), and the light object comes or goes.
        /// <paramref name="drone"/>: with the drone (<see cref="Drone"/>) or without it, null as it is (the screen's options are kept
        /// with it only). Recorded with Undo; N4N0's own files (a gallery's among them) are left as they are.
        /// <para>
        /// VRCFury reverts every override of its components in a prefab instance when an upload starts, so on N4N0 placed
        /// from a prefab the Full Controller is first replaced by a copy of N4N0's own (the prefab's removed, which VRCFury
        /// keeps): the options would come back off after each upload otherwise.
        /// </para>
        /// </summary>
        public static void SetOptions(Transform n4n0, int textSync, bool walkBoost, bool replace = false, int thumbnailBytes = DefaultThumbnailBytes, bool light = false, bool? drone = null) =>
            ApplyOptions(n4n0, textSync, walkBoost, replace, thumbnailBytes, light, drone ?? HasDrone(n4n0), refit: false, DesignsOf(n4n0).Count);

        private static void ApplyOptions(Transform n4n0, int textSync, bool walkBoost, bool replace, int thumbnailBytes, bool light, bool drone, bool refit, int designs)
        {
            if (!TextSyncCounts.Contains(textSync)) throw new ArgumentOutOfRangeException(nameof(textSync), "N4N0 has 4, 8 or 16 text sync values.");
            if (!OfferedThumbnailBytes.Contains(thumbnailBytes)) throw new ArgumentOutOfRangeException(nameof(thumbnailBytes), "N4N0's thumbnails are 72 or 128 bytes.");
            if (!ScreenFits(textSync, thumbnailBytes)) throw new ArgumentException(thumbnailBytes + "-byte thumbnails need 8 text slots or more.", nameof(thumbnailBytes));
            var found = FullController(n4n0, out var component) ?? throw new InvalidOperationException("This N4N0 has no VRCFury Full Controller: add it again.");
            // The controllers made here drive the screen of version 7 (its pointers, place and handle): an older N4N0 comes
            // whole from My Avatar's gallery instead.
            if (!HasScreen(n4n0) || ScreenRenderer(n4n0) == null || !HasPointing(n4n0) || !HasPlacement(n4n0) || !HasCard(n4n0)) throw new InvalidOperationException(OlderScreen);
            // Without the drone there is no screen for these.
            if (!drone) (replace, thumbnailBytes) = (false, DefaultThumbnailBytes);
            if (!refit && OptionsOf(n4n0) == (textSync, walkBoost, replace, thumbnailBytes, light) && HasDrone(n4n0) == drone && HasParameter(found, Visible) == drone &&
                DroneObjectsSet(n4n0, drone) && (!drone || ScreenDraws(n4n0, thumbnailBytes)) && LightSet(n4n0, light, drone) &&
                DesignsDriven(found.controller) == (designs > 1 ? designs : 0))
                return;
            if (found.menuIndex < 0) throw new InvalidOperationException("This N4N0's menu was changed: add it again.");
            // Before anything of this N4N0 changes: files still to be made need the project's scripts to compile. (A light it
            // has not yet gets its range when it is added: its files count as still to be made.)
            var lamp = n4n0.Find(LightObject);
            if (light && lamp == null || !Ready(Made(SharedFolder(textSync, walkBoost, replace, thumbnailBytes, light, drone, HasPlayer(n4n0),
                    light ? lamp.GetComponent<UnityEngine.Light>().range : LightRange, designs))))
                ScriptErrors.Check();
            if (drone) SetScreenThumbnails(n4n0, thumbnailBytes);
            SetDroneObjects(n4n0, drone);
            SetLightObject(n4n0, light, drone);
            float range = light ? n4n0.Find(LightObject).GetComponent<UnityEngine.Light>().range : LightRange;
            var (controller, parameters, menu) = Shared(textSync, walkBoost, replace, thumbnailBytes, light, drone, HasPlayer(n4n0), range, designs);
            component = VrcFury.OwnComponent(component);
            var serialized = new SerializedObject(component);
            VrcFury.Reference(serialized.FindProperty("content.controllers").GetArrayElementAtIndex(found.controllerIndex).FindPropertyRelative("controller"), controller);
            VrcFury.Reference(serialized.FindProperty("content.prms").GetArrayElementAtIndex(found.parametersIndex).FindPropertyRelative("parameters"), parameters);
            VrcFury.Reference(serialized.FindProperty("content.menus").GetArrayElementAtIndex(found.menuIndex).FindPropertyRelative("menu"), menu);
            var globals = serialized.FindProperty("content.globalParams");
            var names = parameters.parameters.Select(p => p.name).ToList();
            globals.arraySize = names.Count;
            for (int i = 0; i < names.Count; i++) globals.GetArrayElementAtIndex(i).stringValue = names[i];
            serialized.ApplyModifiedProperties();
            Undo.SetCurrentGroupName("N4N0 options");
            PrefabUtility.RecordPrefabInstancePropertyModifications(component);
        }

        // Whether N4N0's screen draws this version's pages with thumbnails of this size.
        private static bool ScreenDraws(Transform n4n0, int thumbnailBytes)
        {
            var renderer = ScreenRenderer(n4n0);
            return renderer != null && ScreenCurrent(renderer.sharedMaterial, thumbnailBytes);
        }

        private sealed class Found
        {
            public VRCExpressionParameters parameters;
            public AnimatorController controller;
            public int controllerIndex, parametersIndex, menuIndex = -1;
        }

        // N4N0's Full Controller: the VRCFury component on it whose parameters hold N4N0's text pointer, with its menu
        // (the one opening N4N0's submenu).
        private static Found FullController(Transform n4n0, out Component component)
        {
            component = null;
            if (n4n0 == null || VrcFury.Component == null) return null;
            foreach (var candidate in n4n0.GetComponents(VrcFury.Component))
            {
                var serialized = new SerializedObject(candidate);
                var prms = serialized.FindProperty("content.prms");
                var controllers = serialized.FindProperty("content.controllers");
                var menus = serialized.FindProperty("content.menus");
                if (prms == null || !prms.isArray || controllers == null || !controllers.isArray) continue;
                for (int i = 0; i < prms.arraySize; i++)
                {
                    var asset = prms.GetArrayElementAtIndex(i).FindPropertyRelative("parameters.objRef")?.objectReferenceValue as VRCExpressionParameters;
                    if (asset == null || asset.parameters == null || !asset.parameters.Any(p => p.name == TextPointer)) continue;
                    for (int c = 0; c < controllers.arraySize; c++)
                    {
                        if (!(controllers.GetArrayElementAtIndex(c).FindPropertyRelative("controller.objRef")?.objectReferenceValue is AnimatorController controller)) continue;
                        if (!controller.parameters.Any(p => p.name == TextPointer)) continue;
                        component = candidate;
                        int menuIndex = -1;
                        for (int m = 0; menus != null && menus.isArray && m < menus.arraySize; m++)
                        {
                            var menu = menus.GetArrayElementAtIndex(m).FindPropertyRelative("menu.objRef")?.objectReferenceValue as VRCExpressionsMenu;
                            if (menu != null && menu.controls.Any(x => x.name == MenuPath)) { menuIndex = m; break; }
                        }
                        return new Found { parameters = asset, controller = controller, controllerIndex = c, parametersIndex = i, menuIndex = menuIndex };
                    }
                }
            }
            return null;
        }

        /// <summary>
        /// Takes the assets in <paramref name="folder"/> out of the Undo history (batch 1216). Building a controller records an
        /// Undo step for each layer, state and blend tree child: Ctrl+Z after the change that made them took them out of the
        /// controller files, which stayed on disk with empty layers, and the next N4N0 given the same options reused them so.
        /// </summary>
        internal static void ForgetUndo(string folder)
        {
            // Changes recorded with Undo.RecordObject (a blend tree's children) join the history only when flushed.
            Undo.FlushUndoRecordObjects();
            foreach (var guid in AssetDatabase.FindAssets("", new[] { folder }))
                foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(AssetDatabase.GUIDToAssetPath(guid)))
                    if (asset != null) Undo.ClearUndo(asset);
        }

        /// <summary>
        /// <see cref="BlendTree.AddChild(Motion, float)"/> without its Undo step: that one is an Undo.RecordObject, which
        /// <see cref="ForgetUndo"/> cannot take back, and Ctrl+Z emptied the trees of the files N4N0 makes.
        /// </summary>
        internal static void AddChildQuietly(this BlendTree tree, Motion motion, float threshold)
        {
            var children = tree.children;
            ArrayUtility.Add(ref children, new ChildMotion { motion = motion, threshold = threshold, timeScale = 1, directBlendParameter = "Blend" });
            tree.children = children;
        }

        private static string SharedFolder(int textSync, bool walkBoost, bool replace, int thumbnailBytes, bool light, bool drone, bool player, float range, int designs)
        {
            string folder = OptionsFolder + "Text slots " + textSync + (walkBoost ? " + walk boost" : "") + (replace ? " + screen in VR" : "") +
                            (thumbnailBytes != DefaultThumbnailBytes ? " + " + thumbnailBytes + " B thumbnails" : "") + (light ? " + light" : "") +
                            (drone ? "" : " + no drone") + (player ? "" : " + no hand player") + (player && designs > 1 ? " + " + designs + " designs" : "");
            // The fitted lamp range is part of the manual clips when a player shares the light.
            if (light && player && range != LightRange)
                folder += " " + range.ToString("R", System.Globalization.CultureInfo.InvariantCulture) + " m";
            return folder;
        }

        private static (AnimatorController controller, VRCExpressionParameters parameters, VRCExpressionsMenu menu) Made(string folder) =>
            (AssetDatabase.LoadAssetAtPath<AnimatorController>(folder + "/N4N0.controller"), AssetDatabase.LoadAssetAtPath<VRCExpressionParameters>(folder + "/Parameters.asset"),
                AssetDatabase.LoadAssetAtPath<VRCExpressionsMenu>(folder + "/Menu.asset"));

        private static bool Ready((AnimatorController controller, VRCExpressionParameters parameters, VRCExpressionsMenu menu) made) =>
            made.controller != null && made.parameters != null && made.menu != null;

        // The controller, parameters and menu for a choice of options, made once in their shared folder.
        private static (AnimatorController controller, VRCExpressionParameters parameters, VRCExpressionsMenu menu) Shared(int textSync, bool walkBoost, bool replace,
            int thumbnailBytes, bool light, bool drone, bool player, float range, int designs)
        {
            string folder = SharedFolder(textSync, walkBoost, replace, thumbnailBytes, light, drone, player, range, designs);
            var made = Made(folder);
            if (Ready(made)) return made;
            if (VrcFury.Writer == null) throw new InvalidOperationException("Install VRCFury in Creator Companion to change N4N0's options.");
            ScriptErrors.Check();
            if (AssetDatabase.IsValidFolder(folder)) AssetDatabase.DeleteAsset(folder);
            System.IO.Directory.CreateDirectory(folder); AssetDatabase.ImportAsset(folder);
            var root = new GameObject("N4N0 options");
            try { BuildController(root, folder, textSync, walkBoost, replace, thumbnailBytes, light, player, range, drone, designs); }
            finally { Object.DestroyImmediate(root); }
            AssetDatabase.SaveAssets();
            ForgetUndo(folder);
            return Made(folder);
        }
    }
}
