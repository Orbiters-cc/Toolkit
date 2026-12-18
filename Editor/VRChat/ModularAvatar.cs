using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using VRC.SDK3.Avatars.ScriptableObjects;

namespace Orbiters.Toolkit.Editor.VRChat
{
    /// <summary>Recognizes Modular Avatar's components without referencing Modular Avatar.</summary>
    public static class ModularAvatar
    {
        private const string Core = "nadena.dev.modular_avatar.core.";

        /// <summary>Whether a component is one of Modular Avatar's (what it holds builds at upload).</summary>
        public static bool IsComponent(Component value) =>
            value != null && (value.GetType().Namespace ?? "").StartsWith("nadena.dev.modular_avatar", StringComparison.Ordinal);

        /// <summary>One parameter a Modular Avatar Parameters component declares.</summary>
        public struct Declared
        {
            /// <summary>Its name in the animators and menus beside it.</summary>
            public string Name;
            /// <summary>The name the avatar (and an OSC app) knows it by: renamed to, else <see cref="Name"/>.</summary>
            public string Avatar;
            /// <summary>Kept apart from the rest of the avatar (Modular Avatar gives it a name of its own).</summary>
            public bool Internal;
        }

        /// <summary>The parameters a Modular Avatar Parameters component declares; empty for any other component.</summary>
        public static List<Declared> Parameters(Component component)
        {
            var found = new List<Declared>();
            if (component == null || component.GetType().FullName != Core + "ModularAvatarParameters") return found;
            using (var serialized = new SerializedObject(component))
            {
                var list = serialized.FindProperty("parameters");
                for (int i = 0; list != null && list.isArray && i < list.arraySize; i++)
                {
                    var p = list.GetArrayElementAtIndex(i);
                    string name = p.FindPropertyRelative("nameOrPrefix")?.stringValue, remap = p.FindPropertyRelative("remapTo")?.stringValue;
                    if (string.IsNullOrEmpty(name)) continue;
                    found.Add(new Declared { Name = name, Avatar = string.IsNullOrEmpty(remap) ? name : remap, Internal = p.FindPropertyRelative("internalParameter")?.boolValue == true });
                }
            }
            return found;
        }

        /// <summary>
        /// The parameter names a Modular Avatar component of parameters or menus names (as the animators beside it know them):
        /// those a Parameters component declares, a Menu Item's control drives (and, for a submenu item taking a menu asset,
        /// what that menu's controls drive), the controls of a Menu Installer's menu and its submenus drive. Null for a component naming none of its own (a merge, a Bone Proxy).
        /// </summary>
        public static HashSet<string> NamedParameters(Component component)
        {
            if (!IsComponent(component)) return null;
            string type = component.GetType().FullName;
            var names = new HashSet<string>(StringComparer.Ordinal);
            if (type == Core + "ModularAvatarParameters")
            {
                foreach (var p in Parameters(component)) names.Add(p.Name);
                return names;
            }
            if (type == Core + "ModularAvatarMenuItem")
            {
                using (var serialized = new SerializedObject(component))
                {
                    Add(names, serialized.FindProperty("Control.parameter.name")?.stringValue);
                    var subs = serialized.FindProperty("Control.subParameters");
                    for (int i = 0; subs != null && subs.isArray && i < subs.arraySize; i++) Add(names, subs.GetArrayElementAtIndex(i).FindPropertyRelative("name")?.stringValue);
                    // A submenu item taking its controls from a menu asset (not from the items under it, which are
                    // components of their own): what that menu and its submenus drive is named too.
                    var source = serialized.FindProperty("MenuSource");
                    if (serialized.FindProperty("Control.type")?.intValue == (int)VRCExpressionsMenu.Control.ControlType.SubMenu && (source == null || source.intValue == 0))
                        Menu(serialized.FindProperty("Control.subMenu")?.objectReferenceValue as VRCExpressionsMenu, names, new HashSet<VRCExpressionsMenu>());
                }
                return names;
            }
            if (type == Core + "ModularAvatarMenuInstaller")
            {
                using (var serialized = new SerializedObject(component))
                    Menu(serialized.FindProperty("menuToAppend")?.objectReferenceValue as VRCExpressionsMenu, names, new HashSet<VRCExpressionsMenu>());
                return names;
            }
            return null;
        }

        /// <summary>
        /// A Modular Avatar component that only places or links what the rest of its object brings, as VRCFury's Armature
        /// Link does: a Bone Proxy, a Blendshape Sync, a Menu Group or Install Target, a Visible Head Accessory.
        /// </summary>
        public static bool Placement(Component component)
        {
            if (!IsComponent(component)) return false;
            string type = component.GetType().FullName;
            return type == Core + "ModularAvatarBoneProxy" || type == Core + "ModularAvatarBlendshapeSync" || type == Core + "ModularAvatarMenuGroup" ||
                   type == Core + "ModularAvatarMenuInstallTarget" || type == Core + "ModularAvatarVisibleHeadAccessory";
        }

        private static void Menu(VRCExpressionsMenu menu, HashSet<string> names, HashSet<VRCExpressionsMenu> seen)
        {
            if (menu == null || !seen.Add(menu)) return;
            foreach (var control in menu.controls ?? new List<VRCExpressionsMenu.Control>())
            {
                if (control == null) continue;
                Add(names, control.parameter?.name);
                foreach (var sub in control.subParameters ?? Array.Empty<VRCExpressionsMenu.Control.Parameter>()) Add(names, sub?.name);
                Menu(control.subMenu, names, seen);
            }
        }

        private static void Add(HashSet<string> names, string name)
        {
            if (!string.IsNullOrEmpty(name)) names.Add(name);
        }
    }
}
