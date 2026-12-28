using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using VRC.SDK3.Avatars.Components;
using VRC.SDK3.Avatars.ScriptableObjects;
using Object = UnityEngine.Object;

namespace Orbiters.Toolkit.Editor.VRChat
{
    /// <summary>
    /// The one definition of a face tracking setup: what BRINGS tracking to the avatar, not what reads it. VRChat's native
    /// face tracking (on the descriptor, Pawlygon's component, a VRCFury Full Controller's), or an object whose expression
    /// parameters declare the tracked expression values VRCFaceTracking sends (an OSC app drives only declared parameters)
    /// with a controller of its own reading them: a VRCFury Full Controller, Modular Avatar's parameters with the animators
    /// merged beside them, or the avatar descriptor with its playable layers. A controller reading tracked values that its
    /// own object does not declare reacts to tracking (ears, a cheek squish, eye shine), however much it moves.
    /// </summary>
    public static class FaceTrackingSetups
    {
        /// <summary>
        /// The tracked values a setup declares at least. Every template declares dozens (Unified Expressions 29 to 38,
        /// SRanipal avatars 19 to 21); the smallest that brings tracking alone, Adjerry91's eye rotation, three. No avatar's
        /// own parameters in the projects measured declares even one.
        /// </summary>
        public const int MinimumValues = 3;

        /// <summary>
        /// What brings face tracking to an avatar: the object, the component on it, and either VRChat's native face
        /// tracking or the tracked values it declares with the controllers using them.
        /// </summary>
        public sealed class Setup
        {
            /// <summary>The object bringing it: the avatar's root for the descriptor's own.</summary>
            public GameObject Object;
            /// <summary>The component bringing it: a VRCFury component, Modular Avatar's parameters, Pawlygon's, the descriptor.</summary>
            public Component By;
            /// <summary>VRChat's native face tracking (Pawlygon's component, the descriptor's or a VRCFury Full Controller's own).</summary>
            public bool Native;
            /// <summary>What it is, inside a sentence: "a VRCFury Full Controller", "the avatar's own parameters".</summary>
            public string Kind;
            /// <summary>The asset declaring <see cref="Values"/> (expression parameters), when one does.</summary>
            public Object Parameters;
            /// <summary>The tracked values it declares (<see cref="Value"/>), none when native.</summary>
            public readonly HashSet<string> Values = new HashSet<string>(StringComparer.Ordinal);
            /// <summary>Its controllers that read them.</summary>
            public readonly List<AnimatorController> Controllers = new List<AnimatorController>();
        }

        // Whether tracking is on, not a tracked value: avatars read these to step aside.
        private static readonly Regex State = new Regex(@"^(?:EyeTrackingActive|LipTrackingActive|ExpressionTrackingActive|EyeDilationEnable|FacialExpressionsDisabled?)$", RegexOptions.CultureInvariant);
        // SRanipal's names (the first templates and avatars made for them): "LeftEyeX", "EyesY", "JawOpenSuck", "SmileSadRight".
        private static readonly Regex Sranipal = new Regex(
            @"^(?:(?:Left|Right|Combined)?Eyes?(?:X|Y|Lid|LidExpanded|LidExpandedSqueeze|Widen|Squeeze|Dilation|PupilDiameter|Constrict)" +
            @"|Jaw(?:Open|X|Left|Right|Forward)\w*" +
            @"|MaxDilation" +
            @"|Mouth(?:Upper|Lower|Ape|Pout|Smile|Sad|X|Raiser|Stretch|Tightener|Press|Closed|Funnel|Pucker|Overlay)\w*" +
            @"|(?:SmileSad|SmileFrown|SmileFull)(?:Left|Right)?" +
            @"|Cheek(?:Puff|Suck|Squint)\w*" +
            @"|Tongue(?:Steps|LongStep|X|Y|Out|Roll|Up|Down|Left|Right|Twist)\w*" +
            @"|Brows?(?:Expression|Up|Down|Inner|Outer|Pinch|Lowerer)\w*" +
            @"|(?:Lip|Lips)(?:Suck|Funnel|Pucker)\w*" +
            @"|NoseSneer\w*)$", RegexOptions.CultureInvariant);
        // A binary-encoded value's parts: "JawOpen1", "…2", "…4" up to "…128", "…Negative" (one part, never "4" of "64").
        private static readonly Regex BinaryPart = new Regex(@"(?<!\d)(?:1|2|4|8|16|32|64|128|Negative)$", RegexOptions.CultureInvariant);
        // OSCmooth's copies of a value: "OSCm/Proxy/…", "OSCm/Smooth/…" (folders), "OSCm_…" (its first prefix), and
        // "…OSCm_Proxy", "…OSCm_Smoother", "…OSCm_SmootherRemote" (its suffixes).
        private static readonly Regex OscmoothPrefix = new Regex(@"^OSCm(?:/[A-Za-z]+/|_)", RegexOptions.CultureInvariant);
        private static readonly Regex OscmoothSuffix = new Regex(@"OSCm_[A-Za-z]+$", RegexOptions.CultureInvariant);

