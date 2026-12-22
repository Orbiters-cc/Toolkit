using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using Orbiters.Toolkit.Editor.VRChat.Build;
using UnityEditor;
using UnityEngine;
using VRC.Dynamics;
using VRC.SDK3.Dynamics.Constraint.Components;
using static Orbiters.Toolkit.Editor.VRChat.HeldPropRig;
using Object = UnityEngine.Object;

namespace Orbiters.Toolkit.Editor.VRChat.Attachments
{
    /// <summary>
    /// What an item's settings file may declare besides its settings, for items that need more than being dropped on the
    /// avatar: each a small capability Orbiters runs on the item's own objects and the avatar's bones, never code of the item.
    /// An item that declares none of them is left as it is. Orbiters' documentation explains each one ("Item settings").
    /// <list type="bullet">
    /// <item><see cref="Definition.heldInHand"/>: held in either palm, along the hand, sized to it; before the eyes in desktop
    /// mode. Fitted when the item is placed on an avatar (and again on each fit).</item>
    /// <item><see cref="Definition.fitToBody"/>: contacts made for an avatar whose eyes are 1.6 m up, placed upright from the
    /// avatar's feet and sized to its eye height. Fitted when the item is placed.</item>
    /// <item><see cref="Definition.keepOne"/>: contacts an upload leaves out when the avatar carries another one doing the
    /// same (another item's, N4N0's), over the same place: the first one the upload shows stays.</item>
    /// <item>An option's <see cref="Option.controllers"/>: the controller a VRCFury Full Controller of the item plays with it.</item>
    /// </list>
    /// </summary>
    public static partial class ItemSettings
    {
        [Serializable]
        public sealed class HeldInHand
        {
            /// <summary>
            /// The object the hand holds, below the item's root, with a VRC Parent Constraint: source 0 is set to the right
            /// palm, 1 to the left one, 2 (with <see cref="desktop"/>) to the desktop anchor; the item's animator weighs them.
            /// </summary>
            public string @object;
            /// <summary>The length (metres, wrist to middle knuckle) of the hand the item is modelled for.</summary>
            public float handLength;
            /// <summary>
            /// Where the object's origin sits from the middle of the right palm, in metres for that hand, in the object's axes
            /// (x right, y up on the thumb's side, z along the hand towards the fingers); mirrored for the left hand.
            /// </summary>
            public float[] grip;
            /// <summary>Objects scaled with the hand (their scale in the prefab times the hand's size).</summary>
            public List<string> scaleWithHand = new List<string>();
            /// <summary>Objects placed with the hand's size, never scaled (their position in the prefab times its size).</summary>
            public List<string> moveWithHand = new List<string>();
            /// <summary>An anchor before the eyes for desktop mode (declared when its object is set).</summary>
            public DesktopAnchor desktop = new DesktopAnchor();

            public bool Declared => !string.IsNullOrWhiteSpace(@object);
        }

        [Serializable]
        public sealed class DesktopAnchor
        {
            /// <summary>An object below the item's root with a VRC Parent Constraint, tied to the head bone.</summary>
            public string @object;
            /// <summary>From the eyes, in metres for an avatar whose eyes are 1.6 m up (right, up, forward), turned with the avatar.</summary>
            public float[] fromEyes;

            public bool Declared => !string.IsNullOrWhiteSpace(@object);
        }

        /// <summary>Whether <paramref name="definition"/> declares any capability (fitting or an upload's).</summary>
        internal static bool Declares(Definition definition) => definition != null &&
            (definition.heldInHand?.Declared == true || definition.fitToBody?.Count > 0 || definition.keepOne?.Count > 0);

        // Fitted to the avatar by its declarations: its package needs this Toolkit.
        private static bool FitsItself(GameObject placed) =>
            ItemsBelow(placed).Any(i => i.definition.heldInHand?.Declared == true || i.definition.fitToBody?.Count > 0);

        // ---- When the item is placed (AttachmentHooks.Prepare) ----

        private static void Fit(GameObject placed, Transform avatar)
        {
            foreach (var (root, settingsPath, definition) in ItemsBelow(placed).ToList())
            {
                bool held = definition.heldInHand?.Declared == true, body = definition.fitToBody?.Count > 0;
                if (!held && !body) continue;
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabFor(settingsPath));
                if (prefab == null) throw new InvalidOperationException(root.name + "'s prefab is missing: add it again.");
                if (held) FitHeld(root, prefab.transform, definition.heldInHand, avatar);
                foreach (var path in body ? definition.fitToBody : new List<string>())
                {
                    var contact = Find(root, path)?.GetComponent<ContactBase>();
                    var made = Find(prefab.transform, path)?.GetComponent<ContactBase>();
                    if (contact == null || made == null) throw Modified(root);
                    float scale = Mathf.Abs(made.transform.lossyScale.x);
                    FitToBody(contact, prefab.transform.InverseTransformPoint(made.transform.position), made.radius * scale, made.height * scale, avatar);
                }
            }
        }

