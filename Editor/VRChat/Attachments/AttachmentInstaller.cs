using System;
using System.Collections.Generic;
using System.Linq;
using Orbiters.Toolkit.Editor.Storage;
using Orbiters.Toolkit.Editor.VRChat.BlendShapes;
using Orbiters.Toolkit.Editor.VRChat.Posing;
using Orbiters.Toolkit.VRChat;
using UnityEditor;
using UnityEngine;
using UnityEngine.Animations;
using VRC.Dynamics;
using VRC.SDK3.Avatars.Components;
using VRC.SDK3.Dynamics.Constraint.Components;
using VRC.SDK3.Avatars;

namespace Orbiters.Toolkit.Editor.VRChat.Attachments
{
    public sealed class AttachmentOptions
    {
        public bool AddToggle = true;
        public string MenuFolder = "Accessories";
        public bool SyncBlendShapes = true;
        /// <summary>The object was created for this install: removing the accessory deletes it.</summary>
        public bool Created;
        public string Source, Variant;
    }

    /// <summary>Applies an <see cref="AttachmentPlan"/> with Undo. The avatar itself is never modified.</summary>
    public static class AttachmentInstaller
    {
        public static OrbitersAttachment Install(AttachmentPlan plan, AttachmentOptions options)
        {
            if (plan == null || plan.Root == null) throw new ArgumentNullException(nameof(plan));
            options ??= new AttachmentOptions();
            var root = plan.Root;
            var attachment = root.GetComponent<OrbitersAttachment>();
            if (attachment == null)
            {
                attachment = Undo.AddComponent<OrbitersAttachment>(root);
                attachment.created = options.Created;
            }
            else Undo.RecordObject(attachment, "Attach accessory");
            attachment.source = options.Source;
            attachment.variant = options.Variant;
            attachment.mode = plan.Mode;
            attachment.body = plan.Body;
            attachment.links.Clear();
            attachment.parent = null;

            WireConstraints(plan, attachment);
            switch (plan.Mode)
            {
                case OrbitersAttachment.AttachMode.VrcFury:
                    bool humanoid = plan.Index.TryGetHumanoid(plan.LinkTo, out var bone);
                    Track(attachment, VrcFury.Writer.ArmatureLink(root, plan.LinkFrom.gameObject, humanoid ? bone : HumanBodyBones.LastBone, humanoid ? null : plan.LinkTo.gameObject));
                    break;
                case OrbitersAttachment.AttachMode.Merge:
                    foreach (var match in plan.Matches.Where(m => m.Matched))
                        attachment.links.Add(new OrbitersAttachment.BoneLink { from = match.Source, to = match.Target });
                    break;
                case OrbitersAttachment.AttachMode.Parent:
                    attachment.parent = plan.Parent;
                    if (plan.Snap && plan.Parent != null) AttachmentChanges.Move(attachment, () => SnapTo(root, plan.Parent));
                    break;
            }

            // An accessory its creator gave no toggle gets one, its icon the accessory's picture as worn (once placed).
            if (options.AddToggle && !plan.HasToggle && plan.Kind != AttachmentKind.Empty && VrcFury.Writer != null)
            {
                var toggle = VrcFury.Writer.Toggle(root, options.MenuFolder + "/" + MenuName(root.name), root, root.activeSelf);
                Track(attachment, toggle);
                AttachmentIcons.After(attachment, toggle);
            }

            var copies = options.SyncBlendShapes && !plan.HasBlendShapeLink ? BlendShapeCopies(attachment) : new List<BlendShapeCopy>();
            attachment.syncBlendShapes = copies.Count > 0;
            // Shows the clothing with the body's current shapes right away; the build keeps them linked.
            if (copies.Count > 0) AttachmentChanges.CopyWeights(attachment, copies);
            Dirty(attachment);
            return attachment;
        }

        /// <summary>
        /// Makes a prop follow another bone (the user's or AI's choice), placing it on the bone when asked. A posing preview
        /// pauses meanwhile and then follows the new bone.
        /// </summary>
        public static void Retarget(OrbitersAttachment attachment, Transform bone, bool snap)
        {
            using var paused = AccessoryPoseSync.Pause(attachment.transform);
            Undo.RecordObject(attachment, "Attach accessory to " + bone.name);
            attachment.mode = OrbitersAttachment.AttachMode.Parent;
            attachment.links.Clear();
            attachment.parent = bone;
            if (snap) AttachmentChanges.Move(attachment, () => SnapTo(attachment.gameObject, bone));
            Dirty(attachment);
        }

        /// <summary>Adds bone links found later (AI answers); links of the same bone are replaced.</summary>
        public static void Link(OrbitersAttachment attachment, IEnumerable<(Transform from, Transform to)> links)
        {
            using var paused = AccessoryPoseSync.Pause(attachment.transform);
            Undo.RecordObject(attachment, "Link accessory bones");
            foreach (var (from, to) in links)
            {
                if (from == null || to == null || !from.IsChildOf(attachment.transform)) continue;
                attachment.links.RemoveAll(l => l.from == from);
                attachment.links.Add(new OrbitersAttachment.BoneLink { from = from, to = to });
            }
            if (attachment.links.Count > 0 && attachment.mode == OrbitersAttachment.AttachMode.Parent) { attachment.mode = OrbitersAttachment.AttachMode.Merge; attachment.parent = null; }
            Dirty(attachment);
        }

