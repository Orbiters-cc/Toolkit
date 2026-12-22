using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using VRC.Dynamics;
using VRC.SDK3.Avatars.ScriptableObjects;
using VRC.SDK3.Dynamics.Constraint.Components;
using VRC.SDK3.Dynamics.Contact.Components;
using VRC.SDK3.Dynamics.PhysBone.Components;
using static Orbiters.Toolkit.Editor.VRChat.HeldPropRig;
using Object = UnityEngine.Object;

namespace Orbiters.Toolkit.Editor.VRChat
{
    /// <summary>
    /// Where N4N0's screen is (screen version 7): it stays where it is in the world, as a dialog of a headset's own menus
    /// does, so its owner can look and point around it, and glides back in front of their eyes only once it has been out
    /// of their sight for a moment (<see cref="LookAwayTime"/>). It glides to where their eyes looked when it set off, a
    /// point that stays put in the world while it glides and after it arrives: never riding the head. Out of their sight
    /// for a moment again, it glides again. Its owner moves it by its handle, as the hand screen's: grabbed, it rides the
    /// palm from where it was taken, turned towards the head; let go, it stays there.
    /// <para>
    /// The screen is held to its glide (<see cref="ScreenGlide"/>), which follows its place (<see cref="ScreenPlace"/>) and,
    /// while it glides back, blends over to its target (<see cref="ScreenTarget"/>: its home before the eyes,
    /// <see cref="ScreenHome"/>, upright and facing them, frozen in the world from the glide's start until it arrives).
    /// The place is frozen in the world while the screen stays (<see cref="ScreenPlaced"/>) or waits to glide again, takes
    /// the target's place as a glide ends, and rides a palm's carry frame while a hand holds the handle (<see cref="ScreenHeldLeft"/>,
    /// <see cref="ScreenHeldRight"/>; unfreezing measures where it is from that frame). Three synced bools say so, so
    /// everyone sees it where its owner does (a little later); the owner's animator alone decides them, from a local
    /// contact: the screen's middle within a cone of four spheres along the line of sight (<see cref="ScreenInView"/>).
    /// Its size is a float Orbiters - N4N0 sets (<see cref="ScreenSize"/>). From screen version <see cref="ScreenPackedLayout"/>
    /// everyone else learns the size, and where the screen rests from its owner's eyes, from a block of the text channel
    /// (<see cref="PlacePointers"/>) rather than from five synced parameters.
    /// </para>
    /// </summary>
    public static partial class N4N0Installer
    {
        /// <summary>Synced, set by its owner's animator: the screen stays where it is (else it glides back before the eyes).</summary>
        public const string ScreenPlaced = "N4N0/Screen/Placed";
        /// <summary>Synced, the owner's latch: a hand holds the screen's handle.</summary>
        public const string ScreenHeldLeft = "N4N0/Screen/HeldLeft", ScreenHeldRight = "N4N0/Screen/HeldRight";
        /// <summary>Local, a contact: the screen's middle is in its owner's sight.</summary>
        public const string ScreenInView = "N4N0/Screen/InView";
        /// <summary>
        /// Synced, set by Orbiters - N4N0 (Settings): the screen's size, 0 to 1 for <see cref="SmallestScreen"/> to
        /// <see cref="LargestScreen"/> times; its default is the size 1.
        /// </summary>
        public const string ScreenSize = "N4N0/Screen/Size";
        /// <summary>
        /// Local and saved, set by the Action Menu's and N4N0's menu's Stay here: the screen stays where it is, whatever its owner
        /// does, no view follow. Off, it follows again.
        /// </summary>
        public const string ScreenPinned = "N4N0/Screen/Pinned";
        /// <summary>Local, set by Orbiters - N4N0: a hand is at the screen, so looking away counts for nothing yet.</summary>
        public const string ScreenBusy = "N4N0/Screen/Busy";
        /// <summary>
        /// Synced, set by Orbiters - N4N0: where the screen's middle is from its owner's eyes (right, up, ahead of the line of
        /// sight kept level), over <see cref="SyncedPlaceRange"/>; on <see cref="ScreenSettle"/> everyone else's screen goes there.
        /// </summary>
        public const string ScreenPlaceX = "N4N0/Screen/PlaceX", ScreenPlaceY = "N4N0/Screen/PlaceY", ScreenPlaceZ = "N4N0/Screen/PlaceZ", ScreenSettle = "N4N0/Screen/Settle";
        /// <summary>
        /// Screen version 18: what everyone else's animator took from the place block (animated animator parameters, never
        /// avatar ones): the place from the eyes, the size, and whether the block says to settle there.
        /// </summary>
        internal const string SeenX = "N4N0/Screen/SeenX", SeenY = "N4N0/Screen/SeenY", SeenZ = "N4N0/Screen/SeenZ", SeenSize = "N4N0/Screen/SeenSize", SeenSettle = "N4N0/Screen/SeenSettle";
        // 1 while the place block's values are being taken (everyone else's animator), the block's own animator parameter.
        internal const string PlaceTake = "N4N0/Screen/PlaceTake";
        /// <summary>
        /// The text channel's pointers of the place block (screen version 18), its values right, up, ahead (as
        /// <see cref="SyncedPlaceRange"/> over 127) and the size (0 to 127 for 0 to 1): the first pointer only says where,
        /// the second says where and to settle there. Below the full pictures' pointers with 8 or 16 values; with 4 (no full
        /// pictures, the card without its picture) the last two pointers before the card's clear.
        /// </summary>
        public static (int quiet, int settle) PlacePointers(int textSync) => textSync >= 8 ? (186, 187) : (250, 251);
        // How long everyone else's animator waits on a place pointer before taking its values (they arrive a little after
        // it), and takes them before it settles there.
        internal const float PlaceWait = .1f;
        /// <summary>The handle's grab (VRChat adds <c>_IsGrabbed</c>) and which hand is at it (local contacts).</summary>
        public const string ScreenGrab = "N4N0/Screen/Grab", ScreenHandL = "N4N0/Screen/HandL", ScreenHandR = "N4N0/Screen/HandR";
        /// <summary>The view cone's contact tag: only the screen's middle takes it.</summary>
        public const string ViewTag = "N4N0View";
        internal const string ScreenHome = Gaze + "/Screen home", ScreenPlace = Shown + "/Screen place", ScreenGlide = Shown + "/Screen glide";
        internal const string ScreenTarget = Shown + "/Screen target";
        internal const string ScreenGrips = Shown + "/Screen grips", ScreenHandle = ScreenObject + "/Handle", ScreenView = RoomScreen + "/View";
        // Where everyone else's screen goes when its owner's rests: a frame at the eyes along the line of sight, level, and the
        // place the three synced floats say in it, facing the eyes.
        internal const string SyncedFrame = Head + "/Screen synced frame", SyncedPlace = SyncedFrame + "/Place";
        internal const float SyncedPlaceRange = 1.27f;
        internal const string Carry = "Carry";
        internal static string ScreenGrip(bool right) => ScreenGrips + "/" + (right ? "Right" : "Left") + " grip";
        // The place's sources: its target, the left and right palms' carry frames.
        internal const int PlaceTarget = 0, PlaceLeft = 1, PlaceRight = 2;
        // The home from the eyes (right, up, forward, turned with the head: a little below where they look), the screen's
        // size at the ends of ScreenSize, how long it glides back, how long it may be out of sight first.
        internal static readonly Vector3 ScreenHomeFromEyes = new Vector3(0, -.06f, .45f);
        internal const float LargestScreen = 1.8f, SmallestScreen = .6f, GlideTime = .5f, LookAwayTime = .4f;
        // A brief contact pulse during a grab/glide must not arm another recenter.
        internal const float ViewConfirmTime = .2f;
        internal static readonly float DefaultScreenSize = (1 - SmallestScreen) / (LargestScreen - SmallestScreen);
        // The view cone: spheres along the line of sight, each as wide as this share of its distance (about 58°).
        internal static readonly float[] ViewDistances = { .35f, .7f, 1.2f, 2f };
        internal const float ViewWidth = .85f;
        // The handle under the screen's middle: its bar, the grab's reach and the hands' (as the hand screen's).
        internal static readonly Vector3 HandleFromScreen = new Vector3(0, -ScreenHeight / 2 - .03f, 0);
        internal const float HandleRadius = .06f, HandleHandRadius = .22f;

