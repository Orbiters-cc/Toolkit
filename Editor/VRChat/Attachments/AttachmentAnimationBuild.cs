using System;
using System.Collections.Generic;
using System.Linq;
using Orbiters.Toolkit.Armature;
using Orbiters.Toolkit.Editor.Animations;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using VRC.SDK3.Avatars.Components;
using VRC.SDK3A.Editor;
using VRC.SDK3.Dynamics.PhysBone.Components;
using Object = UnityEngine.Object;

namespace Orbiters.Toolkit.Editor.VRChat.Attachments
{
    /// <summary>Build-copy animation ownership and path mapping for attachments without VRCFury.</summary>
    [InitializeOnLoad]
    public sealed class AttachmentAnimationBuild
    {
        private const string CacheFolder = "Assets/OrbitersToolkitBuildCache";
        private static readonly List<AttachmentAnimationBuild> Builds = new List<AttachmentAnimationBuild>();
        private static readonly HashSet<AnimatorController> OwnedControllers = new HashSet<AnimatorController>();
        private static bool createdCacheFolder;
        private readonly GameObject root;
        private readonly Dictionary<Transform, Original> original = new Dictionary<Transform, Original>();
        private readonly List<Graph> graphs = new List<Graph>();
        // Every graph's copies (the build's own objects, copied or changed in place): one graph's are never another's to take.
        private readonly HashSet<Object> copies = new HashSet<Object>();
        private readonly Dictionary<Transform, List<Transform>> activationCopies = new Dictionary<Transform, List<Transform>>();
        // Objects a nested Animator's clips animate that a step moved out of its reach, with that animator's object.
        private readonly HashSet<(Transform AnimatorRoot, Transform Target, AnimationClip Clip)> unreachable = new HashSet<(Transform, Transform, AnimationClip)>();
        // Each object's name when the build first saw it, for what is said to the person.
        private readonly Dictionary<Transform, string> names = new Dictionary<Transform, string>();
        // The nested Animators that was said about: once each.
        private readonly HashSet<Transform> said = new HashSet<Transform>();
        private string assetPath, meshesPath;
        private AnimatorController container;
        private AttachmentBuildMeshes meshes;
        // Raised whenever a graph or a copy is added: the lists below are made again only then.
        private int version;
        private int listed = -1;
        private List<(AnimationClip Clip, Transform AnimatorRoot)> clips;
        private List<(Object Copy, Transform AnimatorRoot)> owned;

        private sealed class Original
        {
            public Transform Parent;
            public Matrix4x4 ParentWorld;
            public Vector3 Position, LocalPosition, LocalScale;
            public Quaternion Rotation, LocalRotation;
            public bool Active;
        }

        static AttachmentAnimationBuild()
        {
            EditorApplication.delayCall += DeleteStaleCache;
        }

        // Releases the builds whose copy is gone, once nothing builds; listened to only while a build is open.
        private static void ReleaseGone()
        {
            if (VrcSdkBuilds.Building || BuildPipeline.isBuildingPlayer || EditorApplication.isCompiling) return;
            foreach (var build in Builds.Where(b => b.root == null).ToArray()) build.Release();
        }

