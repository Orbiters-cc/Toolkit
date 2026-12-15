using System.Collections.Generic;
using System.Linq;
using UnityEditor.Animations;
using UnityEngine;
using VRC.SDK3.Avatars.ScriptableObjects;
using VRC.SDK3.Dynamics.Constraint.Components;
using VRC.SDK3.Dynamics.PhysBone.Components;
using static Orbiters.Toolkit.Editor.VRChat.HeldPropRig;

namespace Orbiters.Toolkit.Editor.VRChat
{
    public static partial class HandScreenInstaller
    {
        // Who carries each handle: one of its constraint's sources (AtHome, InLeftHand… CarriedRight).
        private sealed class Hold
        {
            public string Name; public int Left, Right; public bool Grabbable;
            public (string, AnimatorConditionMode, float)[] When;
        }

        private static Hold[] Holds(Rig rig) => rig.CarryWithWrist ? new[]
        {
            // Carried whole, turning with the hand. A second hand on the other handle changes nothing: the first still carries
            // it, and when it lets go the second takes it from where it is (no stretch: Rig.CarryWithWrist).
            new Hold { Name = "Left hand", Left = CarriedLeft, Right = CarriedLeft, Grabbable = true, When = Held(rig, true, false) },
            new Hold { Name = "Right hand", Left = CarriedRight, Right = CarriedRight, Grabbable = true, When = Held(rig, false, true) },
        } : new[]
        {
            // One hand carries the whole screen from where it took it (facing the owner) and leaves the other free to take
            // the second handle.
            new Hold { Name = "Left hand", Left = CarriedLeft, Right = CarriedLeft, Grabbable = true, When = Held(rig, true, false) },
            new Hold { Name = "Right hand", Left = CarriedRight, Right = CarriedRight, Grabbable = true, When = Held(rig, false, true) },
            // Both hands: each handle on a palm, so everyone sees the screen exactly between the owner's hands.
            new Hold { Name = "Both hands", Left = InLeftHand, Right = InRightHand, When = Held(rig, true, true).Append((rig.Crossed, AnimatorConditionMode.IfNot, 0f)).ToArray() },
            new Hold { Name = "Both hands crossed", Left = InRightHand, Right = InLeftHand, When = Held(rig, true, true).Append((rig.Crossed, AnimatorConditionMode.If, 0f)).ToArray() },
        };

        private static (string, AnimatorConditionMode, float)[] Held(Rig rig, bool left, bool right) => new[]
        {
            (rig.HeldLeft, left ? AnimatorConditionMode.If : AnimatorConditionMode.IfNot, 0f),
            (rig.HeldRight, right ? AnimatorConditionMode.If : AnimatorConditionMode.IfNot, 0f)
        };

        internal static void BuildController(GameObject root, string folder)
        {
            var controller = AnimatorController.CreateAnimatorControllerAtPath(folder + "/Hand screen.controller");
            AddRigParameters(controller, ScreenRig);
            Placement(controller, controller.layers[0].stateMachine, ScreenRig);
            OwnerGrip(controller, ScreenRig);
            Install(root, folder, controller, MenuPath, "Screen menu", new List<VRCExpressionsMenu.Control>
            {
                Control("Show screen", VRCExpressionsMenu.Control.ControlType.Toggle, Enabled),
                Control("Drop screen", VRCExpressionsMenu.Control.ControlType.Button, Drop)
            }, new[] { Parameter(Enabled), Parameter(HeldLeft), Parameter(HeldRight), Parameter(Crossed), Parameter(Drop, synced: false) });
        }

        /// <summary>
        /// The rig's layers in another prop's controller (N4N0's hand player): where the handles are and its owner's grip,
        /// under <see cref="Rig.Layers"/>' names, its animator parameters added where missing. The expression parameters are
        /// the caller's.
        /// </summary>
        internal static void RigLayers(AnimatorController controller, Rig rig)
        {
            AddRigParameters(controller, rig);
            Placement(controller, Layer(controller, rig.Layers + "Place"), rig);
            OwnerGrip(controller, rig);
        }