        /// <summary>
        /// Deletes an accessory the tool placed. From one the user placed, takes off what the tool added and puts back what it
        /// changed (constraints, place, blendshape weights) where the user did not change it since. Runs with the posing
        /// preview paused: Undo brings the accessory back where it rests. Files generated for it go once nothing uses them.
        /// </summary>
        public static void Remove(OrbitersAttachment attachment)
        {
            if (attachment == null) return;
            using (AccessoryPoseSync.Pause(attachment.transform))
            {
                if (attachment.created) Undo.DestroyObjectImmediate(attachment.gameObject);
                else
                {
                    AttachmentFit.Cancel(attachment);
                    AttachmentChanges.Restore(attachment);
                    foreach (var component in attachment.added.Where(c => c != null).ToList()) Undo.DestroyObjectImmediate(component);
                    Undo.DestroyObjectImmediate(attachment);
                }
            }
            GeneratedAssets.SweepSoon();
        }

        /// <summary>
        /// Build time, on the build copy: the Unity constraints of objects the tool did not create become VRChat constraints
        /// (in the scene they stay the user's). One an animation now drives stays a Unity constraint, as at install.
        /// </summary>
        internal static void ConvertAtBuild(GameObject avatarRoot, IEnumerable<OrbitersAttachment> attachments)
        {
            var descriptor = avatarRoot.GetComponent<VRCAvatarDescriptor>();
            var constraints = attachments.SelectMany(a => a.convertAtBuild).Where(c => c != null).OfType<IConstraint>().Distinct().ToList();
            if (descriptor == null || constraints.Count == 0) return;
            var animated = Animated(avatarRoot.transform, constraints);
            var convert = constraints.Where(c => !animated.Contains(c)).ToArray();
            if (convert.Length > 0) AvatarDynamicsSetup.DoConvertUnityConstraints(convert, descriptor, false);
        }

        // The SDK does not flag the constraints converted at build as needing its own conversion.
        [InitializeOnLoadMethod]
        private static void ClaimBuildConversions() => AvatarDynamicsSetup.IsUnityConstraintAutoConverted += constraint =>
            constraint is Component component && component != null && component.GetComponentInParent<OrbitersAttachment>(true) is OrbitersAttachment attachment &&
            attachment.convertAtBuild.Contains(component);

        public static List<OrbitersAttachment> Installed(Transform avatarRoot) =>
            avatarRoot == null ? new List<OrbitersAttachment>() : avatarRoot.GetComponentsInChildren<OrbitersAttachment>(true).ToList();

