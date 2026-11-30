using System.Collections.Generic;
using UnityEditor.Animations;
using UnityEngine;
using VRC.Dynamics;
using VRC.SDK3.Avatars.ScriptableObjects;
using VRC.SDK3.Dynamics.Constraint.Components;
using VRC.SDK3.Dynamics.Contact.Components;
using static Orbiters.Toolkit.Editor.VRChat.HeldPropRig;

namespace Orbiters.Toolkit.Editor.VRChat
{
    /// <summary>
    /// N4N0's world anchor (Orbiters - N4N0 batch 2026-11-30, M2): two points its owner drops in the world, which say over OSC where
    /// they are from the head, so that the app knows exactly how VRChat's world moves through the play space (a 3D capture shown in
    /// VR then stays where it is in the world when its owner walks, turns, jumps or falls, as it does in the world itself).
    /// <para>
    /// <see cref="WorldHold"/> on (the app sets it over OSC) freezes <c>Shown/World</c> where it is (its parent constraint's
    /// FreezeToWorld, as the link card's), with its two points A (at the eyes when dropped) and B (<see cref="WorldBaseline"/> to the
    /// right of them); off, it follows the head again, and the next on drops it anew. Each point is a contact sender; four proximity
    /// receivers at the head (at the eyes, and <see cref="WorldSpacing"/> along the head's right, up and forward) read how far each
    /// point is (<see cref="WorldValue"/>: 1 at the receiver, 0 at <see cref="WorldReach"/> or further): the app trilaterates both
    /// points in the head's frame and, with the headset's pose, places them in the play space.
    /// </para>
    /// <para>
    /// The 1024-pair limit of VRChat's contacts (a world-fixed 5 m cell stops at 1024 pairs, tags or not; see
    /// <see cref="ContactRoom"/>): all of it is copied into a room of its own, <see cref="WorldRoomDrop"/> below the avatar (twice the
    /// contact room's depth, so nothing of the contact room or of anyone's shares its cells), local only (senders and receivers, on
    /// a room shown on its owner's client only): its 2 senders and 8 receivers make 8 pairs. The copies are children of one
    /// object, so the drop is the same offset for all of them and every distance is the real one (as in the contact room).
    /// </para>
    /// <para>
    /// The parameters: one bool and eight floats, none synced and none saved: no network bits.
    /// </para>
    /// </summary>
    public static partial class N4N0Installer
    {
        /// <summary>Local, set by Orbiters - N4N0 over OSC: the anchor is dropped and stays where it is in the world.</summary>
        public const string WorldHold = "N4N0/World/Hold";
        /// <summary>Local, read by Orbiters - N4N0: point A's or B's (<paramref name="b"/>) proximity at receiver <paramref name="i"/> (0: the eyes, 1: right, 2: up, 3: forward).</summary>
        public static string WorldValue(bool b, int i) => "N4N0/World/" + (b ? "B" : "A") + i;
        internal const string WorldAnchor = Shown + "/World", WorldA = WorldAnchor + "/A", WorldB = WorldAnchor + "/B";
        internal const string WorldRoom = ContactRoom + "/World room", WorldRoomHead = WorldRoom + "/Head";
        internal const string WorldTagA = "N4N0WorldA", WorldTagB = "N4N0WorldB";
        // How far a receiver reads (the app drops the anchor again before it gets there): VRChat's contacts read no further than
        // 3 world metres, whatever the radius or the avatar's scale (the SDK's contact simulation, 2026-11-30: a radius of 10,
        // receivers scaled 10 times and an avatar scaled 2 times all read world metres against 3 m). In N4N0's own units (its
        // eyes 1.6 m up: they scale with the avatar): the receivers' spacing and point B from A, from which the app reads the
        // avatar's size. Senders as small as contacts allow: a proximity reads from the sender's surface.
        internal const float WorldReach = 3f, WorldSpacing = .15f, WorldBaseline = .6f, WorldSenderRadius = .001f;
        internal const float WorldRoomDrop = 2 * RoomDrop;
        internal static readonly Vector3[] WorldReceivers = { Vector3.zero, Vector3.right * WorldSpacing, Vector3.up * WorldSpacing, Vector3.forward * WorldSpacing };

        /// <summary>Whether a placed N4N0 has the world anchor.</summary>
        internal static bool HasWorldAnchor(Transform n4n0) => n4n0 != null && n4n0.Find(WorldRoomHead) != null && n4n0.Find(WorldB) != null;