        private static void AddRigParameters(AnimatorController controller, Rig rig)
        {
            var bools = new List<string> { rig.Enabled, rig.HeldLeft, rig.HeldRight, rig.Crossed, rig.Drop, rig.GrabLeftHandle + "_IsGrabbed", rig.GrabRightHandle + "_IsGrabbed",
                rig.LeftAtLeft, rig.RightAtLeft, rig.LeftAtRight, rig.RightAtRight, "IsLocal" };
            if (rig.Respawn != null) bools.Add(rig.Respawn);
            if (rig.Holder != null)
            {
                controller.AddParameter(rig.Holder, AnimatorControllerParameterType.Int);
                for (int side = 0; side < 2; side++) bools.Add(rig.Guest(side) + "_IsGrabbed");
            }
            foreach (var parameter in bools)
                if (!controller.parameters.Any(p => p.name == parameter)) controller.AddParameter(parameter, AnimatorControllerParameterType.Bool);
            foreach (var gesture in new[] { "GestureLeft", "GestureRight" })
                if (!controller.parameters.Any(p => p.name == gesture)) controller.AddParameter(gesture, AnimatorControllerParameterType.Int);
        }

        // ---- Where the handles are: at home, dropped in the world, or carried ----

        private static void Placement(AnimatorController controller, AnimatorStateMachine machine, Rig rig)
        {
            var holds = Holds(rig);
            var off = State(controller, machine, "Off", Pose(rig, false, false, 0, 0, false, toHome: true));
            var spawn = State(controller, machine, "Spawn", Pose(rig, true, false, 0, 0, true, toHome: true));
            var dropped = State(controller, machine, "Dropped", Pose(rig, true, true, 0, 0, true));
            var held = holds.Select(h => State(controller, machine, h.Name, Pose(rig, true, false, h.Left, h.Right, h.Grabbable))).ToArray();
            // One update world-frozen before another hold: unfreezing measures where each handle is from its new source, so
            // a screen carried in one hand keeps its place (handles on a palm go onto it the next update).
            var caught = holds.Select(h => State(controller, machine, h.Name + " catch", Pose(rig, true, true, h.Left, h.Right, false))).ToArray();
            // The placement layer knows which hand actually carries a two-handed screen. Reading
            // contacts or the two grip booleans alone would lose that ordering on a hand-off.
            void Report(AnimatorState state, int holder)
            {
                if (rig.Holder == null) return;
                var driver = state.AddStateMachineBehaviour<VRC.SDK3.Avatars.Components.VRCAvatarParameterDriver>();
                driver.localOnly = true;
                driver.parameters.Add(new VRC.SDKBase.VRC_AvatarParameterDriver.Parameter { name = rig.Holder, value = holder });
            }
            Report(off, 0); Report(spawn, 0); Report(dropped, 0);
            for (int i = 0; i < held.Length; i++)
            {
                Report(held[i], i + 1);
                Report(caught[i], i + 1);
                if (rig.Holder != null) Transition(caught[i], held[i], Held(rig, true, true));
            }
            machine.defaultState = off;
            Transition(off, spawn, (rig.Enabled, AnimatorConditionMode.If, 0));
            foreach (var state in new[] { spawn, dropped }.Concat(held).Concat(caught))
                Transition(state, off, (rig.Enabled, AnimatorConditionMode.IfNot, 0));
            if (rig.Respawn != null)
            {
                // A new size: back home before its owner's eyes, at that size (a desktop user cannot stretch it by hand). Two
                // updates unfrozen: on the one it unfreezes, VRChat measures every source's offset where the handle is (it
                // would stay where it was, seen live 2026-12-13); the next takes the animated 0 home.
                var unfreeze = State(controller, machine, "Respawn", Pose(rig, true, false, 0, 0, true, toHome: true));
                Report(unfreeze, 0);
                DriveEverywhere(unfreeze, (rig.Respawn, false));
                DriveEverywhere(spawn, (rig.Respawn, false));
                Transition(unfreeze, spawn, (rig.Enabled, AnimatorConditionMode.If, 0));
                Transition(unfreeze, off, (rig.Enabled, AnimatorConditionMode.IfNot, 0));
                foreach (var state in new[] { dropped }.Concat(held).Concat(caught))
                    Transition(state, unfreeze, (rig.Enabled, AnimatorConditionMode.If, 0), (rig.Respawn, AnimatorConditionMode.If, 0));
            }
            // The next update: the handles are home, then they wait there world-fixed.
            Transition(spawn, dropped, (rig.Enabled, AnimatorConditionMode.If, 0));
            // Without a stretch, both hands taking it at once: the left one carries it.
            if (rig.CarryWithWrist) Transition(dropped, held[0], Held(rig, true, true));
            var none = Held(rig, false, false);
            for (int i = 0; i < holds.Length; i++)
            {
                // Dropped is already frozen.
                Transition(dropped, held[i], holds[i].When);
                Transition(caught[i], held[i], holds[i].When);
                for (int j = 0; j < holds.Length; j++)
                    if (j != i) { Transition(held[j], caught[i], holds[i].When); Transition(caught[j], caught[i], holds[i].When); }
                Transition(held[i], dropped, none);
                Transition(caught[i], dropped, none);
            }
            if (rig.Holder == null) return;
            for (int side = 0; side < 2; side++)
            {
                var source = HandleSources + side;
                var guest = State(controller, machine, GuestBase(side), Pose(rig, true, false, source, source, true));
                Report(guest, 3);
                string grabbed = rig.Guest(side) + "_IsGrabbed";
                Transition(dropped, guest, none.Append((grabbed, AnimatorConditionMode.If, 0f))
                    .Append((rig.Drop, AnimatorConditionMode.IfNot, 0f)).ToArray());
                Transition(guest, off, (rig.Enabled, AnimatorConditionMode.IfNot, 0));
                Transition(guest, spawn, (rig.Respawn, AnimatorConditionMode.If, 0));
                Transition(guest, dropped, (rig.Drop, AnimatorConditionMode.If, 0));
                Transition(guest, caught[0], (rig.HeldLeft, AnimatorConditionMode.If, 0));
                Transition(guest, caught[1], (rig.HeldRight, AnimatorConditionMode.If, 0));
                Transition(guest, dropped, (grabbed, AnimatorConditionMode.IfNot, 0));
            }
        }