        /// <summary>
        /// The screen's place, glide, home and grips under a placed N4N0, before the screen (held to the glide) exists.
        /// <see cref="Bind"/> fits the home to the eyes and the grips to the palms.
        /// </summary>
        private static Transform AddPlacement(Transform n4n0)
        {
            var shown = n4n0.Find(Shown);
            var gaze = n4n0.Find(Gaze);
            var head = n4n0.Find(Head);
            // Before the eyes, upright as the world is, facing them.
            var home = Child(gaze, "Screen home");
            home.localPosition = ScreenHomeFromEyes;
            var face = home.gameObject.AddComponent<VRCAimConstraint>();
            face.Sources.Add(new VRCConstraintSource(gaze, 1, Vector3.zero, Vector3.zero));
            face.AimAxis = Vector3.back; face.UpAxis = Vector3.up; face.WorldUp = VRCConstraintBase.WorldUpType.SceneUp;
            face.IsActive = true; face.Locked = true;
            // The palms' carry frames: in the middle of each palm, facing the head, upright as the avatar stands.
            var grips = Child(shown, "Screen grips");
            var carries = Hands.Select(right =>
            {
                var grip = Child(grips, (right ? "Right" : "Left") + " grip");
                var follow = grip.gameObject.AddComponent<VRCParentConstraint>();
                follow.Sources.Add(new VRCConstraintSource(null, 1, Vector3.zero, Vector3.zero));
                follow.IsActive = true; follow.Locked = true;
                var carry = Child(grip, Carry);
                var aim = carry.gameObject.AddComponent<VRCAimConstraint>();
                aim.Sources.Add(new VRCConstraintSource(gaze, 1, Vector3.zero, Vector3.zero));
                aim.AimAxis = Vector3.back; aim.UpAxis = Vector3.up;
                aim.WorldUp = VRCConstraintBase.WorldUpType.ObjectRotationUp; aim.WorldUpTransform = head; aim.WorldUpVector = Vector3.up;
                aim.IsActive = true; aim.Locked = true;
                return carry;
            }).ToArray();
            // The target: the home, frozen where it was while the screen glides to it (unfrozen, the home again).
            var syncedFrame = Child(head, "Screen synced frame");
            var at = syncedFrame.gameObject.AddComponent<VRCPositionConstraint>();
            at.Sources.Add(new VRCConstraintSource(gaze, 1, Vector3.zero, Vector3.zero));
            at.IsActive = true; at.Locked = true;
            var level = syncedFrame.gameObject.AddComponent<VRCAimConstraint>();
            level.Sources.Add(new VRCConstraintSource(n4n0.Find(GazePoint), 1, Vector3.zero, Vector3.zero));
            level.AimAxis = Vector3.forward; level.UpAxis = Vector3.up; level.WorldUp = VRCConstraintBase.WorldUpType.SceneUp;
            level.IsActive = true; level.Locked = true;
            var syncedPlace = Child(syncedFrame, "Place");
            syncedPlace.localPosition = ScreenHomeFromEyes + new Vector3(0, .06f, 0);
            var turned = syncedPlace.gameObject.AddComponent<VRCAimConstraint>();
            turned.Sources.Add(new VRCConstraintSource(gaze, 1, Vector3.zero, Vector3.zero));
            turned.AimAxis = Vector3.back; turned.UpAxis = Vector3.up; turned.WorldUp = VRCConstraintBase.WorldUpType.SceneUp;
            turned.IsActive = true; turned.Locked = true;
            var target = Child(shown, "Screen target");
            var aim = target.gameObject.AddComponent<VRCParentConstraint>();
            aim.Sources.Add(new VRCConstraintSource(home, 1, Vector3.zero, Vector3.zero));
            aim.Sources.Add(new VRCConstraintSource(syncedPlace, 0, Vector3.zero, Vector3.zero));
            aim.IsActive = true; aim.Locked = true;
            // The place: unfreezing measures each source's offset where it is; the animator sets the target's back to 0.
            var place = Child(shown, "Screen place");
            var hold = place.gameObject.AddComponent<VRCParentConstraint>();
            hold.Sources.Add(new VRCConstraintSource(target, 1, Vector3.zero, Vector3.zero));
            hold.Sources.Add(new VRCConstraintSource(carries[0], 0, Vector3.zero, Vector3.zero));
            hold.Sources.Add(new VRCConstraintSource(carries[1], 0, Vector3.zero, Vector3.zero));
            hold.IsActive = true; hold.Locked = true; hold.RebakeOffsetsWhenUnfrozen = true;
            // The glide: the place, or the target while gliding back.
            var glide = Child(shown, "Screen glide");
            var blend = glide.gameObject.AddComponent<VRCParentConstraint>();
            blend.Sources.Add(new VRCConstraintSource(place, 1, Vector3.zero, Vector3.zero));
            blend.Sources.Add(new VRCConstraintSource(target, 0, Vector3.zero, Vector3.zero));
            blend.IsActive = true; blend.Locked = true;
            return glide;
        }