        /// <summary>
        /// The tracked expression value a parameter carries, without OSCmooth's names around it, its folders and binary
        /// parts: "FT/v2/JawOpen4", "FT/v2/JawOpen64" and "OSCm/Proxy/FT/v2/JawOpen" are "v2/JawOpen"; "LeftEyeX" (SRanipal),
        /// "LeftEyeXOSCm_Proxy" and "OSCm/Proxy/LeftEyeX" are "LeftEyeX". Null for anything else, and for the switches saying
        /// whether tracking is on ("EyeTrackingActive").
        /// </summary>
        public static string Value(string parameter)
        {
            if (string.IsNullOrEmpty(parameter)) return null;
            if (Known.TryGetValue(parameter, out string known)) return known;
            if (Known.Count >= KeptNames) Known.Clear();
            return Known[parameter] = ReadValue(parameter);
        }

        // What a name says never changes, and an avatar's controllers name the same few hundred parameters thousands of times:
        // each is matched once. Asked from worker threads too.
        private static readonly ConcurrentDictionary<string, string> Known = new ConcurrentDictionary<string, string>(StringComparer.Ordinal);
        private const int KeptNames = 20000;

        private static string ReadValue(string parameter)
        {
            string name = OscmoothSuffix.Replace(OscmoothPrefix.Replace(parameter, ""), "");
            int unified = name.IndexOf("v2/", StringComparison.Ordinal);
            if (unified >= 0)
            {
                name = BinaryPart.Replace(name.Substring(unified + 3), "");
                return name.Length == 0 || State.IsMatch(name) ? null : "v2/" + name;
            }
            // "FT/" is a creator's folder as much as face tracking's ("FT/Hat"): only a tracked name under it counts.
            if (name.StartsWith("FT/", StringComparison.Ordinal)) name = name.Substring(3);
            name = BinaryPart.Replace(name, "");
            return Sranipal.IsMatch(name) && !State.IsMatch(name) ? name : null;
        }

        /// <summary>A switch saying whether tracking is on ("EyeTrackingActive", "FT/LipTrackingActive").</summary>
        public static bool IsState(string parameter) =>
            !string.IsNullOrEmpty(parameter) && State.IsMatch(parameter.Substring(parameter.LastIndexOf('/') + 1));

        // A controller the avatar runs, and which of the parameter names it reads are the avatar's (VRCFury renames those of
        // a Full Controller it does not keep global).
        private sealed class Reader
        {
            public AnimatorController Controller;
            public Func<string, bool> Reaches;
        }