        private static AnimationClip Pose(Rig rig, bool visible, bool frozen, int left, int right, bool grabbable, bool toHome = false)
        {
            var clip = new AnimationClip();
            // Unfreezing measures every source's offset where the handle is. On a palm, a handle sits on it whatever was
            // measured; back home, on its home again. The carried sources are never animated: they keep the offsets measured
            // where the screen was taken.
            var onSource = toHome ? new[] { AtHome, InLeftHand, InRightHand } : new[] { InLeftHand, InRightHand };
            foreach (var (handle, holder) in new[] { (rig.Prefix + LeftHandle, left), (rig.Prefix + RightHandle, right) })
            {
                foreach (int source in onSource)
                foreach (string offset in new[] { "ParentPositionOffset", "ParentRotationOffset" })
                foreach (string axis in new[] { "x", "y", "z" })
                    Curve(clip, handle, typeof(VRCParentConstraint), "Sources.source" + source + "." + offset + "." + axis, 0);
                Curve(clip, handle, typeof(VRCParentConstraint), "FreezeToWorld", frozen ? 1 : 0);
                for (int source = 0; source < HandleSources + (rig.Holder == null ? 0 : 2); source++)
                    Curve(clip, handle, typeof(VRCParentConstraint), "Sources.source" + source + ".Weight", source == holder ? 1 : 0);
                Curve(clip, handle + "/Grab", typeof(VRCPhysBone), "m_Enabled", grabbable ? 1 : 0);
            }
            if (rig.Holder != null)
            {
                for (int side = 0; side < 2; side++)
                {
                    var path = rig.Prefix + GuestBase(side);
                    bool carrying = left == HandleSources + side;
                    Curve(clip, path, typeof(VRCParentConstraint), "FreezeToWorld", carrying ? 1 : 0);
                    Curve(clip, path + "/Grab", typeof(VRCPhysBone), "m_Enabled", carrying || (visible && frozen && grabbable) ? 1 : 0);
                }
            }
            Curve(clip, rig.Prefix + Frame, typeof(GameObject), "m_IsActive", visible ? 1 : 0);
            return clip;
        }

        // ---- The owner's hands ----

