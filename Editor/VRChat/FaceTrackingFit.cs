using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using VRC.SDK3.Avatars.Components;
using Object = UnityEngine.Object;

namespace Orbiters.Toolkit.Editor.VRChat
{
    /// <summary>
    /// How a face tracking setup on the avatar (<see cref="FaceTrackingSetups"/>) fits its face: the shapes of the face its
    /// controllers move with tracked values, and how many of them this face has. A setup made for another body (the base
    /// before a version swap) names shapes this face does not have, so most of the face stays still. The one verdict MCB's
    /// warning after an install and My Avatar's face tracking card both show (<see cref="Of"/>).
    /// </summary>
    public sealed class FaceTrackingFit
    {
        /// <summary>The object carrying the setup (what a replace leaves out of uploads); the avatar's root for its own.</summary>
        public GameObject Setup;
        /// <summary>The face it was measured on.</summary>
        public SkinnedMeshRenderer FaceMesh;
        /// <summary>Distinct shapes of the face it moves, and those this face lacks.</summary>
        public int Shapes, MissingShapes;
        public readonly List<string> Missing = new List<string>();

        /// <summary>Most of what it moves is not on this face.</summary>
        public bool ForAnotherBody => Shapes > 0 && MissingShapes * 2 > Shapes;

        /// <summary>"60 of the 69 face shapes it moves aren't on this body": what <see cref="ForAnotherBody"/> counts.</summary>
        public string Summary => Said(false);

        /// <summary><see cref="Summary"/> about several setups together: "… face shapes they move …".</summary>
        public string Said(bool several) => MissingShapes + " of the " + Shapes + " face " + (Shapes == 1 ? "shape" : "shapes") + (several ? " they move " : " it moves ") +
                                            (MissingShapes == 1 ? "isn't" : "aren't") + " on this body";

        /// <summary>
        /// The avatar's verdict: how its face tracking fits its face, for the first setup an upload keeps that brings tracked
        /// values (not native face tracking, which names the face's own shapes), and that the face tracking tool does not match
        /// to the face at upload itself (<see cref="AvatarFaceTracking.MatchesAtUpload"/>: My Avatar's own template). Null when
        /// there is none, no face, or it moves no shape of the face.
        /// </summary>
        public static FaceTrackingFit Of(Transform root, SkinnedMeshRenderer face = null)
        {
            if (root == null) return null;
            face = face != null ? face : Face(root);
            if (face == null) return null;
            var setup = FaceTrackingSetups.Find(root).FirstOrDefault(s => !s.Native && !AvatarFaceTracking.MatchesAtUpload(s.Object, root));
            return setup != null ? Check(setup.Object, root, face) : null;
        }

        /// <summary>The mesh with the face: the one lip sync uses, else "Body", else the one with the most blendshapes.</summary>
        public static SkinnedMeshRenderer Face(Transform root)
        {
            if (root == null) return null;
            var descriptor = root.GetComponent<VRCAvatarDescriptor>();
            var viseme = descriptor != null ? descriptor.VisemeSkinnedMesh : null;
            if (viseme != null && viseme.sharedMesh != null && viseme.sharedMesh.blendShapeCount > 0) return viseme;
            var renderers = AvatarScope.Components<SkinnedMeshRenderer>(root).Where(r => r.sharedMesh != null && r.sharedMesh.blendShapeCount > 0).ToList();
            return renderers.FirstOrDefault(r => r.name == "Body") ?? renderers.OrderByDescending(r => r.sharedMesh.blendShapeCount).FirstOrDefault();
        }