        /// <summary>Every face tracking setup of the avatar of <paramref name="root"/>, left out of uploads (EditorOnly) ones not.</summary>
        public static List<Setup> Find(Transform root)
        {
            var found = new List<Setup>();
            if (root == null) return found;
            var descriptor = root.GetComponent<VRCAvatarDescriptor>();
            if (descriptor != null && NativeOn(descriptor))
                found.Add(new Setup { Object = root.gameObject, By = descriptor, Native = true, Kind = "native face tracking on the avatar descriptor" });
            var merges = new List<(MonoBehaviour component, AnimatorController controller)>();
            foreach (var component in AvatarScope.Components<MonoBehaviour>(root))
            {
                if (component == null || AvatarScope.LeftOut(component.transform, root)) continue;
                string type = component.GetType().FullName ?? "";
                if (type == "Pawlygon.FaceTracking.PawlygonFaceTracking")
                    found.Add(new Setup { Object = component.gameObject, By = component, Native = true, Kind = "Pawlygon native face tracking" });
                else if (type == "nadena.dev.modular_avatar.core.ModularAvatarMergeAnimator" && Controller(Reference(component, "animator") as RuntimeAnimatorController) is AnimatorController merged)
                    merges.Add((component, merged));
            }
            var candidates = new List<Setup>();
            var readers = new List<Reader>();
            foreach (var (component, feature, kind) in VrcFury.Features(root.gameObject))
            {
                if (kind != "FullController" || !AvatarScope.Of(component.transform, root) || AvatarScope.LeftOut(component.transform, root)) continue;
                if (VrcFury.Field(feature, "faceTrackingBlendshapeSets") is IList sets && sets.Count > 0)
                    found.Add(new Setup { Object = component.gameObject, By = component, Native = true, Kind = "native face tracking in a VRCFury Full Controller" });
                var setup = new Setup { Object = component.gameObject, By = component, Kind = "a VRCFury Full Controller" };
                var declared = new HashSet<string>(StringComparer.Ordinal);
                foreach (var entry in Entries(feature, "prms"))
                {
                    var parameters = VrcFury.ObjectReference(VrcFury.Field(entry, "parameters")) as VRCExpressionParameters;
                    if (parameters == null) continue;
                    setup.Parameters = setup.Parameters ?? parameters;
                    foreach (var p in parameters.parameters ?? Array.Empty<VRCExpressionParameters.Parameter>())
                        if (p != null && !string.IsNullOrEmpty(p.name)) declared.Add(p.name);
                }
                // VRCFury renames the parameters it does not keep global: an OSC app can't reach those.
                foreach (string name in declared)
                    if (Value(name) is string value && VrcFury.IsGlobalParameter(feature, name)) setup.Values.Add(value);
                var global = feature;
                foreach (var entry in Entries(feature, "controllers"))
                    if (Controller(VrcFury.ObjectReference(VrcFury.Field(entry, "controller")) as RuntimeAnimatorController) is AnimatorController controller)
                    {
                        setup.Controllers.Add(controller);
                        readers.Add(new Reader { Controller = controller, Reaches = name => VrcFury.IsGlobalParameter(global, name, declared.Contains(name)) });
                    }
                candidates.Add(setup);
            }
            foreach (var (_, controller) in merges) readers.Add(new Reader { Controller = controller, Reaches = _ => true });
            foreach (var component in AvatarScope.Components<MonoBehaviour>(root))
            {
                if (component == null || component.GetType().FullName != "nadena.dev.modular_avatar.core.ModularAvatarParameters" || AvatarScope.LeftOut(component.transform, root)) continue;
                var setup = new Setup { Object = component.gameObject, By = component, Kind = "Modular Avatar parameters" };
                foreach (var p in ModularAvatar.Parameters(component))
                    if (!p.Internal && Value(p.Avatar) is string value) setup.Values.Add(value);
                // Its animators: the merges on its object and under it.
                foreach (var (merge, controller) in merges)
                    if (merge.transform.IsChildOf(component.transform)) setup.Controllers.Add(controller);
                candidates.Add(setup);
            }
            if (descriptor != null)
            {
                var layers = (descriptor.baseAnimationLayers ?? Array.Empty<VRCAvatarDescriptor.CustomAnimLayer>())
                    .Concat(descriptor.specialAnimationLayers ?? Array.Empty<VRCAvatarDescriptor.CustomAnimLayer>())
                    .Where(layer => !layer.isDefault).Select(layer => Controller(layer.animatorController)).Where(c => c != null).ToList();
                foreach (var controller in layers) readers.Add(new Reader { Controller = controller, Reaches = _ => true });
                if (descriptor.customExpressions && descriptor.expressionParameters != null)
                {
                    var setup = new Setup { Object = root.gameObject, By = descriptor, Kind = "the avatar's own parameters", Parameters = descriptor.expressionParameters };
                    foreach (var p in descriptor.expressionParameters.parameters ?? Array.Empty<VRCExpressionParameters.Parameter>())
                        if (p != null && Value(p.name) is string value) setup.Values.Add(value);
                    setup.Controllers.AddRange(layers);
                    candidates.Add(setup);
                }
            }
            candidates.RemoveAll(s => s.Values.Count < MinimumValues);
            // Read by a controller of its own (a Full Controller's, the animators merged with Modular Avatar's parameters, the
            // descriptor's playable layers)...
            var claimed = new HashSet<AnimatorController>();
            foreach (var setup in candidates.ToList())
            {
                var reading = setup.Controllers.Where(c => c != null && Reads(c).Overlaps(setup.Values)).Distinct().ToList();
                setup.Controllers.Clear();
                if (reading.Count == 0) continue;
                setup.Controllers.AddRange(reading);
                claimed.UnionWith(reading);
                found.Add(setup);
                candidates.Remove(setup);
            }
            // ...or by another one on the avatar no setup has already (parameters declared on one object or component, read
            // by a Full Controller beside or below it).
            foreach (var setup in candidates)
            {
                var reading = readers.Where(r => !claimed.Contains(r.Controller) && Reaches(r, setup.Values)).Select(r => r.Controller).Distinct().ToList();
                if (reading.Count == 0) continue;
                setup.Controllers.AddRange(reading);
                claimed.UnionWith(reading);
                found.Add(setup);
            }
            // One setup brought by several objects of one prefab (a template's eye rotation under its face tracking) is the
            // outermost one's: leaving that out leaves out the rest.
            foreach (var inner in found.Where(s => !s.Native).ToList())
            {
                var outer = found.FirstOrDefault(s => s != inner && !s.Native && s.Object != root.gameObject &&
                                                      (inner.Object.transform.IsChildOf(s.Object.transform) && inner.Object != s.Object || inner.Object == s.Object && found.IndexOf(s) < found.IndexOf(inner)));
                if (outer == null) continue;
                outer.Values.UnionWith(inner.Values);
                outer.Controllers.AddRange(inner.Controllers.Where(c => !outer.Controllers.Contains(c)));
                found.Remove(inner);
            }
            return found;
        }