        // Build data left by a build that never finished (editor closed or crashed, scripts reloaded mid-build). Not while
        // entering or in play mode: the play mode avatar may still use it.
        private static void DeleteStaleCache()
        {
            if (Builds.Count > 0 || VrcSdkBuilds.Building || EditorApplication.isPlayingOrWillChangePlaymode || !AssetDatabase.IsValidFolder(CacheFolder)) return;
            foreach (var guid in AssetDatabase.FindAssets("", new[] { CacheFolder }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (System.IO.Path.GetFileName(path).StartsWith("attachment-", StringComparison.Ordinal)) AssetDatabase.DeleteAsset(path);
            }
            if (AssetDatabase.FindAssets("", new[] { CacheFolder }).Length == 0) AssetDatabase.DeleteAsset(CacheFolder);
        }

        public static bool Owns(AnimatorController controller) => controller != null && OwnedControllers.Contains(controller);

        /// <summary>Build data a build step may change: in memory, in this build cache or in VRCFury's temporary builds. Never a source asset.</summary>
        public static bool IsBuildData(Object value)
        {
            if (value == null) return false;
            string path = AssetDatabase.GetAssetPath(value).Replace('\\', '/');
            return path.Length == 0 || path.StartsWith(CacheFolder + "/", StringComparison.Ordinal) ||
                   path.IndexOf("com.vrcfury.temp", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private AttachmentAnimationBuild(GameObject avatar)
        {
            root = avatar;
            foreach (var t in avatar.GetComponentsInChildren<Transform>(true))
                original[t] = new Original
                {
                    Parent = t.parent, ParentWorld = t.parent == null ? Matrix4x4.identity : t.parent.localToWorldMatrix,
                    Position = t.position, Rotation = t.rotation, LocalPosition = t.localPosition,
                    LocalRotation = t.localRotation, LocalScale = t.localScale, Active = t.gameObject.activeSelf
                };
        }

        /// <summary>
        /// The build's own copies of the avatar's animations, taken the first time a step asks. Each later ask takes in the
        /// controllers a step put on the avatar since (VRCFury's, built after a step that ran before it took the copies):
        /// what the steps after rename, move or merge then reaches the controllers that play.
        /// </summary>
        public static AttachmentAnimationBuild Prepare(GameObject avatar)
        {
            var build = For(avatar);
            try { build.CloneControllers(); return build; }
            catch { build.Release(); throw; }
        }

        /// <summary>
        /// Makes objects created for this build copy (meshes, materials) assets until the build is released, without
        /// taking over the avatar's animations. The SDK saves the copy as a prefab: in-memory objects would be left out.
        /// Nothing is written to the disk until <see cref="Save"/>, the build's last step.
        /// </summary>
        public static void Keep(GameObject avatar, IEnumerable<Object> values)
        {
            var created = values.ToList();
            if (created.Count == 0) return;
            var build = For(avatar);
            foreach (var value in created) build.Persist(value);
        }

        /// <summary>
        /// Writes all of the copy's build data (objects kept and animations copied by every step) once, at the end of the
        /// build, before the SDK saves the copy as a prefab. Each write of a big controller is seconds (a text file and its
        /// import), so the steps before only add to it.
        /// </summary>
        public static void Save(GameObject avatar)
        {
            var build = Builds.FirstOrDefault(b => b.root == avatar);
            if (build == null) return;
            if (build.container != null) AssetDatabase.SaveAssetIfDirty(build.container);
            if (build.meshes != null) AssetDatabase.SaveAssetIfDirty(build.meshes);
        }

        private static AttachmentAnimationBuild For(GameObject avatar)
        {
            var existing = Builds.FirstOrDefault(b => b.root == avatar);
            if (existing != null) return existing;
            var build = new AttachmentAnimationBuild(avatar);
            if (Builds.Count == 0)
            {
                EditorApplication.update -= ReleaseGone;
                EditorApplication.update += ReleaseGone;
            }
            Builds.Add(build);
            return build;
        }

        // Copies what the avatar plays and the build doesn't own yet, each animator's in a graph of its own: its paths are
        // those of the hierarchy now, which what a step added since binds (a graph taken earlier knows the paths of then).
        private void CloneControllers()
        {
            // Override controllers first: copying what they wrap where it is would change the clips their overrides name.
            CloneControllers(value => value is AnimatorOverrideController);
            CloneControllers(value => !(value is AnimatorOverrideController));
        }

        private void CloneControllers(Func<Object, bool> takes)
        {
            bool New(Object value) => value != null && !copies.Contains(value) && takes(value);
            var byRoot = new Dictionary<Transform, Graph>();
            Graph GraphFor(Transform t)
            {
                if (!byRoot.TryGetValue(t, out var graph))
                {
                    graph = new Graph(this, t);
                    byRoot[t] = graph;
                    foreach (var below in t.GetComponentsInChildren<Transform>(true)) names.TryAdd(below, below.name);
                    graphs.Add(graph);
                    version++;
                }
                return graph;
            }
            foreach (var descriptor in root.GetComponentsInChildren<VRCAvatarDescriptor>(true))
            {
                bool Adopts(VRCAvatarDescriptor.CustomAnimLayer[] layers) =>
                    layers != null && layers.Any(l => !l.isDefault && New(l.animatorController) || New(l.mask));
                if (!Adopts(descriptor.baseAnimationLayers) && !Adopts(descriptor.specialAnimationLayers)) continue;
                var graph = GraphFor(descriptor.transform);
                descriptor.baseAnimationLayers = CloneLayers(descriptor.baseAnimationLayers, graph, New);
                descriptor.specialAnimationLayers = CloneLayers(descriptor.specialAnimationLayers, graph, New);
            }
            foreach (var animator in root.GetComponentsInChildren<Animator>(true))
                if (New(animator.runtimeAnimatorController))
                    animator.runtimeAnimatorController = (RuntimeAnimatorController)GraphFor(animator.transform).Clone(animator.runtimeAnimatorController);
            // Legacy Animation components play their clips from their own object too.
            foreach (var animation in root.GetComponentsInChildren<Animation>(true))
                if (LegacyAnimationClips.Of(animation).Any(New))
                {
                    var graph = GraphFor(animation.transform);
                    LegacyAnimationClips.Replace(animation, clip => New(clip) ? (AnimationClip)graph.Clone(clip) : clip);
                }
        }

        private static VRCAvatarDescriptor.CustomAnimLayer[] CloneLayers(VRCAvatarDescriptor.CustomAnimLayer[] source, Graph graph, Func<Object, bool> isNew)
        {
            if (source == null) return null;
            var layers = (VRCAvatarDescriptor.CustomAnimLayer[])source.Clone();
            for (int i = 0; i < layers.Length; i++)
            {
                if (!layers[i].isDefault && isNew(layers[i].animatorController))
                    layers[i].animatorController = (RuntimeAnimatorController)graph.Clone(layers[i].animatorController);
                if (isNew(layers[i].mask)) layers[i].mask = (AvatarMask)graph.Clone(layers[i].mask);
            }
            return layers;
        }

        /// <summary>Makes an object created for this build copy (a mesh, a clip) an asset until the build is released.</summary>
        public void Keep(Object value) => Persist(value);

        /// <summary>
        /// The build's copies of the avatar's animation data (controllers, state machines, states, transitions, behaviours,
        /// blend trees, clips, masks): a build step may change them.
        /// </summary>
        public IEnumerable<Object> Owned => OwnedByAnimator.Select(o => o.Copy).Distinct();

        /// <summary>The build's copies of the clips, each with the object its paths start from (the avatar's, or a nested Animator's).</summary>
        public IEnumerable<(AnimationClip Clip, Transform AnimatorRoot)> Clips
        {
            get
            {
                List();
                // A later step may have destroyed a copy it no longer needed.
                return clips.Where(c => c.Clip != null);
            }
        }

        /// <summary>
        /// <see cref="Owned"/>, each with the object the animator it plays in starts from (paths in clips, masks and state
        /// audio are relative to it).
        /// </summary>
        public IEnumerable<(Object Copy, Transform AnimatorRoot)> OwnedByAnimator
        {
            get
            {
                List();
                return owned.Where(o => o.Copy != null);
            }
        }

        // The copies by animator, distinct and in the order made, listed again only after a copy was added.
        private void List()
        {
            if (listed == version && clips != null) return;
            owned = graphs.SelectMany(g => g.Copies.Values.Where(v => !ReferenceEquals(v, null)).Select(v => (v, g.AnimatorRoot))).Distinct().ToList();
            clips = owned.Where(o => o.Copy is AnimationClip).Select(o => ((AnimationClip)o.Copy, o.AnimatorRoot)).ToList();
            listed = version;
        }

        /// <summary>
        /// Many edits to the build's animations at once (clips, states, transitions, masks): the build's controllers are
        /// detached while the returned scope lasts (<see cref="ControllerEdits.Batch"/>), so each edit doesn't rebuild them.
        /// </summary>
        public IDisposable Edits() => ControllerEdits.Batch(graphs.SelectMany(g => g.Live<AnimatorController>()).ToList());

        /// <summary>
        /// Animations written before a tool moved these transforms keep animating them: bindings to each former path
        /// (avatar-relative, its own name included) and to its children's are rewritten to where they are now.
        /// </summary>
        public void Moved(IReadOnlyList<(Transform target, string formerPath)> moves)
        {
            if (moves == null || moves.Count == 0) return;
            foreach (var graph in graphs)
                foreach (var (target, formerPath) in moves)
                    if (target != null && !string.IsNullOrEmpty(formerPath)) graph.Alias(target, formerPath, root.transform);
            var index = Build.BuildContext.Of(root)?.Clips;
            using (Edits()) foreach (var graph in graphs) graph.Rewrite(activationCopies, index);
            SayUnreachable();
        }

        // Each nested Animator still on the copy whose clips of now animate objects a step moved out of its reach: said once, with the
        // names the objects had before the build shortened them. One VRCFury took off the copy plays nothing here: its
        // animations are in the avatar's layers, or were never going to play.
        private void SayUnreachable()
        {
            string Name(Transform t) => names.TryGetValue(t, out var name) ? name : t.name;
            foreach (var group in unreachable.Where(u => u.AnimatorRoot != null && u.Target != null).GroupBy(u => u.AnimatorRoot))
            {
                var played = new HashSet<Object>();
                if (group.Key.TryGetComponent(out Animator animator) && animator.runtimeAnimatorController != null) played.UnionWith(animator.runtimeAnimatorController.animationClips);
                if (group.Key.TryGetComponent(out Animation animation)) played.UnionWith(LegacyAnimationClips.Of(animation));
                var lost = group.Where(u => u.Clip != null && played.Contains(u.Clip)).Select(u => Name(u.Target)).Distinct().ToList();
                if (lost.Count == 0 || !said.Add(group.Key)) continue;
                Debug.LogWarning("[Orbiters] " + Name(group.Key) + "'s own Animator animates " + string.Join(", ", lost.Take(5)) + (lost.Count > 5 ? " and " + (lost.Count - 5) + " more" : "") +
                                 ", which now follow" + (lost.Count == 1 ? "s" : "") + " the avatar's bones outside it: those animations don't play in VRChat. " +
                                 "Put them in the avatar's playable layers (a VRCFury Full Controller, for one) to keep them. The upload goes on.");
            }
        }

        private void Persist(Object value)
        {
            value.hideFlags = HideFlags.HideInHierarchy;
            // Meshes and textures in a binary file: a body with its blendshapes is hundreds of MB, several GB as text (Unity
            // fails to write it), and a texture's pixels as text are twice their size.
            if (value is Mesh || value is Texture)
            {
                if (meshes == null)
                {
                    meshesPath = NewCachePath(".asset");
                    meshes = ScriptableObject.CreateInstance<AttachmentBuildMeshes>();
                    meshes.name = "Orbiters attachment build meshes";
                    AssetDatabase.CreateAsset(meshes, meshesPath);
                }
                AssetDatabase.AddObjectToAsset(value, meshes);
                return;
            }
            if (container == null)
            {
                assetPath = NewCachePath(".controller");
                container = new AnimatorController { name = "Orbiters attachment build data" };
                AssetDatabase.CreateAsset(container, assetPath);
            }
            AssetDatabase.AddObjectToAsset(value, container);
            if (value is AnimatorController controller) OwnedControllers.Add(controller);
        }

        private static string NewCachePath(string extension)
        {
            if (!AssetDatabase.IsValidFolder(CacheFolder))
            {
                AssetDatabase.CreateFolder("Assets", "OrbitersToolkitBuildCache");
                createdCacheFolder = true;
            }
            return CacheFolder + "/attachment-" + Guid.NewGuid().ToString("N") + extension;
        }

        /// <summary>Moves each follower under its bone with an offset frame, preserving authored local animation values.</summary>
        public void Move(IReadOnlyList<FollowLink> moves)
        {
            // Capture all final poses first: reparenting one bone must not change the pose used for another.
            var desired = moves.Select(m => Matrix4x4.TRS(m.Follower.position, m.Follower.rotation, Vector3.one)).ToArray();
            var frames = new Dictionary<Transform, Transform>();
            var corrections = new Dictionary<Transform, Matrix4x4>();
            var physics = root.GetComponentsInChildren<VRCPhysBone>(true).ToDictionary(p => p,
                p => new HashSet<Transform>((p.rootTransform != null ? p.rootTransform : p.transform).GetComponentsInChildren<Transform>(true)));
            for (int i = 0; i < moves.Count; i++)
            {
                var move = moves[i];
                var before = original[move.Follower];
                if (move.Target == move.Follower || move.Target.IsChildOf(move.Follower))
                    throw new InvalidOperationException("An attachment cannot follow itself or one of its children.");
                var frame = new GameObject(UniqueName(move.Target, "Orbiters attachment frame")).transform;
                frame.SetParent(move.Target, false);
                var correction = desired[i] * Matrix4x4.TRS(before.Position, before.Rotation, Vector3.one).inverse;
                frames[move.Follower] = frame;
                corrections[move.Follower] = correction;
                SetMatrix(frame, move.Target.worldToLocalMatrix * correction * before.ParentWorld);
                move.Follower.SetParent(frame, false);
                move.Follower.localPosition = before.LocalPosition;
                move.Follower.localRotation = before.LocalRotation;
                move.Follower.localScale = before.LocalScale;
            }
            // Moving a clothing bone out of its accessory must keep the accessory's visibility toggle, including
            // animation of any former ancestor. Independent identity frames preserve the AND of those active states.
            // The build's index of the clips' bindings: read once for the build, kept right by the rewrite below.
            var index = Build.BuildContext.Of(root)?.Clips;
            var animatedActive = new HashSet<Transform>(graphs.SelectMany(g => g.AnimatedActiveTargets(index)));
            var animatedTransform = new HashSet<Transform>(graphs.SelectMany(g => g.AnimatedTransformTargets(index)));
            foreach (var move in moves)
            {
                var follower = move.Follower;
                var parents = new List<Transform>();
                for (var parent = original[follower].Parent; parent != null && parent != root.transform; parent = original.TryGetValue(parent, out var p) ? p.Parent : null) parents.Add(parent);
                var highestAnimated = parents.FindLastIndex(p => !follower.IsChildOf(p) && animatedTransform.Contains(p));
                if (highestAnimated >= 0)
                {
                    // Recreate just the necessary authored parent frames. Keeping their original local TRS means
                    // position/rotation/scale curves retain their exact meaning, with no curve baking or constraints.
                    var frame = frames[follower];
                    SetMatrix(frame, move.Target.worldToLocalMatrix * corrections[follower] * original[parents[highestAnimated]].ParentWorld);
                    var last = frame;
                    for (int j = highestAnimated; j >= 0; j--)
                    {
                        var parent = parents[j]; var before = original[parent];
                        var proxy = new GameObject("Orbiters animation " + parent.name).transform;
                        proxy.SetParent(last, false); proxy.localPosition = before.LocalPosition;
                        proxy.localRotation = before.LocalRotation; proxy.localScale = before.LocalScale;
                        proxy.gameObject.SetActive(before.Active);
                        AddCopy(parent, proxy); last = proxy;
                    }
                    follower.SetParent(last, false);
                }
                foreach (var parent in parents.Skip(highestAnimated + 1))
                {
                    if (follower.IsChildOf(parent) || original[parent].Active && !animatedActive.Contains(parent)) continue;
                    var proxy = new GameObject("Orbiters visibility " + parent.name).transform;
                    proxy.SetParent(follower.parent, false); follower.SetParent(proxy, false);
                    proxy.gameObject.SetActive(original[parent].Active); AddCopy(parent, proxy);
                }
                foreach (var pair in physics)
                {
                    var physicsRoot = pair.Key.rootTransform != null ? pair.Key.rootTransform : pair.Key.transform;
                    // A new child must not extend the destination bone's existing PhysBone simulation chain.
                    if (pair.Value.Contains(follower) || !frames[follower].IsChildOf(physicsRoot)) continue;
                    if (pair.Key.ignoreTransforms == null) pair.Key.ignoreTransforms = new List<Transform>();
                    pair.Key.ignoreTransforms.Add(frames[follower]);
                }
            }
            using (Edits()) foreach (var graph in graphs) graph.Rewrite(activationCopies, index);
            SayUnreachable();
        }

        private void AddCopy(Transform originalTransform, Transform copy)
        {
            if (!activationCopies.TryGetValue(originalTransform, out var copies)) activationCopies[originalTransform] = copies = new List<Transform>();
            copies.Add(copy);
        }

        private static string UniqueName(Transform parent, string name)
        {
            var candidate = name;
            for (int n = 1; parent.Find(candidate) != null; n++) candidate = name + " " + n;
            return candidate;
        }

        private static void SetMatrix(Transform transform, Matrix4x4 matrix)
        {
            var x = (Vector3)matrix.GetColumn(0); var y = (Vector3)matrix.GetColumn(1); var z = (Vector3)matrix.GetColumn(2);
            var scale = new Vector3(x.magnitude, y.magnitude, z.magnitude);
            if (Vector3.Dot(Vector3.Cross(x, y), z) < 0) scale.x = -scale.x;
            transform.localPosition = matrix.GetColumn(3);
            // A sheared matrix (non-uniform scale above a rotated bone) or a zero scale cannot be a transform: keep the
            // axes' lengths and main orientation, as Unity's SetParent does when keeping world pose.
            transform.localRotation = scale.y > 1e-7f && scale.z > 1e-7f ? Quaternion.LookRotation(z, y) : Quaternion.identity;
            transform.localScale = scale;
        }

        /// <summary>Release only after the upload/build copy is no longer needed. Source assets are never owned here.</summary>
        public static void Release(GameObject avatar)
        {
            foreach (var build in Builds.Where(b => b.root == avatar).ToArray()) build.Release();
        }
        private void Release()
        {
            foreach (var graph in graphs)
                foreach (var controller in graph.Copies.Values.OfType<AnimatorController>()) OwnedControllers.Remove(controller);
            if (!string.IsNullOrEmpty(assetPath)) AssetDatabase.DeleteAsset(assetPath);
            if (!string.IsNullOrEmpty(meshesPath)) AssetDatabase.DeleteAsset(meshesPath);
            Builds.Remove(this);
            if (Builds.Count == 0) EditorApplication.update -= ReleaseGone;
            if (createdCacheFolder && Builds.Count == 0 && AssetDatabase.IsValidFolder(CacheFolder) &&
                AssetDatabase.FindAssets("", new[] { CacheFolder }).Length == 0)
            {
                AssetDatabase.DeleteAsset(CacheFolder);
                createdCacheFolder = false;
            }
        }

        private sealed class Graph
        {
            private readonly AttachmentAnimationBuild owner;
            private readonly Transform animatorRoot;
            internal Transform AnimatorRoot => animatorRoot;
            // The paths as the copy was before any step moved something (AnimationPaths' snapshot).
            private readonly PathSnapshot paths;
            private readonly Dictionary<AnimationClip, AnimationClip> overrides = new Dictionary<AnimationClip, AnimationClip>();
            internal readonly Dictionary<Object, Object> Copies = new Dictionary<Object, Object>();
            // An override controller's graph: everything in it is copied, the build's own objects included. What it wraps may
            // be a controller the build copied earlier, or one still played without the overrides.
            private readonly bool flattens;
            internal Graph(AttachmentAnimationBuild owner, Transform animatorRoot, bool flattens = false)
            {
                this.owner = owner; this.animatorRoot = animatorRoot; this.flattens = flattens;
                paths = PathSnapshot.Of(animatorRoot);
                if (!flattens) return;
                // Clips copied earlier may still bind where an object was then: they keep reaching it from here.
                foreach (var earlier in owner.graphs.Where(g => g.animatorRoot == animatorRoot).ToList())
                    foreach (var (target, formerPath) in earlier.paths.Moves()) paths.Alias(target, formerPath);
            }
            internal Object Clone(Object source)
            {
                if (source == null) return null;
                if (Copies.TryGetValue(source, out var existing)) return existing;
                // Another graph's copy (a controller taken in later playing a clip copied earlier): changed by that graph only.
                if (!flattens && owner.copies.Contains(source)) return source;
                if (source is AnimatorOverrideController overrideController)
                {
                    // Each override graph needs its own clip copies. Flatten it so later blendshape linking operates
                    // on the clips that will actually play, rather than on a base clip hidden by an override.
                    var graph = new Graph(owner, animatorRoot, flattens: true);
                    owner.graphs.Add(graph);
                    owner.version++;
                    RuntimeAnimatorController current = overrideController;
                    while (current is AnimatorOverrideController layer)
                    {
                        var entries = new List<KeyValuePair<AnimationClip, AnimationClip>>();
                        layer.GetOverrides(entries);
                        foreach (var entry in entries)
                            if (entry.Value != null && !graph.overrides.ContainsKey(entry.Key)) graph.overrides.Add(entry.Key, entry.Value);
                        current = layer.runtimeAnimatorController;
                    }
                    var flattened = graph.Clone(current);
                    Copies.Add(source, flattened);
                    owner.copies.Add(flattened);
                    owner.version++;
                    return flattened;
                }
                if (!(source is RuntimeAnimatorController || source is AnimatorStateMachine || source is AnimatorState ||
                      source is AnimatorTransitionBase || source is StateMachineBehaviour || source is Motion || source is AvatarMask)) return source;
                var template = source is AnimationClip originalClip && overrides.TryGetValue(originalClip, out var replacement) ? replacement : source;
                // Already this build's own (VRCFury's working copies, this cache): changed where it is, only the project's
                // assets below it copied. VRCFury's later steps keep using the controllers it made instead of copying them
                // whole again, and a big avatar's controllers aren't copied twice.
                if (!flattens && template == source && Writable(source))
                {
                    Copies.Add(source, source);
                    owner.copies.Add(source);
                    owner.version++;
                    if (source is AnimatorController ownController)
                    {
                        OwnedControllers.Add(ownController);
                        // Its state machines first, detached: each change to a state of a live controller rebuilds it.
                        var layers = ownController.layers;
                        using (ControllerEdits.Batch(new[] { ownController }))
                            foreach (var layer in layers)
                            {
                                Clone(layer.stateMachine);
                                Clone(layer.avatarMask);
                            }
                    }
                    Remap(source, source);
                    return source;
                }
                // Instantiate invokes Unity's special controller/state-machine deep-copy path, which asserts on
                // strong native references. A fresh native object plus serialized data keeps ownership explicit.
                var copy = template is ScriptableObject
                    ? ScriptableObject.CreateInstance(template.GetType())
                    : (Object)Activator.CreateInstance(template.GetType());
                EditorUtility.CopySerialized(template, copy);
                copy.name = source.name;
                Copies.Add(source, copy);
                owner.copies.Add(copy);
                owner.version++;
                owner.Persist(copy);
                Remap(template, copy);
                EditorUtility.SetDirty(copy);
                return copy;
            }

            // Build data on the disk that a build step made for this copy: VRCFury's working copies and this cache.
            // In-memory objects may be shared with the avatar in the scene: they are copied.
            private static bool Writable(Object value)
            {
                string path = AssetDatabase.GetAssetPath(value).Replace('\\', '/');
                return path.StartsWith(CacheFolder + "/", StringComparison.Ordinal) ||
                       path.IndexOf("/com.vrcfury.temp/", StringComparison.OrdinalIgnoreCase) >= 0;
            }

            // Points the copy (or the build's own object, changed in place) at the copies of what its source refers to:
            // the entire serialized graph, including behaviours, synced layers, nested trees and overrides.
            private void Remap(Object template, Object copy)
            {
                // A clip's keys and events refer to no part of a graph (materials, sprites...), only its additive reference
                // pose may: walking every key of every curve was most of the time a big controller took to copy.
                if (template is AnimationClip clip && !RefersToGraph(clip))
                {
                    var settings = AnimationUtility.GetAnimationClipSettings(clip);
                    var pose = settings.additiveReferencePoseClip;
                    var mapped = pose != null ? (AnimationClip)Clone(pose) : null;
                    if (mapped == pose) return;
                    settings.additiveReferencePoseClip = mapped;
                    AnimationUtility.SetAnimationClipSettings((AnimationClip)copy, settings);
                    return;
                }
                bool inPlace = template == copy;
                using (var originalData = new SerializedObject(template))
                using (var serialized = inPlace ? null : new SerializedObject(copy))
                {
                    // Read references from the source. Unity may instantiate parts of a controller internally; walking
                    // those newly-created back-references would clone the same graph indefinitely.
                    bool changed = false;
                    var property = originalData.GetIterator();
                    while (property.Next(true))
                        if (property.propertyType == SerializedPropertyType.ObjectReference && property.name != "m_Script")
                        {
                            var value = property.objectReferenceValue;
                            var mapped = Clone(value);
                            if (inPlace)
                            {
                                if (mapped == value) continue;
                                property.objectReferenceValue = mapped;
                                changed = true;
                                continue;
                            }
                            var destination = serialized.FindProperty(property.propertyPath);
                            if (destination != null) destination.objectReferenceValue = mapped;
                        }
                    if (!inPlace) serialized.ApplyModifiedPropertiesWithoutUndo();
                    else if (changed)
                    {
                        originalData.ApplyModifiedPropertiesWithoutUndo();
                        EditorUtility.SetDirty(template);
                    }
                }
            }

            // Whether a clip's object curves or events hold a part of a graph (a controller, a motion...): rare, then walked whole.
            private static bool RefersToGraph(AnimationClip clip)
            {
                bool Graph(Object value) => value is RuntimeAnimatorController || value is AnimatorStateMachine || value is AnimatorState ||
                                            value is AnimatorTransitionBase || value is StateMachineBehaviour || value is Motion || value is AvatarMask;
                foreach (var binding in AnimationUtility.GetObjectReferenceCurveBindings(clip))
                    foreach (var key in AnimationUtility.GetObjectReferenceCurve(clip, binding))
                        if (Graph(key.value)) return true;
                foreach (var e in AnimationUtility.GetAnimationEvents(clip))
                    if (Graph(e.objectReferenceParameter)) return true;
                return false;
            }

            // A former path resolves to the moved transform, unless something else lives there now.
            internal void Alias(Transform target, string formerPath, Transform avatarRoot)
            {
                string prefix = animatorRoot == avatarRoot ? "" : AnimationUtility.CalculateTransformPath(animatorRoot, avatarRoot) + "/";
                if (!formerPath.StartsWith(prefix, StringComparison.Ordinal)) return;
                paths.Alias(target, formerPath.Substring(prefix.Length));
            }

            // The copies still alive: a later build step may have destroyed one it no longer needed (a state and its clip
            // removed with a menu item left out of the upload), and a destroyed copy has nothing left to rewrite.
            internal IEnumerable<T> Live<T>() where T : Object => Copies.Values.OfType<T>().Where(v => v != null);

            // Where an animated object is now, from this graph's animator. An object a step moved out of a nested Animator
            // (VRCFury's Armature Link puts an item's bones on the avatar's) is out of that animator's reach whatever its path
            // says: its bindings keep the path they had, which plays nothing, as the build without this step would.
            private string NewPath(string path, AnimationClip clip = null)
            {
                if (!paths.TryGet(path, out var target) || target == null) return path;
                if (target == animatorRoot || target.IsChildOf(animatorRoot)) return AnimationUtility.CalculateTransformPath(target, animatorRoot);
                if (clip != null) owner.unreachable.Add((animatorRoot, target, clip));
                return path;
            }
            // A clip's bindings: from the build's index when there is one.
            private static EditorCurveBinding[] Floats(AnimationClip clip, AnimationIndex index) =>
                index != null ? index.Bindings(clip).Floats : AnimationUtility.GetCurveBindings(clip);

            internal IEnumerable<Transform> AnimatedActiveTargets(AnimationIndex index)
            {
                foreach (var clip in Live<AnimationClip>())
                    foreach (var binding in Floats(clip, index))
                        if (binding.type == typeof(GameObject) && binding.propertyName == "m_IsActive" && paths.TryGet(binding.path, out var target))
                            yield return target;
            }
            internal IEnumerable<Transform> AnimatedTransformTargets(AnimationIndex index)
            {
                foreach (var clip in Live<AnimationClip>())
                    foreach (var binding in Floats(clip, index))
                        if (binding.type == typeof(Transform) && paths.TryGet(binding.path, out var target)) yield return target;
            }
            internal void Rewrite(Dictionary<Transform, List<Transform>> activationCopies, AnimationIndex clipIndex)
            {
                foreach (var clip in Live<AnimationClip>())
                {
                    // Only the curves of moved objects change: setting curves one by one rebuilds the clip each time, and
                    // most clips (locomotion, humanoid muscles) animate nothing that moved.
                    var removed = new List<EditorCurveBinding>();
                    var added = new List<EditorCurveBinding>();
                    var addedCurves = new List<AnimationCurve>();
                    foreach (var binding in Floats(clip, clipIndex))
                    {
                        var moved = binding;
                        moved.path = NewPath(binding.path, clip);
                        var proxies = (binding.type == typeof(Transform) || binding.type == typeof(GameObject) && binding.propertyName == "m_IsActive") &&
                                      paths.TryGet(binding.path, out var target) && activationCopies.TryGetValue(target, out var copies)
                            ? copies.Where(p => p.IsChildOf(animatorRoot)).ToList() : null;
                        if (moved.path == binding.path && (proxies == null || proxies.Count == 0)) continue;
                        var curve = AnimationUtility.GetEditorCurve(clip, binding);
                        if (moved.path != binding.path)
                        {
                            removed.Add(binding);
                            added.Add(moved); addedCurves.Add(curve);
                        }
                        foreach (var proxy in proxies ?? new List<Transform>())
                        {
                            var copy = binding;
                            copy.path = AnimationUtility.CalculateTransformPath(proxy, animatorRoot);
                            added.Add(copy); addedCurves.Add(curve);
                        }
                    }
                    var objects = new List<(EditorCurveBinding from, EditorCurveBinding to, ObjectReferenceKeyframe[] keys)>();
                    foreach (var binding in clipIndex != null ? clipIndex.Bindings(clip).Objects : AnimationUtility.GetObjectReferenceCurveBindings(clip))
                    {
                        var moved = binding;
                        moved.path = NewPath(binding.path, clip);
                        if (moved.path != binding.path) objects.Add((binding, moved, AnimationUtility.GetObjectReferenceCurve(clip, binding)));
                    }
                    if (removed.Count == 0 && added.Count == 0 && objects.Count == 0) continue;
                    if (removed.Count > 0) AnimationUtility.SetEditorCurves(clip, removed.ToArray(), new AnimationCurve[removed.Count]);
                    if (added.Count > 0) AnimationUtility.SetEditorCurves(clip, added.ToArray(), addedCurves.ToArray());
                    foreach (var entry in objects) AnimationUtility.SetObjectReferenceCurve(clip, entry.from, null);
                    foreach (var entry in objects) AnimationUtility.SetObjectReferenceCurve(clip, entry.to, entry.keys);
                    EditorUtility.SetDirty(clip);
                    clipIndex?.Changed(clip);
                }
                foreach (var mask in Live<AvatarMask>())
                {
                    var additions = new Dictionary<string, bool>(StringComparer.Ordinal);
                    for (int i = 0; i < mask.transformCount; i++)
                    {
                        var oldPath = mask.GetTransformPath(i);
                        if (paths.TryGet(oldPath, out var target) && activationCopies.TryGetValue(target, out var proxies))
                            foreach (var proxy in proxies.Where(p => p.IsChildOf(animatorRoot)))
                                additions[AnimationUtility.CalculateTransformPath(proxy, animatorRoot)] = mask.GetTransformActive(i);
                        mask.SetTransformPath(i, NewPath(oldPath));
                    }
                    int index = mask.transformCount; mask.transformCount += additions.Count;
                    foreach (var pair in additions) { mask.SetTransformPath(index, pair.Key); mask.SetTransformActive(index++, pair.Value); }
                    EditorUtility.SetDirty(mask);
                }
            }
        }
    }
}