        /// <summary>The anchor and its room, once the contact room exists (<see cref="AddContactRoom"/>).</summary>
        private static void AddWorldAnchor(Transform n4n0)
        {
            var shown = n4n0.Find(Shown);
            var head = n4n0.Find(Head);
            var room = n4n0.Find(ContactRoom);
            if (shown == null || head == null || room == null || n4n0.Find(WorldAnchor) != null) return;
            // The anchor: at the head until dropped.
            var anchor = Child(shown, "World");
            var hold = anchor.gameObject.AddComponent<VRCParentConstraint>();
            hold.Sources.Add(new VRCConstraintSource(head, 1));
            hold.IsActive = true; hold.Locked = true;
            var a = Child(anchor, "A");
            var b = Child(anchor, "B");
            b.localPosition = Vector3.right * WorldBaseline;
            // Its room: the head's copy with the receivers, the points' copies with the senders, all one offset below.
            var world = Child(room, "World room");
            var headCopy = WorldCopy(world, "Head", head);
            foreach (bool isB in new[] { false, true })
            {
                var point = WorldCopy(world, isB ? "B" : "A", isB ? b : a);
                var sender = point.gameObject.AddComponent<VRCContactSender>();
                sender.shapeType = ContactBase.ShapeType.Sphere; sender.radius = WorldSenderRadius; LocalOnlySender(sender, true);
                sender.collisionTags.Add(isB ? WorldTagB : WorldTagA);
                for (int i = 0; i < WorldReceivers.Length; i++)
                {
                    var at = Child(headCopy, (isB ? "B" : "A") + i);
                    at.localPosition = WorldReceivers[i];
                    var receiver = at.gameObject.AddComponent<VRCContactReceiver>();
                    receiver.shapeType = ContactBase.ShapeType.Sphere; receiver.radius = WorldReach;
                    receiver.allowSelf = true; receiver.allowOthers = false; receiver.localOnly = true;
                    receiver.receiverType = ContactReceiver.ReceiverType.Proximity; receiver.parameter = WorldValue(isB, i);
                    receiver.collisionTags.Add(isB ? WorldTagB : WorldTagA);
                }
            }
        }

        // A copy of `source` in the world room: as it is turned, where it is but for the room's drop (in the room's axes, the same for
        // every copy).
        private static Transform WorldCopy(Transform parent, string name, Transform source)
        {
            var copy = Child(parent, name);
            var place = copy.gameObject.AddComponent<VRCPositionConstraint>();
            place.Sources.Add(new VRCConstraintSource(source, 1));
            place.PositionOffset = Vector3.down * WorldRoomDrop;
            place.IsActive = true; place.Locked = true;
            var turn = copy.gameObject.AddComponent<VRCRotationConstraint>();
            turn.Sources.Add(new VRCConstraintSource(source, 1));
            turn.IsActive = true; turn.Locked = true;
            return copy;
        }

        /// <summary>The anchor follows the head, or holds where it was when <see cref="WorldHold"/> came on.</summary>
        private static void WorldAnchorController(AnimatorController controller, List<VRCExpressionParameters.Parameter> parameters)
        {
            controller.AddParameter(WorldHold, AnimatorControllerParameterType.Bool);
            foreach (bool isB in new[] { false, true })
                for (int i = 0; i < WorldReceivers.Length; i++)
                    controller.AddParameter(WorldValue(isB, i), AnimatorControllerParameterType.Float);
            var machine = Layer(controller, "World anchor");
            AnimationClip Clip(string name, bool frozen)
            {
                var clip = new AnimationClip { name = name };
                Curve(clip, WorldAnchor, typeof(VRCParentConstraint), "FreezeToWorld", frozen ? 1 : 0);
                return clip;
            }
            var follow = State(controller, machine, "Follow", Clip("World anchor follows", false));
            var held = State(controller, machine, "Held", Clip("World anchor held", true));
            follow.writeDefaultValues = true; held.writeDefaultValues = true;
            machine.defaultState = follow;
            Transition(follow, held, (WorldHold, AnimatorConditionMode.If, 0));
            Transition(held, follow, (WorldHold, AnimatorConditionMode.IfNot, 0));
            parameters.Add(Parameter(WorldHold, synced: false));
            foreach (bool isB in new[] { false, true })
                for (int i = 0; i < WorldReceivers.Length; i++)
                    parameters.Add(Parameter(WorldValue(isB, i), synced: false, type: VRCExpressionParameters.ValueType.Float));
        }
    }
}