        // Whether the reader reads one of these values under a name of the avatar's.
        private static bool Reaches(Reader reader, HashSet<string> values) =>
            Reads(reader.Controller).Overlaps(values) &&
            (reader.Controller.parameters ?? Array.Empty<AnimatorControllerParameter>()).Any(p => Value(p.name) is string value && values.Contains(value) && reader.Reaches(p.name));

        /// <summary>Whether <paramref name="controller"/> reads one of the tracked values <paramref name="setup"/> brings: part of it.</summary>
        public static bool PartOf(Setup setup, AnimatorController controller) =>
            setup != null && controller != null && (setup.Controllers.Contains(controller) || Reads(controller).Overlaps(setup.Values));

        private static IEnumerable<object> Entries(object feature, string field) =>
            (VrcFury.Field(feature, field) as IEnumerable)?.Cast<object>().Where(e => e != null) ?? Enumerable.Empty<object>();

        private static AnimatorController Controller(RuntimeAnimatorController controller) =>
            controller is AnimatorOverrideController overrides ? overrides.runtimeAnimatorController as AnimatorController : controller as AnimatorController;

        private static Object Reference(Component component, string property)
        {
            using (var serialized = new SerializedObject(component))
                return serialized.FindProperty(property)?.objectReferenceValue;
        }