        /// <summary>
        /// How the face tracking <paramref name="setup"/> brings (<see cref="Part"/>: the controllers it and what is under it
        /// merge that read its tracked values) fits <paramref name="face"/>; null when it brings none or moves no face shape.
        /// </summary>
        public static FaceTrackingFit Check(GameObject setup, Transform root, SkinnedMeshRenderer face)
        {
            if (setup == null || root == null || face == null || face.sharedMesh == null) return null;
            var part = Part(setup, root);
            string facePath = AnimationUtility.CalculateTransformPath(face.transform, root);
            var onFace = new HashSet<string>(Enumerable.Range(0, face.sharedMesh.blendShapeCount).Select(face.sharedMesh.GetBlendShapeName), StringComparer.Ordinal);
            var moved = new HashSet<string>(StringComparer.Ordinal);
            foreach (var (controller, path, _) in Controllers(setup, root))
                if (part(controller))
                    foreach (var pair in Drives(controller).Shapes)
                        moved.UnionWith(pair.Value.Select(Split).Where(s => path(s.path) == facePath).Select(s => s.shape));
            if (moved.Count == 0) return null;
            var fit = new FaceTrackingFit { Setup = setup, FaceMesh = face, Shapes = moved.Count };
            fit.Missing.AddRange(moved.Where(s => !onFace.Contains(s)).OrderBy(s => s, StringComparer.Ordinal));
            fit.MissingShapes = fit.Missing.Count;
            return fit;
        }

        private static (string path, string shape) Split(string bound)
        {
            int at = bound.LastIndexOf("/blendShape.", StringComparison.Ordinal);
            return (bound.Substring(0, at), bound.Substring(at + 12));
        }

        /// <summary>
        /// The setups <paramref name="gameObject"/> brings (<see cref="FaceTrackingSetups.Find"/>): those on it and under it,
        /// only those on the avatar's root object itself for the avatar (not the rest of the avatar).
        /// </summary>
        public static List<FaceTrackingSetups.Setup> Brought(GameObject gameObject, Transform root) =>
            gameObject == null || root == null ? new List<FaceTrackingSetups.Setup>()
                : FaceTrackingSetups.Find(root).Where(s => !s.Native && (gameObject.transform == root ? s.Object == gameObject : s.Object.transform.IsChildOf(gameObject.transform))).ToList();

        /// <summary>
        /// Whether a controller is part of the face tracking <paramref name="gameObject"/> brings: it reads the tracked values
        /// that setup declares (its template's debug display too).
        /// </summary>
        public static Func<AnimatorController, bool> Part(GameObject gameObject, Transform root)
        {
            var setups = Brought(gameObject, root);
            return controller => controller != null && setups.Any(s => FaceTrackingSetups.PartOf(s, controller));
        }

        /// <summary>
        /// The controllers on <paramref name="setup"/> and under it with where each puts its curves (paths from the avatar;
        /// null for a curve VRCFury deletes) and the component merging it: VRCFury Full Controllers (their binding rewrites),
        /// Animators below the avatar and Modular Avatar merges. On the avatar itself: its own playable layers, and what
        /// components on its root object merge (not the rest of the avatar under it).
        /// </summary>
        public static IEnumerable<(AnimatorController controller, Func<string, string> moved, Component by)> Controllers(GameObject setup, Transform root)
        {
            bool avatar = setup.transform == root;
            if (avatar)
            {
                var descriptor = root.GetComponent<VRCAvatarDescriptor>();
                foreach (var layer in descriptor != null ? descriptor.baseAnimationLayers ?? Array.Empty<VRCAvatarDescriptor.CustomAnimLayer>() : Array.Empty<VRCAvatarDescriptor.CustomAnimLayer>())
                    if (!layer.isDefault && layer.animatorController is AnimatorController own) yield return (own, p => p, descriptor);
            }
            foreach (var (component, feature, kind) in VrcFury.Features(setup))
            {
                if (kind != "FullController" || avatar && component.gameObject != setup) continue;
                var rules = (VrcFury.Field(feature, "rewriteBindings") as IEnumerable)?.Cast<object>().Where(r => r != null)
                    .Select(r => (from: r.GetType().GetField("from")?.GetValue(r) as string ?? "", to: r.GetType().GetField("to")?.GetValue(r) as string ?? "",
                        delete: r.GetType().GetField("delete")?.GetValue(r) is bool d && d)).ToList() ?? new List<(string, string, bool)>();
                string Moved(string path)
                {
                    foreach (var (from, to, delete) in rules)
                    {
                        if (from.Length > 0 && path != from && !path.StartsWith(from + "/", StringComparison.Ordinal)) continue;
                        if (delete) return null;
                        return from.Length == 0 ? (to.Length == 0 ? path : to + "/" + path) : to + path.Substring(from.Length);
                    }
                    return path;
                }
                foreach (var controller in FullControllers(feature)) yield return (controller, Moved, component);
            }
            // An Animator below the avatar animates from its own object; a Modular Avatar merge from its object too.
            if (!avatar)
                foreach (var animator in setup.GetComponentsInChildren<Animator>(true))
                    if (animator.transform != root && AvatarScope.Of(animator.transform, root) && animator.runtimeAnimatorController is AnimatorController controller)
                        yield return (controller, Under(animator.transform, root), animator);
            foreach (var merge in avatar ? setup.GetComponents<MonoBehaviour>() : setup.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (merge == null || !ModularAvatar.IsComponent(merge) || !AvatarScope.Of(merge.transform, root)) continue;
                foreach (var controller in References(merge).OfType<AnimatorController>().Distinct())
                    yield return (controller, Under(merge.transform, root), merge);
            }
        }