        private static Exception Modified(Transform root) => new InvalidOperationException("This " + root.name + " was modified: add it again.");

        // The prefab beside a settings file.
        private static string PrefabFor(string settingsPath) => settingsPath.Substring(0, settingsPath.Length - Extension.Length) + ".prefab";

        private static void FitHeld(Transform root, Transform prefab, HeldInHand declared, Transform avatar)
        {
            var animator = Humanoid(avatar, root.name);
            var carried = Find(root, declared.@object);
            var hold = carried != null ? carried.GetComponent<VRCParentConstraint>() : null;
            if (hold == null || hold.Sources.Count < 2) throw Modified(root);
            var right = HandFrame(animator, avatar, false, root.name);
            var left = HandFrame(animator, avatar, true, root.name);
            // Sized by the right hand (both are, near enough).
            float size = Mathf.Clamp(right.length / Mathf.Max(declared.handLength, 1e-4f), .4f, 3);
            // An avatar scaled as a whole already scales the item with it. A scale the person gave the item stays theirs.
            float own = size / Mathf.Max(Mathf.Abs(avatar.lossyScale.y), 1e-4f);
            var grip = declared.grip != null && declared.grip.Length == 3 ? new Vector3(declared.grip[0], declared.grip[1], declared.grip[2]) : Vector3.zero;
            Vector3 Grip((Transform bone, Vector3 palm, Quaternion rotation, float length) hand, bool mirrored) =>
                hand.palm + hand.rotation * new Vector3(mirrored ? -grip.x : grip.x, grip.y, grip.z) * size;

            var scaled = declared.scaleWithHand.Select(p => (placed: Find(root, p), made: Find(prefab, p))).ToList();
            var moved = declared.moveWithHand.Select(p => (placed: Find(root, p), made: Find(prefab, p))).ToList();
            if (scaled.Concat(moved).Any(o => o.placed == null || o.made == null)) throw Modified(root);
            Undo.RecordObjects(new Object[] { carried, hold }.Concat(scaled.Concat(moved).Select(o => (Object)o.placed)).ToArray(), "Fit " + root.name);
            var inRight = Grip(right, false);
            carried.SetPositionAndRotation(inRight, right.rotation);
            hold.Sources[0] = SourceAt(right.bone, inRight, right.rotation, hold.Sources[0].Weight);
            hold.Sources[1] = SourceAt(left.bone, Grip(left, true), left.rotation, hold.Sources[1].Weight);
            foreach (var (placed, made) in scaled) placed.localScale = made.localScale * own;
            foreach (var (placed, made) in moved) placed.localPosition = made.localPosition * own;
            EditorUtility.SetDirty(hold);

            if (!declared.desktop.Declared) return;
            var anchor = Find(root, declared.desktop.@object);
            if (anchor == null || hold.Sources.Count < 3) throw Modified(root);
            var head = animator.GetBoneTransform(HumanBodyBones.Head) ?? animator.GetBoneTransform(HumanBodyBones.Chest) ?? animator.GetBoneTransform(HumanBodyBones.Hips);
            var eyes = Eyes(avatar, head);
            var fromEyes = declared.desktop.fromEyes != null && declared.desktop.fromEyes.Length == 3
                ? new Vector3(declared.desktop.fromEyes[0], declared.desktop.fromEyes[1], declared.desktop.fromEyes[2]) : Vector3.zero;
            Undo.RecordObject(anchor, "Fit " + root.name);
            FollowHead(anchor, animator, avatar, Quaternion.Inverse(avatar.rotation) * (eyes - head.position) + fromEyes * BodySize(avatar, eyes), root.name);
            hold.Sources[2] = new VRCConstraintSource(anchor, hold.Sources[2].Weight, Vector3.zero, Vector3.zero);
        }

        // ---- An option's controllers ----