        // Read through the serialized field: SDKs older than 3.10.6 have none.
        private static bool NativeOn(VRCAvatarDescriptor descriptor)
        {
            using (var serialized = new SerializedObject(descriptor))
                return serialized.FindProperty("enableFaceTracking")?.boolValue == true;
        }

        // ---- What a controller reads ------------------------------------------------------------------------------

        private static readonly Dictionary<int, (int dirty, HashSet<string> values)> Read = new Dictionary<int, (int, HashSet<string>)>();

        [InitializeOnLoadMethod]
        private static void ForgetOnProjectChange() => EditorApplication.projectChanged += Read.Clear;

        /// <summary>
        /// The tracked values <paramref name="controller"/> reads (<see cref="Value"/>): in its transitions' conditions, its
        /// blend trees and its states' speed, time and mirror parameters. Read again only once the controller changed.
        /// </summary>
        public static HashSet<string> Reads(AnimatorController controller)
        {
            if (controller == null) return new HashSet<string>(StringComparer.Ordinal);
            int id = controller.GetInstanceID(), dirty = EditorUtility.GetDirtyCount(controller);
            if (Read.TryGetValue(id, out var known) && known.dirty == dirty) return known.values;
            var values = new HashSet<string>(StringComparer.Ordinal);
            var seen = new HashSet<Object>();
            foreach (var layer in controller.layers ?? Array.Empty<AnimatorControllerLayer>()) Reads(layer.stateMachine, values, seen);
            Read[id] = (dirty, values);
            return values;
        }

        /// <summary>The tracked values one layer (its state machine) reads, as <see cref="Reads(AnimatorController)"/>.</summary>
        public static HashSet<string> Reads(AnimatorStateMachine layer)
        {
            var values = new HashSet<string>(StringComparer.Ordinal);
            Reads(layer, values, new HashSet<Object>());
            return values;
        }

        private static void Reads(AnimatorStateMachine layer, HashSet<string> values, HashSet<Object> seen)
        {
            void Add(string parameter) { if (Value(parameter) is string value) values.Add(value); }
            void Conditions(IEnumerable<AnimatorTransitionBase> transitions)
            {
                foreach (var transition in transitions ?? Array.Empty<AnimatorTransitionBase>())
                    if (transition != null) foreach (var condition in transition.conditions) Add(condition.parameter);
            }
            void Motion(Motion motion)
            {
                if (!(motion is BlendTree tree) || !seen.Add(tree)) return;
                Add(tree.blendParameter);
                if (tree.blendType != BlendTreeType.Simple1D && tree.blendType != BlendTreeType.Direct) Add(tree.blendParameterY);
                foreach (var child in tree.children)
                {
                    if (tree.blendType == BlendTreeType.Direct) Add(child.directBlendParameter);
                    Motion(child.motion);
                }
            }
            void Machine(AnimatorStateMachine machine)
            {
                if (machine == null || !seen.Add(machine)) return;
                Conditions(machine.anyStateTransitions);
                Conditions(machine.entryTransitions);
                foreach (var child in machine.states)
                {
                    var state = child.state;
                    if (state == null) continue;
                    Conditions(state.transitions);
                    Motion(state.motion);
                    if (state.speedParameterActive) Add(state.speedParameter);
                    if (state.timeParameterActive) Add(state.timeParameter);
                    if (state.mirrorParameterActive) Add(state.mirrorParameter);
                    if (state.cycleOffsetParameterActive) Add(state.cycleOffsetParameter);
                }
                foreach (var child in machine.stateMachines)
                {
                    Conditions(machine.GetStateMachineTransitions(child.stateMachine));
                    Machine(child.stateMachine);
                }
            }
            Machine(layer);
        }
    }
}