        /// <summary>The controllers a VRCFury Full Controller feature merges.</summary>
        public static IEnumerable<AnimatorController> FullControllers(object feature) =>
            (VrcFury.Field(feature, "controllers") as IEnumerable)?.Cast<object>()
                .Select(e => e == null ? null : VrcFury.ObjectReference(e.GetType().GetField("controller")?.GetValue(e)) as AnimatorController)
                .Where(c => c != null) ?? Enumerable.Empty<AnimatorController>();

        // Paths from <paramref name="from"/> said from the avatar; one with nothing there under it names the avatar's own
        // object (a setup made for the face, "Body", wherever its merge sits).
        private static Func<string, string> Under(Transform from, Transform root)
        {
            string prefix = AnimationUtility.CalculateTransformPath(from, root);
            return path => prefix.Length == 0 || (path.Length > 0 && from.Find(path) == null && root.Find(path) != null) ? path
                : path.Length == 0 ? prefix : prefix + "/" + path;
        }

        /// <summary>The objects a component refers to (its serialized object references).</summary>
        public static IEnumerable<Object> References(Component component)
        {
            using (var serialized = new SerializedObject(component))
            {
                var property = serialized.GetIterator();
                while (property.Next(true))
                    if (property.propertyType == SerializedPropertyType.ObjectReference && property.objectReferenceValue != null)
                        yield return property.objectReferenceValue;
            }
        }

        // ---- What a controller drives with tracked values -----------------------------------------------------------

        private static readonly Regex EyeMuscle = new Regex(@"^(?:Left|Right) Eye (?:Down-Up|In-Out)$", RegexOptions.CultureInvariant);

        /// <summary>What a controller moves with tracked values: the blendshapes each value drives ("path/blendShape.Name"), and the eyes.</summary>
        public sealed class TrackingDrives
        {
            public readonly Dictionary<string, HashSet<string>> Shapes = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
            public bool Eyes;
        }

        /// <summary>
        /// What <paramref name="controller"/> drives with tracked values: per value (<see cref="FaceTrackingSetups.Value"/>),
        /// the blendshapes of the clips under the blend trees reading it (a direct tree's child under its own value) and of
        /// the states transitions enter on it, and whether it moves an eye's muscles.
        /// </summary>
        public static TrackingDrives Drives(AnimatorController controller) =>
            Drives(controller != null ? (controller.layers ?? Array.Empty<AnimatorControllerLayer>()).Select(l => l.stateMachine) : Enumerable.Empty<AnimatorStateMachine>());