        /// <summary>
        /// The screen's handle and its middle's view receiver (on the screen, so they go where it goes): a small bar under
        /// the screen, the short PhysBone chain only its owner grabs (it moves nothing: it only says the grab), the hands'
        /// contacts saying which hand took it.
        /// </summary>
        private static void AddHandle(Transform n4n0, Transform screen, string folder)
        {
            var handle = Child(screen, "Handle");
            handle.localPosition = HandleFromScreen;
            var bar = Child(handle, "Bar");
            bar.localScale = new Vector3(.12f, .012f, .012f);
            // The desktop pointer dot's sphere, stretched.
            bar.gameObject.AddComponent<MeshFilter>().sharedMesh = AssetDatabase.LoadAssetAtPath<Mesh>(folder + "/N4N0 mesh.asset");
            var barRenderer = bar.gameObject.AddComponent<MeshRenderer>();
            barRenderer.sharedMaterial = PointerMaterial(folder, true);
            Quiet(barRenderer);
            var bone = Child(handle, "Grab");
            Child(bone, "Grip").localPosition = Vector3.up * .02f;
            var grab = GrabChain(bone, HandleRadius, ScreenGrab, othersGrab: false);
            grab.enabled = false;
            HandContact(handle, "Left hand", ScreenHandL, true, HandleHandRadius, localOnly: true);
            HandContact(handle, "Right hand", ScreenHandR, false, HandleHandRadius, localOnly: true);
            handle.gameObject.SetActive(false);
            var view = Child(n4n0.Find(RoomScreen), "View").gameObject.AddComponent<VRCContactReceiver>();
            view.shapeType = ContactBase.ShapeType.Sphere; view.radius = .01f;
            view.allowSelf = true; view.allowOthers = false; view.localOnly = true;
            view.receiverType = ContactReceiver.ReceiverType.Constant; view.parameter = ScreenInView;
            view.collisionTags.Add(ViewTag);
        }

        /// <summary>Whether a placed N4N0's screen is placed as screen version 7's (its place, glide and handle).</summary>
        internal static bool HasPlacement(Transform n4n0) => n4n0 != null && n4n0.Find(ScreenPlace) != null && n4n0.Find(ScreenGlide) != null && n4n0.Find(ScreenTarget) != null &&
            n4n0.Find(ScreenHome) != null && n4n0.Find(ScreenHandle) != null && Hands.All(right => n4n0.Find(ScreenGrip(right) + "/" + Carry) != null);

        /// <summary>
        /// Fits a placed N4N0's screen to <paramref name="avatar"/>: the grips to the middle of each palm, the place, the glide
        /// and the screen to the home before the eyes. The caller records Undo for the N4N0's fit; this records its own.
        /// </summary>
        private static void FitPlacement(Transform n4n0, Transform avatar, Animator animator)
        {
            if (!HasPlacement(n4n0)) return;
            foreach (bool right in Hands) FollowPalm(n4n0.Find(ScreenGrip(right)), animator, avatar, !right, "N4N0");
            var home = n4n0.Find(ScreenHome);
            var gaze = n4n0.Find(Gaze);
            var place = n4n0.Find(ScreenPlace);
            var glide = n4n0.Find(ScreenGlide);
            var target = n4n0.Find(ScreenTarget);
            var screen = n4n0.Find(ScreenObject);
            Undo.RecordObjects(new Object[] { home, place, glide, target, screen }, "Fit N4N0 screen");
            // As the aim constraint turns it: facing the eyes, upright.
            var toEyes = gaze.position - home.position;
            home.rotation = Quaternion.LookRotation(-toEyes, Vector3.up);
            target.SetPositionAndRotation(home.position, home.rotation);
            place.SetPositionAndRotation(home.position, home.rotation);
            glide.SetPositionAndRotation(home.position, home.rotation);
            screen.SetPositionAndRotation(home.position, home.rotation);
            var hold = screen.GetComponent<VRCParentConstraint>();
            if (hold != null && hold.Sources.Count > 0)
            {
                Undo.RecordObject(hold, "Fit N4N0 screen");
                hold.Sources[0] = new VRCConstraintSource(glide, 1, Vector3.zero, Vector3.zero);
                EditorUtility.SetDirty(hold);
            }
        }