        /// <summary>
        /// A PhysBone grab on a handle starts the owner's hold, which is latched (and synced, so everyone follows the
        /// owner's hands) rather than left to the grab: Touch's grab and pose inputs can release a PhysBone mid-squeeze.
        /// The contacts tell which hand took which handle. While one hand holds the screen, the other takes the other
        /// handle to stretch it; relaxing a hand lets go.
        /// </summary>
        private static void OwnerGrip(AnimatorController controller, Rig rig)
        {
            var machine = Layer(controller, rig.Layers + "Owner grip");
            var free = State(controller, machine, "Free", new AnimationClip());
            Drive(free, (rig.HeldLeft, false), (rig.HeldRight, false), (rig.Crossed, false));
            var both = State(controller, machine, "Hold both", new AnimationClip());
            Drive(both, (rig.HeldLeft, true), (rig.HeldRight, true), (rig.Crossed, false));
            var crossed = State(controller, machine, "Hold both crossed", new AnimationClip());
            Drive(crossed, (rig.HeldLeft, true), (rig.HeldRight, true), (rig.Crossed, true));
            machine.defaultState = free;
            var hands = new[] { (left: true, name: "left", gesture: "GestureLeft"), (left: false, name: "right", gesture: "GestureRight") };
            var handles = new[] { (left: true, name: "left", grabbed: rig.GrabLeftHandle + "_IsGrabbed"), (left: false, name: "right", grabbed: rig.GrabRightHandle + "_IsGrabbed") };
            string At(bool leftHand, bool leftHandle) => leftHand ? (leftHandle ? rig.LeftAtLeft : rig.LeftAtRight) : (leftHandle ? rig.RightAtLeft : rig.RightAtRight);
            // One hand on one handle. The hand that picked the screen up may keep its native grab (Touch only lets go of it
            // on a full fist), so the other hand counts as soon as it takes the other handle: that grab is never the first one.
            var holding = new AnimatorState[2, 2];
            foreach (var hand in hands)
            foreach (var handle in handles)
            {
                var state = State(controller, machine, "Hold " + hand.name + " at " + handle.name + " handle", new AnimationClip());
                Drive(state, (rig.HeldLeft, hand.left), (rig.HeldRight, !hand.left), (rig.Crossed, false));
                holding[hand.left ? 0 : 1, handle.left ? 0 : 1] = state;
                Transition(free, state, new[] { ("IsLocal", AnimatorConditionMode.If, 0f), (rig.Enabled, AnimatorConditionMode.If, 0f), (rig.Drop, AnimatorConditionMode.IfNot, 0f),
                    (handle.grabbed, AnimatorConditionMode.If, 0f), (At(hand.left, handle.left), AnimatorConditionMode.If, 0f) }.Concat(Gripping(hand.gesture)).ToArray());
                Transition(state, free, (rig.Enabled, AnimatorConditionMode.IfNot, 0));
                Transition(state, free, (rig.Drop, AnimatorConditionMode.If, 0));
                LetGo(state, free, hand.gesture);
                // Crossed when the left hand ends up on the right handle.
                var other = handles[handle.left ? 1 : 0];
                Transition(state, hand.left == handle.left ? both : crossed, Gripping(hands[hand.left ? 1 : 0].gesture)
                    .Concat(new[] { (other.grabbed, AnimatorConditionMode.If, 0f), (At(!hand.left, other.left), AnimatorConditionMode.If, 0f) }).ToArray());
            }
            foreach (var (state, isCrossed) in new[] { (both, false), (crossed, true) })
            {
                Transition(state, free, (rig.Enabled, AnimatorConditionMode.IfNot, 0));
                Transition(state, free, (rig.Drop, AnimatorConditionMode.If, 0));
                foreach (float relaxed in new[] { 0f, 2f }) LetGo(state, free, "GestureLeft", ("GestureRight", AnimatorConditionMode.Equals, relaxed));
                // One hand lets go: the other carries the whole screen again, from the handle it holds.
                LetGo(state, holding[0, isCrossed ? 1 : 0], "GestureRight");
                LetGo(state, holding[1, isCrossed ? 0 : 1], "GestureLeft");
            }
        }
    }
}