        /// <summary>What the layers with these state machines drive with tracked values (<see cref="Drives(AnimatorController)"/>).</summary>
        public static TrackingDrives Drives(IEnumerable<AnimatorStateMachine> layers)
        {
            var drives = new TrackingDrives();
            void Add(string value, Motion motion, HashSet<Object> seen)
            {
                if (motion == null || !seen.Add(motion)) return;
                if (motion is BlendTree tree) { foreach (var child in tree.children) Add(value, child.motion, seen); return; }
                if (!(motion is AnimationClip clip)) return;
                if (!drives.Shapes.TryGetValue(value, out var shapes)) drives.Shapes[value] = shapes = new HashSet<string>(StringComparer.Ordinal);
                foreach (var binding in AnimationUtility.GetCurveBindings(clip))
                {
                    if (binding.type == typeof(SkinnedMeshRenderer) && binding.propertyName.StartsWith("blendShape.", StringComparison.Ordinal)) shapes.Add(binding.path + "/" + binding.propertyName);
                    else if (binding.type == typeof(Animator) && EyeMuscle.IsMatch(binding.propertyName)) drives.Eyes = true;
                }
            }
            var trees = new HashSet<BlendTree>();
            void Trees(Motion motion)
            {
                if (!(motion is BlendTree tree) || !trees.Add(tree)) return;
                var read = new[] { tree.blendParameter, tree.blendType == BlendTreeType.Simple1D || tree.blendType == BlendTreeType.Direct ? null : tree.blendParameterY }
                    .Select(FaceTrackingSetups.Value).Where(v => v != null).Distinct().ToList();
                foreach (var value in read) Add(value, tree, new HashSet<Object>());
                if (tree.blendType == BlendTreeType.Direct)
                    foreach (var child in tree.children)
                        if (FaceTrackingSetups.Value(child.directBlendParameter) is string value) Add(value, child.motion, new HashSet<Object>());
                foreach (var child in tree.children) Trees(child.motion);
            }
            // The motions of the states a transition can enter: its state, or every state of the state machine it enters.
            IEnumerable<Motion> Entered(AnimatorStateMachine machine, HashSet<AnimatorStateMachine> seen)
            {
                if (machine == null || !seen.Add(machine)) yield break;
                foreach (var child in machine.states) if (child.state != null) yield return child.state.motion;
                foreach (var child in machine.stateMachines) foreach (var motion in Entered(child.stateMachine, seen)) yield return motion;
            }
            // A state entered on tracked values ("v2/JawOpen" greater than 0.5) moves what its motion moves with them.
            void Transitions(IEnumerable<AnimatorTransitionBase> transitions)
            {
                foreach (var transition in transitions ?? Array.Empty<AnimatorTransitionBase>())
                {
                    if (transition == null) continue;
                    var motions = transition.destinationState != null ? new[] { transition.destinationState.motion }
                        : Entered(transition.destinationStateMachine, new HashSet<AnimatorStateMachine>()).ToArray();
                    foreach (var value in transition.conditions.Select(c => FaceTrackingSetups.Value(c.parameter)).Where(v => v != null).Distinct())
                        foreach (var motion in motions) Add(value, motion, new HashSet<Object>());
                }
            }
            var machines = new HashSet<AnimatorStateMachine>();
            void Machine(AnimatorStateMachine machine)
            {
                if (machine == null || !machines.Add(machine)) return;
                Transitions(machine.anyStateTransitions);
                Transitions(machine.entryTransitions);
                foreach (var child in machine.states)
                {
                    if (child.state == null) continue;
                    Trees(child.state.motion);
                    Transitions(child.state.transitions);
                }
                foreach (var child in machine.stateMachines)
                {
                    Transitions(machine.GetStateMachineTransitions(child.stateMachine));
                    Machine(child.stateMachine);
                }
            }
            foreach (var layer in layers) Machine(layer);
            foreach (var empty in drives.Shapes.Where(p => p.Value.Count == 0).Select(p => p.Key).ToList()) drives.Shapes.Remove(empty);
            return drives;
        }
    }
}