        // ---- The animator ----

        /// <summary>
        /// The screen's placement layers and parameters: where it is (every client, from the synced bools), whether it stays
        /// (its owner's, from the view contact), its owner's hold on the handle, its size and the handle shown to its owner
        /// while it is open.
        /// </summary>
        private static void PlacementController(AnimatorController controller, List<VRCExpressionParameters.Parameter> parameters, int textSync)
        {
            foreach (var name in new[] { ScreenPlaced, ScreenHeldLeft, ScreenHeldRight, ScreenInView, ScreenGrab + "_IsGrabbed", ScreenHandL, ScreenHandR, ScreenPinned, ScreenBusy })
                controller.AddParameter(name, AnimatorControllerParameterType.Bool);
            foreach (var (name, value) in SyncedPlaceDefaults) controller.AddParameter(new AnimatorControllerParameter { name = name, type = AnimatorControllerParameterType.Float, defaultFloat = value });
            controller.AddParameter(new AnimatorControllerParameter { name = ScreenSize, type = AnimatorControllerParameterType.Float, defaultFloat = DefaultScreenSize });
            controller.AddParameter(new AnimatorControllerParameter { name = SeenSize, type = AnimatorControllerParameterType.Float, defaultFloat = DefaultScreenSize });
            controller.AddParameter(SeenSettle, AnimatorControllerParameterType.Float);
            controller.AddParameter(PlaceTake, AnimatorControllerParameterType.Float);
            foreach (var gesture in new[] { "GestureLeft", "GestureRight" })
                if (!controller.parameters.Any(p => p.name == gesture)) controller.AddParameter(gesture, AnimatorControllerParameterType.Int);
            PlaceLayer(controller);
            StaysLayer(controller);
            HandleGripLayer(controller);
            SizeLayer(controller);
            SyncedPlaceLayer(controller);
            PlaceBlockLayers(controller, textSync);
            HandleLayer(controller);
            parameters.Add(Parameter(ScreenPlaced));
            parameters.Add(Parameter(ScreenPinned, synced: false, saved: true));
            parameters.Add(Parameter(ScreenBusy, synced: false));
            parameters.Add(Parameter(ScreenHeldLeft));
            parameters.Add(Parameter(ScreenHeldRight));
            // Its owner's size, set over OSC: local from screen version 18 (everyone else's comes with the place block).
            parameters.Add(Parameter(ScreenSize, synced: false, type: VRCExpressionParameters.ValueType.Float, defaultValue: DefaultScreenSize));
        }