        /// <summary>
        /// Every skinned mesh of the accessory (those under it, or <paramref name="skins"/> when given) paired with the body's
        /// same-named blendshapes.
        /// </summary>
        public static List<BlendShapeCopy> BlendShapeCopies(OrbitersAttachment attachment, IEnumerable<SkinnedMeshRenderer> skins = null)
        {
            var copies = new List<BlendShapeCopy>();
            if (attachment == null || attachment.body == null || attachment.body.sharedMesh == null) return copies;
            foreach (var skin in skins ?? attachment.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                if (skin != null && skin != attachment.body && skin.sharedMesh != null && skin.sharedMesh.blendShapeCount > 0)
                    copies.AddRange(BlendShapeSync.Plan(attachment.body, skin));
            return copies;
        }

        private static void SnapTo(GameObject root, Transform bone)
        {
            var bounds = AttachmentPlanner.Bounds(root);
            Undo.RecordObject(root.transform, "Place accessory");
            root.transform.position += bone.position - bounds.center;
        }

        // Empty constraints named after avatar bones ("Head", "Left wrist") get that bone as source, keeping where the
        // object stands; Unity ones become VRChat constraints unless an animation drives them (on the build copy only, for an
        // object the user placed).
        private static void WireConstraints(AttachmentPlan plan, OrbitersAttachment attachment)
        {
            var descriptor = plan.Avatar.GetComponent<VRCAvatarDescriptor>();
            var unity = new List<IConstraint>();
            foreach (var constraint in plan.EmptyConstraints)
            {
                if (constraint == null) continue;
                var source = AttachmentPlanner.EmptyConstraintTarget(constraint, plan.Index);
                if (source == null) continue;
                if (!(constraint is ParentConstraint || constraint is PositionConstraint || constraint is RotationConstraint ||
                      constraint is VRCParentConstraint || constraint is VRCPositionConstraint || constraint is VRCRotationConstraint)) continue;
                Undo.RecordObject(constraint, "Wire constraint");
                AttachmentChanges.Constraint(attachment, constraint, () => Wire(constraint, source));
                PrefabUtility.RecordPrefabInstancePropertyModifications(constraint);
                if (constraint is IConstraint ic) unity.Add(ic);
            }
            if (unity.Count == 0 || descriptor == null) return;
            // The SDK rebinds animations of converted constraints only by editing the avatar's clip assets in place, which
            // other avatars or packages may share: a constraint an animation drives stays a Unity constraint, which works.
            var animated = Animated(plan.Avatar, unity);
            foreach (var constraint in animated)
                plan.Notes.Add(new SetupNote((Component)constraint, "“" + ((Component)constraint).name + "” keeps its Unity constraint: an animation drives it."));
            var convert = unity.Where(c => !animated.Contains(c)).ToArray();
            if (convert.Length == 0) return;
            if (!attachment.created)
            {
                // The user's own constraints are not replaced in the scene (removal puts their sources back): the build copy
                // gets VRChat ones.
                foreach (var constraint in convert.Cast<Component>())
                    if (!attachment.convertAtBuild.Contains(constraint)) attachment.convertAtBuild.Add(constraint);
                return;
            }
            AvatarDynamicsSetup.DoConvertUnityConstraints(convert, descriptor, false);
        }

        // Gives the constraint its bone as only source, keeping where the object stands.
        private static void Wire(Component constraint, Transform source)
        {
            var t = constraint.transform;
            switch (constraint)
            {
                case ParentConstraint parent:
                    Replace(parent, source);
                    parent.SetTranslationOffset(0, source.InverseTransformPoint(t.position));
                    parent.SetRotationOffset(0, (Quaternion.Inverse(source.rotation) * t.rotation).eulerAngles);
                    break;
                case PositionConstraint position:
                    Replace(position, source);
                    position.translationOffset = t.position - source.position;
                    break;
                case RotationConstraint rotation:
                    Replace(rotation, source);
                    rotation.rotationOffset = (Quaternion.Inverse(source.rotation) * t.rotation).eulerAngles;
                    break;
                case VRCParentConstraint vrc:
                    Replace(vrc, new VRCConstraintSource(source, 1, source.InverseTransformPoint(t.position), (Quaternion.Inverse(source.rotation) * t.rotation).eulerAngles));
                    break;
                case VRCPositionConstraint vrc:
                    Replace(vrc, new VRCConstraintSource(source, 1, Vector3.zero, Vector3.zero));
                    vrc.PositionOffset = t.position - source.position;
                    break;
                case VRCRotationConstraint vrc:
                    Replace(vrc, new VRCConstraintSource(source, 1, Vector3.zero, Vector3.zero));
                    vrc.RotationOffset = (Quaternion.Inverse(source.rotation) * t.rotation).eulerAngles;
                    break;
            }
        }

        // Unity constraints that animations of the avatar (its layers, animators, VRCFury and Modular Avatar controllers)
        // bind, by type and object name: the paths depend on where each controller is merged.
        private static HashSet<IConstraint> Animated(Transform avatarRoot, List<IConstraint> constraints)
        {
            var clips = new HashSet<AnimationClip>();
            foreach (var component in avatarRoot.GetComponentsInChildren<Component>(true))
            {
                if (component == null || component is Transform || component is Renderer || component is MeshFilter) continue;
                using var serialized = new SerializedObject(component);
                var property = serialized.GetIterator();
                while (property.Next(true))
                    if (property.propertyType == SerializedPropertyType.ObjectReference)
                    {
                        if (property.objectReferenceValue is AnimationClip clip) clips.Add(clip);
                        else if (property.objectReferenceValue is RuntimeAnimatorController controller) clips.UnionWith(controller.animationClips);
                    }
            }
            var bound = new HashSet<(Type, string)>();
            foreach (var clip in clips.Where(c => c != null))
                foreach (var binding in AnimationUtility.GetCurveBindings(clip))
                    if (typeof(IConstraint).IsAssignableFrom(binding.type)) bound.Add((binding.type, binding.path.Substring(binding.path.LastIndexOf('/') + 1)));
            return new HashSet<IConstraint>(constraints.Where(c => bound.Contains((c.GetType(), ((Component)c).name)) || bound.Contains((c.GetType(), ""))));
        }

        private static void Replace(IConstraint constraint, Transform source)
        {
            while (constraint.sourceCount > 0) constraint.RemoveSource(0);
            constraint.AddSource(new ConstraintSource { sourceTransform = source, weight = 1 });
            constraint.weight = 1;
            constraint.locked = true;
            constraint.constraintActive = true;
        }

        private static void Replace(VRCConstraintBase constraint, VRCConstraintSource source)
        {
            constraint.Sources.Clear();
            constraint.Sources.Add(source);
            constraint.GlobalWeight = 1;
            constraint.IsActive = true;
            constraint.Locked = true;
        }

        private static void Track(OrbitersAttachment attachment, Component component)
        {
            if (component != null && !attachment.created) attachment.added.Add(component);
        }

        private static string MenuName(string name) => name.Replace("/", "-").Trim();

        internal static void Dirty(Component component)
        {
            EditorUtility.SetDirty(component);
            PrefabUtility.RecordPrefabInstancePropertyModifications(component);
            if (component.gameObject.scene.IsValid()) UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(component.gameObject.scene);
        }
    }
}