        /// <summary>The controllers <paramref name="target"/>'s VRCFury Full Controllers play: the component and the entry's index.</summary>
        private static IEnumerable<(Component component, int index, RuntimeAnimatorController controller)> FullControllerEntries(Transform target)
        {
            if (target == null || VrcFury.Component == null) yield break;
            foreach (var component in target.GetComponents(VrcFury.Component))
            {
                var controllers = new SerializedObject(component).FindProperty("content.controllers");
                if (controllers == null || !controllers.isArray) continue;
                for (int i = 0; i < controllers.arraySize; i++)
                    if (controllers.GetArrayElementAtIndex(i).FindPropertyRelative("controller.objRef")?.objectReferenceValue is RuntimeAnimatorController controller)
                        yield return (component, i, controller);
            }
        }

        // The Full Controller entries playing another option's controller play this option's instead. On an item placed from a
        // prefab, the Full Controller is replaced by a copy of its own first: VRCFury reverts overrides of its components at upload.
        private static void SwapControllers(Transform root, string settingsPath, Option option, IReadOnlyList<Option> options, string label)
        {
            foreach (var swap in option.controllers ?? new List<ControllerSwap>())
            {
                var target = Find(root, swap?.@object);
                var controller = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(AssetPath(settingsPath, swap?.controller));
                if (target == null || controller == null) continue;
                var others = new HashSet<RuntimeAnimatorController>(options.Where(o => o != option)
                    .SelectMany(o => o.controllers ?? new List<ControllerSwap>())
                    .Where(c => c != null && Find(root, c.@object) == target)
                    .Select(c => AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(AssetPath(settingsPath, c.controller))).Where(c => c != null && c != controller));
                foreach (var (component, index, _) in FullControllerEntries(target).Where(e => others.Contains(e.controller)).ToList())
                {
                    var own = VrcFury.OwnComponent(component);
                    var serialized = new SerializedObject(own);
                    VrcFury.Reference(serialized.FindProperty("content.controllers").GetArrayElementAtIndex(index).FindPropertyRelative("controller"), controller);
                    serialized.ApplyModifiedProperties();
                    PrefabUtility.RecordPrefabInstancePropertyModifications(own);
                }
            }
            Undo.SetCurrentGroupName("Change " + label);
        }

        // ---- At upload: one of each kept ----

        /// <summary>
        /// Leaves out of <paramref name="avatar"/> (a build copy) each placed item's <see cref="Definition.keepOne"/> contact
        /// that another contact on the avatar already does (the same settings, over the same place): they would only report the
        /// same touches. Only one that works in the upload (shown, enabled, not left out of it) makes another go, and of
        /// two that do the first stays. How many were left out.
        /// </summary>
        internal static int KeepOne(GameObject avatar)
        {
            int removed = 0;
            if (avatar == null) return removed;
            // From the last to the first: of two items doing the same, the later one goes.
            var declared = ItemsBelow(avatar, attachedOnly: true)
                .SelectMany(i => (i.definition.keepOne ?? new List<string>()).Select(path => Find(i.root, path)?.GetComponent<ContactBase>()))
                .Where(c => c != null).Distinct().Reverse().ToList();
            foreach (var contact in declared)
            {
                if (!AvatarScope.Uploaded<ContactBase>(avatar.transform).Any(c => c != contact && Works(c, avatar.transform) && Same(c, contact))) continue;
                Object.DestroyImmediate(contact);
                removed++;
            }
            return removed;
        }

        // Enabled and shown as the avatar is uploaded (whatever shows or hides the avatar itself).
        private static bool Works(ContactBase contact, Transform avatar)
        {
            if (!contact.enabled) return false;
            for (var t = contact.transform; t != null && t != avatar; t = t.parent)
                if (!t.gameObject.activeSelf) return false;
            return true;
        }

        private static bool Same(ContactBase a, ContactBase b)
        {
            if (a.GetType() != b.GetType() || !SamePlace(a, b) || !new HashSet<string>(a.collisionTags).SetEquals(b.collisionTags)) return false;
            // Everything else the SDK stores of a contact (what it lets in, its parameter, its thresholds...), whichever SDK.
            using (var first = new SerializedObject(a))
            using (var second = new SerializedObject(b))
            {
                var property = first.GetIterator();
                for (bool enter = true; property.Next(enter); enter = false)
                    if (!property.name.StartsWith("m_", StringComparison.Ordinal) && !Place.Contains(property.name) &&
                        !SerializedProperty.DataEquals(property, second.FindProperty(property.propertyPath))) return false;
            }
            return true;
        }

        // The fields of a contact compared by what they cover (SamePlace), and its tags, whose order means nothing.
        private static readonly HashSet<string> Place = new HashSet<string>(StringComparer.Ordinal)
            { "rootTransform", "shapeType", "radius", "height", "size", "position", "rotation", "collisionTags" };