        /// <summary>
        /// Where the screen is, on every client: frozen where it is (placed); gliding back once no longer placed, from where
        /// it stayed to its target (frozen at the glide's start where the eyes looked); arriving (the place takes the
        /// target's), then placed, or waiting out of sight (frozen) for <see cref="LookAwayTime"/> before it glides again;
        /// or riding a palm (held: frozen for an update first, so unfreezing measures where the screen is from that palm's
        /// carry frame). It starts on its target.
        /// </summary>
        private static void PlaceLayer(AnimatorController controller)
        {
            var machine = Layer(controller, "Screen place");
            var start = HeldPropRig.State(controller, machine, "Start", PlaceClip("Screen start", false, PlaceTarget, 1, .05f));
            var placed = HeldPropRig.State(controller, machine, "Placed", PlaceClip("Screen placed", true, PlaceTarget, 1));
            var glide = HeldPropRig.State(controller, machine, "Glide", GlideClip());
            var arrive = HeldPropRig.State(controller, machine, "Arrive", PlaceClip("Screen arrive", false, PlaceTarget, 0, .05f, targetFrozen: true));
            var waiting = HeldPropRig.State(controller, machine, "Waiting", PlaceClip("Screen waiting", true, PlaceTarget, 1, LookAwayTime));
            // Everyone else's screen, once its owner's rests: a frame on the synced place, then a glide there from where it stays.
            var aiming = HeldPropRig.State(controller, machine, "Settle aim", PlaceClip("Screen settle aim", true, PlaceTarget, 1, .05f, synced: true));
            var settling = HeldPropRig.State(controller, machine, "Settle glide", GlideClip("Screen settle glide", true));
            var settled = HeldPropRig.State(controller, machine, "Settle arrive", PlaceClip("Screen settle arrive", false, PlaceTarget, 0, .05f, targetFrozen: true, synced: true));
            var waitOver = HeldPropRig.State(controller, machine, "Settled", PlaceClip("Screen settled place", true, PlaceTarget, 1));
            var catchLeft = HeldPropRig.State(controller, machine, "Left catch", PlaceClip("Screen left catch", true, PlaceLeft, 1));
            var catchRight = HeldPropRig.State(controller, machine, "Right catch", PlaceClip("Screen right catch", true, PlaceRight, 1));
            var left = HeldPropRig.State(controller, machine, "Left hand", PlaceClip("Screen left hand", false, PlaceLeft, 1));
            var right = HeldPropRig.State(controller, machine, "Right hand", PlaceClip("Screen right hand", false, PlaceRight, 1));
            machine.defaultState = start;
            var heldLeft = (ScreenHeldLeft, AnimatorConditionMode.If, 0f);
            var heldRight = (ScreenHeldRight, AnimatorConditionMode.If, 0f);
            var notLeft = (ScreenHeldLeft, AnimatorConditionMode.IfNot, 0f);
            var notRight = (ScreenHeldRight, AnimatorConditionMode.IfNot, 0f);
            var isPlaced = (ScreenPlaced, AnimatorConditionMode.If, 0f);
            var notPlaced = (ScreenPlaced, AnimatorConditionMode.IfNot, 0f);
            foreach (var state in new[] { start, placed, glide, arrive, waiting, aiming, settling, settled, waitOver })
            {
                Transition(state, catchLeft, heldLeft);
                Transition(state, catchRight, heldRight, notLeft);
            }
            Exit(start, placed, isPlaced);
            Exit(start, waiting, notPlaced);
            Transition(placed, glide, notPlaced);
            Exit(glide, arrive);
            Exit(arrive, placed, isPlaced);
            Exit(arrive, waiting, notPlaced);
            Transition(waiting, placed, isPlaced);
            Exit(waiting, glide, notPlaced);
            var remote = ("IsLocal", AnimatorConditionMode.IfNot, 0f);
            var settle = (SeenSettle, AnimatorConditionMode.Greater, .5f);
            var noSettle = (SeenSettle, AnimatorConditionMode.Less, .5f);
            Transition(placed, aiming, remote, settle, isPlaced);
            Exit(aiming, settling);
            Exit(settling, settled);
            Exit(settled, waitOver);
            Transition(waitOver, placed, noSettle);
            Transition(waitOver, glide, notPlaced);
            // The next update: frozen where it was taken, then riding the palm from there.
            Transition(catchLeft, left, heldLeft);
            Transition(catchRight, right, heldRight);
            Transition(catchLeft, placed, notLeft);
            Transition(catchRight, placed, notRight);
            // Let go: it stays where it is (its owner's latch keeps it placed); taken by the other hand: caught again.
            Transition(left, placed, notLeft, notRight);
            Transition(right, placed, notLeft, notRight);
            Transition(left, catchRight, notLeft, heldRight);
            Transition(right, catchLeft, notRight, heldLeft);
            foreach (var state in new[] { start, placed, glide, arrive, waiting, aiming, settling, settled, waitOver, catchLeft, catchRight, left, right }) state.writeDefaultValues = true;
        }

        // Leaves `from` once its clip has played once (and the conditions hold).
        private static void Exit(AnimatorState from, AnimatorState to, params (string name, AnimatorConditionMode mode, float value)[] conditions)
        {
            var transition = Transition(from, to, conditions);
            transition.hasExitTime = true; transition.exitTime = 1;
        }

        // The place frozen or not with one source weighed in (its target's offsets back to 0), the glide on the place
        // (`onPlace` 1) or on the target (0), the target frozen or on the home. Shorter than 0.2 s, it plays once.
        private static AnimationClip PlaceClip(string name, bool frozen, int source, float onPlace, float length = .2f, bool targetFrozen = false, bool synced = false)
        {
            var clip = new AnimationClip { name = name };
            void Set(string path, Type type, string property, float value) =>
                AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(path, type, property), AnimationCurve.Constant(0, length, value));
            foreach (string offset in new[] { "ParentPositionOffset", "ParentRotationOffset" })
            foreach (string axis in new[] { "x", "y", "z" })
                Set(ScreenPlace, typeof(VRCParentConstraint), "Sources.source" + PlaceTarget + "." + offset + "." + axis, 0);
            Set(ScreenPlace, typeof(VRCParentConstraint), "FreezeToWorld", frozen ? 1 : 0);
            // Catching a hand preserves the pickup offset. Arriving at home must instead use the animated zero
            // offset: rebaking on that unfreeze would preserve the old place and jump back when the glide lets go.
            Set(ScreenPlace, typeof(VRCParentConstraint), "RebakeOffsetsWhenUnfrozen", source == PlaceTarget ? 0 : 1);
            for (int s = PlaceTarget; s <= PlaceRight; s++) Set(ScreenPlace, typeof(VRCParentConstraint), "Sources.source" + s + ".Weight", s == source ? 1 : 0);
            Set(ScreenGlide, typeof(VRCParentConstraint), "Sources.source0.Weight", onPlace);
            Set(ScreenGlide, typeof(VRCParentConstraint), "Sources.source1.Weight", 1 - onPlace);
            Set(ScreenTarget, typeof(VRCParentConstraint), "FreezeToWorld", targetFrozen ? 1 : 0);
            Set(ScreenTarget, typeof(VRCParentConstraint), "Sources.source0.Weight", synced ? 0 : 1);
            Set(ScreenTarget, typeof(VRCParentConstraint), "Sources.source1.Weight", synced ? 1 : 0);
            if (length != .2f) Once(clip);
            return clip;
        }

        // Gliding back: the place frozen where the screen stayed, the target frozen where the eyes looked as it set off, the
        // glide easing from the one over to the other.
        private static AnimationClip GlideClip(string name = "Screen glide", bool synced = false)
        {
            var clip = PlaceClip(name, true, PlaceTarget, 1, targetFrozen: true, synced: synced);
            var ease = AnimationCurve.EaseInOut(0, 1, GlideTime, 0);
            var rise = AnimationCurve.EaseInOut(0, 0, GlideTime, 1);
            AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(ScreenGlide, typeof(VRCParentConstraint), "Sources.source0.Weight"), ease);
            AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(ScreenGlide, typeof(VRCParentConstraint), "Sources.source1.Weight"), rise);
            // The other curves end with the glide.
            foreach (var binding in AnimationUtility.GetCurveBindings(clip))
            {
                if (binding.path == ScreenGlide) continue;
                var curve = AnimationUtility.GetEditorCurve(clip, binding);
                AnimationUtility.SetEditorCurve(clip, binding, AnimationCurve.Constant(0, GlideTime, curve.keys[0].value));
            }
            Once(clip);
            return clip;
        }

        // A clip that plays once (its state's exit time then counts its own length).
        private static void Once(AnimationClip clip)
        {
            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = false;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
        }

        /// <summary>
        /// Whether the screen stays, its owner's call (synced as <see cref="ScreenPlaced"/>): it does once its middle is in
        /// their sight, and goes on staying until it has been out of their sight for <see cref="LookAwayTime"/> (a closed
        /// screen is out of sight, so it opens again before the eyes) or while a hand holds it. An open screen that glided
        /// back also stays once its glide had time to end ("Settled"), even when the view contact never saw it: it is where
        /// the eyes looked, and it only glides again after its owner has seen it and looked away (or it closed). Without
        /// that, a view contact that missed it made the screen glide, wait and glide again forever in front of its owner.
        /// After a glide, sight must stay valid for ViewConfirmTime before looking away can trigger another one; a
        /// single contact pulse on arrival cannot re-arm the loop. A released grab stays put but can recenter if out of sight.
        /// </summary>
        private static void StaysLayer(AnimatorController controller)
        {
            var machine = Layer(controller, "Screen stays");
            // Following lasts as long as a glide back and its arrival: then an open screen settles (below).
            var settle = new AnimationClip { name = "Screen following" };
            AnimationUtility.SetEditorCurve(settle, EditorCurveBinding.FloatCurve("", typeof(Animator), One), AnimationCurve.Constant(0, GlideTime + .15f, 1));
            Once(settle);
            var following = HeldPropRig.State(controller, machine, "Following", settle);
            var staying = HeldPropRig.State(controller, machine, "Staying", new AnimationClip { name = "Screen staying" });
            var away = new AnimationClip { name = "Screen looked away" };
            // Its length is the wait: a parameter of its own, which nothing reads.
            AnimationUtility.SetEditorCurve(away, EditorCurveBinding.FloatCurve("", typeof(Animator), One), AnimationCurve.Constant(0, LookAwayTime, 1));
            Once(away);
            var lookingAway = HeldPropRig.State(controller, machine, "Looking away", away);
            var holding = HeldPropRig.State(controller, machine, "Holding", new AnimationClip { name = "Screen holding" });
            var settled = HeldPropRig.State(controller, machine, "Settled", new AnimationClip { name = "Screen settled" });
            var confirm = new AnimationClip { name = "Screen confirming view" };
            AnimationUtility.SetEditorCurve(confirm, EditorCurveBinding.FloatCurve("", typeof(Animator), One), AnimationCurve.Constant(0, ViewConfirmTime, 1));
            Once(confirm);
            var confirming = HeldPropRig.State(controller, machine, "Confirming view", confirm);
            // Closed, it waits here, so opening it starts Following (and its settle time) afresh.
            var closed = HeldPropRig.State(controller, machine, "Closed", new AnimationClip { name = "Screen closed" });
            // Stay here: where it is, whatever its owner does, open or closed, until turned off. Its first place after the avatar
            // loads is before the eyes: nothing is held from before a world change.
            var pinned = HeldPropRig.State(controller, machine, "Pinned", new AnimationClip { name = "Screen pinned" });
            machine.defaultState = following;
            Drive(following, (ScreenPlaced, false));
            Drive(staying, (ScreenPlaced, true));
            Drive(holding, (ScreenPlaced, true));
            Drive(settled, (ScreenPlaced, true));
            Drive(confirming, (ScreenPlaced, true));
            Drive(closed, (ScreenPlaced, false));
            Drive(pinned, (ScreenPlaced, true));
            var local = ("IsLocal", AnimatorConditionMode.If, 0f);
            var pin = (ScreenPinned, AnimatorConditionMode.If, 0f);
            var unpin = (ScreenPinned, AnimatorConditionMode.IfNot, 0f);
            var notBusy = (ScreenBusy, AnimatorConditionMode.IfNot, 0f);
            var shut = new[] { (ScreenOpen, AnimatorConditionMode.IfNot, 0f), (Menu, AnimatorConditionMode.IfNot, 0f) };
            // Closing and grabbing take priority over the contact and timers.
            foreach (var state in new[] { staying, lookingAway, settled, confirming }) Transition(state, pinned, local, pin);
            foreach (var open in new[] { ScreenOpen, Menu }) Transition(pinned, following, unpin, (open, AnimatorConditionMode.If, 0f));
            Transition(pinned, closed, unpin, shut[0], shut[1]);
            Transition(pinned, holding, local, (ScreenHeldLeft, AnimatorConditionMode.If, 0));
            Transition(pinned, holding, local, (ScreenHeldRight, AnimatorConditionMode.If, 0));
            foreach (var state in new[] { following, staying, lookingAway, settled, confirming, holding }) Transition(state, closed, shut);
            foreach (var state in new[] { following, staying, lookingAway, settled, confirming })
            {
                Transition(state, holding, local, (ScreenHeldLeft, AnimatorConditionMode.If, 0));
                Transition(state, holding, local, (ScreenHeldRight, AnimatorConditionMode.If, 0));
            }
            foreach (var open in new[] { ScreenOpen, Menu }) Transition(closed, following, (open, AnimatorConditionMode.If, 0));
            foreach (var open in new[] { ScreenOpen, Menu }) Exit(following, settled, local, (open, AnimatorConditionMode.If, 0));
            Transition(settled, confirming, (ScreenInView, AnimatorConditionMode.If, 0));
            Transition(confirming, settled, (ScreenInView, AnimatorConditionMode.IfNot, 0));
            Exit(confirming, staying, (ScreenInView, AnimatorConditionMode.If, 0));
            Transition(staying, lookingAway, (ScreenInView, AnimatorConditionMode.IfNot, 0), notBusy);
            Transition(lookingAway, staying, (ScreenInView, AnimatorConditionMode.If, 0));
            Transition(lookingAway, staying, (ScreenBusy, AnimatorConditionMode.If, 0));
            Exit(lookingAway, following, (ScreenInView, AnimatorConditionMode.IfNot, 0), notBusy);
            Transition(holding, staying, (ScreenHeldLeft, AnimatorConditionMode.IfNot, 0), (ScreenHeldRight, AnimatorConditionMode.IfNot, 0));
        }

        /// <summary>
        /// Its owner's hold on the handle, latched and synced (as the hand screen's): a grab with the hand at the handle
        /// gripping takes it, the hand relaxing lets go. A PhysBone grab only starts the hold: Touch controllers' grab and
        /// pose inputs can release it mid-squeeze.
        /// </summary>
        private static void HandleGripLayer(AnimatorController controller)
        {
            var machine = Layer(controller, "Screen grip");
            var free = HeldPropRig.State(controller, machine, "Free", new AnimationClip { name = "Screen grip free" });
            var holdLeft = HeldPropRig.State(controller, machine, "Hold left", new AnimationClip { name = "Screen grip left" });
            var holdRight = HeldPropRig.State(controller, machine, "Hold right", new AnimationClip { name = "Screen grip right" });
            machine.defaultState = free;
            Hold(free, ScreenHeldLeft, ScreenHeldRight, false, false);
            Hold(holdLeft, ScreenHeldLeft, ScreenHeldRight, true, false);
            Hold(holdRight, ScreenHeldLeft, ScreenHeldRight, false, true);
            foreach (var (state, hand, gesture) in new[] { (holdLeft, ScreenHandL, "GestureLeft"), (holdRight, ScreenHandR, "GestureRight") })
            {
                foreach (var open in new[] { ScreenOpen, Menu })
                Transition(free, state, new[] { ("IsLocal", AnimatorConditionMode.If, 0f), (ScreenGrab + "_IsGrabbed", AnimatorConditionMode.If, 0f),
                    (hand, AnimatorConditionMode.If, 0f), (open, AnimatorConditionMode.If, 0f) }.Concat(Gripping(gesture)).ToArray());
                Transition(state, free, (ScreenOpen, AnimatorConditionMode.IfNot, 0), (Menu, AnimatorConditionMode.IfNot, 0));
                LetGo(state, free, gesture);
            }
        }

        /// <summary>
        /// The screen's size: its owner's from <see cref="ScreenSize"/> (Orbiters - N4N0 sets it), everyone else's from the
        /// place block (<see cref="SeenSize"/>).
        /// </summary>
        private static void SizeLayer(AnimatorController controller)
        {
            var machine = Layer(controller, "Screen size");
            var clips = new[] { (0f, SmallestScreen), (1f, LargestScreen) }.Select(end =>
            {
                var clip = new AnimationClip { name = "Screen size " + end.Item2 };
                foreach (var axis in new[] { "x", "y", "z" })
                {
                    Curve(clip, ScreenObject, typeof(Transform), "m_LocalScale." + axis, end.Item2);
                    Curve(clip, RoomScreen, typeof(Transform), "m_LocalScale." + axis, end.Item2);
                }
                return (end.Item1, clip);
            }).ToList();
            AnimatorState Sized(string name, string parameter)
            {
                var size = new BlendTree { name = name, blendType = BlendTreeType.Simple1D, blendParameter = parameter, useAutomaticThresholds = false };
                foreach (var (at, clip) in clips) size.AddChildQuietly(clip, at);
                var state = HeldPropRig.State(controller, machine, name, size);
                state.writeDefaultValues = true;
                return state;
            }
            var others = Sized("Size", SeenSize);
            var owner = Sized("Owner's size", ScreenSize);
            machine.defaultState = others;
            Transition(others, owner, ("IsLocal", AnimatorConditionMode.If, 0));
            Transition(owner, others, ("IsLocal", AnimatorConditionMode.IfNot, 0));
        }

        // The floats at the screen's own home, so that a screen that has heard nothing yet is before the eyes.
        private static readonly (string name, float value)[] SyncedPlaceDefaults =
        {
            (SeenX, 0), (SeenY, 0), (SeenZ, ScreenHomeFromEyes.z / SyncedPlaceRange),
        };

        /// <summary>
        /// Everyone else's place block (screen version 18). One layer says where the text channel's pointer stands: on a
        /// place pointer (<see cref="PlacePointers"/>), after <see cref="PlaceWait"/> (the values arrive a little after their
        /// pointer) the values are taken (<see cref="PlaceTake"/>), and on the settling pointer, <see cref="PlaceWait"/>
        /// later still, <see cref="SeenSettle"/> is on until the pointer moves on. Another keeps what was taken every update
        /// (each float keeps itself, Write Defaults on or off), or takes the values while <see cref="PlaceTake"/> is on: the
        /// text's late values, which never carry the next block's bytes. Its owner's client takes nothing: its size is its
        /// own parameter.
        /// </summary>
        private static void PlaceBlockLayers(AnimatorController controller, int textSync)
        {
            var (quiet, settles) = PlacePointers(textSync);
            var machine = Layer(controller, "Screen place block");
            AnimationClip Gate(string name, float take, float settle, float length)
            {
                var clip = Hidden(new AnimationClip { name = name });
                AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve("", typeof(Animator), PlaceTake), AnimationCurve.Constant(0, length, take));
                AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve("", typeof(Animator), SeenSettle), AnimationCurve.Constant(0, length, settle));
                return clip;
            }
            var none = HeldPropRig.State(controller, machine, "None", Gate("Place block none", 0, 0, .2f));
            machine.defaultState = none;
            var others = ("IsLocal", AnimatorConditionMode.IfNot, 0f);
            foreach (var (pointer, settling) in new[] { (quiet, false), (settles, true) })
            {
                string what = settling ? "settle" : "place";
                var at = (TextPointer, AnimatorConditionMode.Equals, (float)pointer);
                var away = (TextPointer, AnimatorConditionMode.NotEqual, (float)pointer);
                var wait = HeldPropRig.State(controller, machine, "Wait " + what, Gate("Place block wait " + what, 0, 0, PlaceWait));
                var take = HeldPropRig.State(controller, machine, "Take " + what, Gate("Place block take " + what, 1, 0, PlaceWait));
                Transition(none, wait, others, at);
                Exit(wait, take, at);
                Transition(wait, none, away);
                Transition(take, none, away);
                if (settling)
                {
                    var settle = HeldPropRig.State(controller, machine, "Settle", Gate("Place block settle", 1, 1, PlaceWait));
                    Exit(take, settle, at);
                    Transition(settle, none, away);
                    settle.writeDefaultValues = true;
                }
                wait.writeDefaultValues = true; take.writeDefaultValues = true;
            }
            none.writeDefaultValues = true;

            var seen = Layer(controller, "Screen place seen");
            var tree = Hidden(new BlendTree { name = "Screen place seen", blendType = BlendTreeType.Direct });
            var children = new List<ChildMotion>();
            foreach (var (parameter, value) in new[] { (SeenX, 0), (SeenY, 1), (SeenZ, 2), (SeenSize, 3) })
            {
                var keep = Copy(parameter + " keeps", parameter, Clip(parameter, -1), Clip(parameter, 1));
                var takes = Copy(parameter + " takes", TextLate(value, ValueLag), Clip(parameter, -1), Clip(parameter, 1));
                var either = Hidden(new BlendTree { name = parameter, blendType = BlendTreeType.Simple1D, blendParameter = PlaceTake, useAutomaticThresholds = false });
                either.AddChildQuietly(keep, 0);
                either.AddChildQuietly(takes, 1);
                children.Add(new ChildMotion { motion = either, directBlendParameter = One, timeScale = 1 });
            }
            tree.children = children.ToArray();
            var state = HeldPropRig.State(controller, seen, "Seen", tree);
            state.writeDefaultValues = true;
            seen.defaultState = state;
        }

        /// <summary>
        /// The place from the eyes everyone else took from the place block, on every client (a direct blend tree of one tree
        /// per axis: no layer per axis). Only everyone else's screen goes there, on <see cref="SeenSettle"/> (<see cref="PlaceLayer"/>).
        /// </summary>
        private static void SyncedPlaceLayer(AnimatorController controller)
        {
            var machine = Layer(controller, "Screen synced place");
            var all = Hidden(new BlendTree { name = "Screen synced place", blendType = BlendTreeType.Direct });
            var children = new List<ChildMotion>();
            foreach (var (parameter, axis) in new[] { (SeenX, "x"), (SeenY, "y"), (SeenZ, "z") })
            {
                var tree = Hidden(new BlendTree { name = "Screen synced " + axis, blendType = BlendTreeType.Simple1D, blendParameter = parameter, useAutomaticThresholds = false });
                foreach (float end in new[] { -1f, 1f })
                {
                    var clip = Hidden(new AnimationClip { name = "Screen synced " + axis + " " + end });
                    Curve(clip, SyncedPlace, typeof(Transform), "m_LocalPosition." + axis, end * SyncedPlaceRange);
                    tree.AddChildQuietly(clip, end);
                }
                children.Add(new ChildMotion { motion = tree, directBlendParameter = One, timeScale = 1 });
            }
            all.children = children.ToArray();
            var state = HeldPropRig.State(controller, machine, "Place", all);
            state.writeDefaultValues = true;
            machine.defaultState = state;
        }

        /// <summary>The handle, shown to its owner and grabbable while the screen is open.</summary>
        private static void HandleLayer(AnimatorController controller)
        {
            var machine = Layer(controller, "Screen handle");
            AnimationClip Clip(string name, bool on)
            {
                var clip = new AnimationClip { name = name };
                Curve(clip, ScreenHandle, typeof(GameObject), "m_IsActive", on ? 1 : 0);
                Curve(clip, ScreenHandle + "/Grab", typeof(VRCPhysBone), "m_Enabled", on ? 1 : 0);
                return clip;
            }
            var off = HeldPropRig.State(controller, machine, "Off", Clip("Screen handle hidden", false));
            var on = HeldPropRig.State(controller, machine, "On", Clip("Screen handle shown", true));
            off.writeDefaultValues = true; on.writeDefaultValues = true;
            machine.defaultState = off;
            foreach (var trigger in new[] { ScreenOpen, Menu })
                Transition(off, on, ("IsLocal", AnimatorConditionMode.If, 0), (trigger, AnimatorConditionMode.If, 0));
            Transition(on, off, (ScreenOpen, AnimatorConditionMode.IfNot, 0), (Menu, AnimatorConditionMode.IfNot, 0));
        }
    }
}