        // Spheres and capsules over the same part of the avatar, near enough: fits of two items differ by a little. Any other
        // shape is its own.
        private static bool SamePlace(ContactBase a, ContactBase b)
        {
            if (a.shapeType != b.shapeType || a.shapeType != ContactBase.ShapeType.Sphere && a.shapeType != ContactBase.ShapeType.Capsule) return false;
            // The centres of a capsule's two round ends (a sphere's are one).
            (Vector3 top, Vector3 bottom, float radius) Measure(ContactBase c)
            {
                var at = c.rootTransform != null ? c.rootTransform : c.transform;
                var scale = at.lossyScale;
                float size = Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z)), radius = c.radius * size;
                var centre = at.TransformPoint(c.position);
                var half = c.shapeType == ContactBase.ShapeType.Sphere ? Vector3.zero : at.rotation * c.rotation * Vector3.up * Mathf.Max(0, c.height * size / 2 - radius);
                return (centre + half, centre - half, radius);
            }
            var (m, n) = (Measure(a), Measure(b));
            float slack = .1f * Mathf.Min(m.radius, n.radius);
            bool Near(Vector3 x, Vector3 y) => Vector3.Distance(x, y) <= slack;
            return Mathf.Abs(m.radius - n.radius) <= slack && (Near(m.top, n.top) && Near(m.bottom, n.bottom) || Near(m.top, n.bottom) && Near(m.bottom, n.top));
        }

        // ---- Checks of the declarations (a creator packaging the item) ----

        // No item is held or shown further than this from the palm or the eyes (metres).
        private const float FarthestOffset = 2;

        // The fields each part of the file knows: anything else is a misspelling or a newer Toolkit's.
        private static readonly Dictionary<string, string[]> Known = new Dictionary<string, string[]>
        {
            [""] = new[] { "schema", "settings", "heldInHand", "fitToBody", "keepOne" },
            ["settings"] = new[] { "label", "tooltip", "type", "on", "off", "choices" },
            ["option"] = new[] { "label", "tooltip", "picture", "show", "hide", "materials", "blendshapes", "controllers" },
            ["materials"] = new[] { "renderer", "slot", "material" },
            ["blendshapes"] = new[] { "renderer", "name", "weight" },
            ["controllers"] = new[] { "object", "controller" },
            ["heldInHand"] = new[] { "object", "handLength", "grip", "scaleWithHand", "moveWithHand", "desktop" },
            ["desktop"] = new[] { "object", "fromEyes" },
        };

        private static void UnknownFields(string settingsPath, List<string> problems)
        {
            JToken json;
            try { json = JToken.Parse(File.ReadAllText(settingsPath)); }
            catch (Exception) { return; }
            string file = Path.GetFileName(settingsPath);
            bool Number(JToken value) => value.Type == JTokenType.Integer || value.Type == JTokenType.Float;
            void Walk(JToken token, string part, string where)
            {
                if (!(token is JObject obj)) return;
                foreach (var property in obj.Properties())
                {
                    if (!Known[part].Contains(property.Name))
                        problems.Add(file + ": " + (where.Length > 0 ? where + " has " : "") + "\"" + property.Name + "\" is not something an item can declare" +
                                     (where.Length > 0 ? "" : " here") + " (known: " + string.Join(", ", Known[part]) + ").");
                    string inner = where.Length > 0 ? where + " › " + property.Name : property.Name;
                    switch (property.Name)
                    {
                        case "grip" when part == "heldInHand": case "fromEyes" when part == "desktop":
                            if (property.Value.Type != JTokenType.Null && !(property.Value is JArray numbers && numbers.Count == 3 && numbers.All(n => Number(n) && Math.Abs((double)n) <= FarthestOffset)))
                                problems.Add(where + ": \"" + property.Name + "\" is three numbers in metres, each between -" + FarthestOffset + " and " + FarthestOffset + ".");
                            break;
                        case "handLength" when part == "heldInHand":
                            if (!Number(property.Value)) problems.Add("heldInHand: \"handLength\" is a number, without quotes.");
                            break;
                        case "settings" when part == "": foreach (var s in property.Value.Children()) Walk(s, "settings", "a setting"); break;
                        case "on" when part == "settings": case "off" when part == "settings": Walk(property.Value, "option", inner); break;
                        case "choices" when part == "settings": foreach (var c in property.Value.Children()) Walk(c, "option", "an option"); break;
                        case "materials" when part == "option": case "blendshapes" when part == "option": case "controllers" when part == "option":
                            foreach (var e in property.Value.Children()) Walk(e, property.Name, property.Name); break;
                        case "heldInHand" when part == "": Walk(property.Value, "heldInHand", "heldInHand"); break;
                        case "desktop" when part == "heldInHand": Walk(property.Value, "desktop", "heldInHand › desktop"); break;
                    }
                }
            }
            Walk(json, "", "");
        }

        private static void CheckDeclarations(string settingsPath, Definition definition, GameObject prefab, List<string> problems)
        {
            var root = prefab != null ? prefab.transform : null;
            string Below(string path) => "no object \"" + path + "\" below " + (prefab != null ? prefab.name : "the prefab") + ".";
            bool Exists(string path) => root == null || Find(root, path) != null;

            var held = definition.heldInHand ?? new HeldInHand();
            bool anyHeld = held.handLength != 0 || held.grip != null && held.grip.Length > 0 || held.scaleWithHand?.Count > 0 || held.moveWithHand?.Count > 0 || held.desktop?.Declared == true;
            if (!held.Declared && anyHeld) problems.Add("heldInHand: \"object\" names the object the hand holds (below the prefab's root).");
            if (held.Declared)
            {
                var carried = root != null ? Find(root, held.@object) : null;
                if (!Exists(held.@object)) problems.Add("heldInHand: " + Below(held.@object));
                else if (carried != null && (!carried.TryGetComponent(out VRCParentConstraint hold) || hold.Sources.Count < (held.desktop?.Declared == true ? 3 : 2)))
                    problems.Add("heldInHand: " + held.@object + " needs a VRC Parent Constraint with " + (held.desktop?.Declared == true ? "3 sources (right palm, left palm, desktop anchor)." : "2 sources (right palm, left palm)."));
                if (!(held.handLength > .01f && held.handLength < 1)) problems.Add("heldInHand: \"handLength\" is the length in metres (wrist to middle knuckle) of the hand the item is made for, like 0.09.");
                foreach (var path in (held.scaleWithHand ?? new List<string>()).Concat(held.moveWithHand ?? new List<string>()))
                    if (!Exists(path)) problems.Add("heldInHand: " + Below(path));
                if (held.desktop?.Declared != true && held.desktop?.fromEyes?.Length > 0)
                    problems.Add("heldInHand › desktop: \"object\" names the anchor before the eyes (below the prefab's root).");
                if (held.desktop?.Declared == true)
                {
                    var anchor = root != null ? Find(root, held.desktop.@object) : null;
                    if (!Exists(held.desktop.@object)) problems.Add("heldInHand › desktop: " + Below(held.desktop.@object));
                    else if (anchor != null && (!anchor.TryGetComponent(out VRCParentConstraint follow) || follow.Sources.Count < 1))
                        problems.Add("heldInHand › desktop: " + held.desktop.@object + " needs a VRC Parent Constraint (its source is set to the head).");
                    else if (carried != null && anchor != null && (anchor.IsChildOf(carried) || carried.IsChildOf(anchor)))
                        problems.Add("heldInHand › desktop: \"object\" is an anchor of its own, beside " + held.@object + ": not the held object, nor above or below it.");
                    if (held.desktop.fromEyes == null || held.desktop.fromEyes.Length == 0) problems.Add("heldInHand › desktop: \"fromEyes\" is three numbers (right, up, forward in metres).");
                }
            }

            foreach (var (list, name) in new[] { (definition.fitToBody, "fitToBody"), (definition.keepOne, "keepOne") })
                foreach (var path in list ?? new List<string>())
                {
                    if (string.IsNullOrWhiteSpace(path) || !Exists(path)) problems.Add(name + ": " + Below(path ?? ""));
                    else if (root != null && Find(root, path).GetComponent<ContactBase>() == null) problems.Add(name + ": " + path + " has no VRC contact (a receiver or a sender).");
                }
        }
    }

    /// <summary>Leaves out the contacts items declared <c>keepOne</c> for when the avatar carries the same one (<see cref="ItemSettings.KeepOne"/>).</summary>
    internal sealed class ItemKeepOneStep : BuildStep
    {
        // Before VRCFury (-10000), while the build still knows each placed item (its OrbitersAttachment).
        public override BuildPhase Phase => BuildPhase.BeforeVrcFury;

        public override bool Run(BuildContext context)
        {
            ItemSettings.KeepOne(context.Avatar);
            return true;
        }
    }
}
