using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using VRC.Dynamics;
using VRC.SDK3.Avatars.ScriptableObjects;
using VRC.SDK3.Dynamics.Constraint.Components;
using VRC.SDK3.Dynamics.Contact.Components;
using VRC.SDKBase.Validation.Performance;
using VRC.SDKBase.Validation.Performance.Stats;
using static Orbiters.Toolkit.Editor.VRChat.HeldPropRig;

namespace Orbiters.Toolkit.Editor.VRChat
{
    /// <summary>
    /// N4N0's world anchor (Orbiters - N4N0 batch 2026-11-30, M2): two points its owner drops in the world, which say over OSC where
    /// they are from the head, so that the app knows exactly how VRChat's world moves through the play space (a 3D capture shown in
    /// VR then stays where it is in the world when its owner walks, turns, jumps or falls, as it does in the world itself).
    /// <para>
    /// The 1024-pair limit of VRChat's contacts (a world-fixed 5 m cell stops at 1024 pairs, tags or not; see
    /// <see cref="ContactRoom"/>): all of it lives in a room of its own, <see cref="WorldRoomDrop"/> below the avatar (twice the
    /// contact room's depth, so nothing of the contact room or of anyone's shares its cells), local only (senders and receivers, on
    /// a room shown on its owner's client only): its 2 senders and 8 receivers make 8 pairs. The anchor (<c>Shown/World</c>, a
    /// parent constraint on N4N0's eyes, <see cref="Gaze"/>: where the avatar sees from, turned like its head) follows the head;
    /// <see cref="WorldHold"/> on (the app sets it over OSC) freezes it where it is (FreezeToWorld, as the link card's); off, it
    /// follows the head again, and the next on drops it anew. The room holds a copy of the eyes, with four proximity receivers a
    /// point (at the eyes, and <see cref="WorldSpacing"/> along the head's right, up and forward), and a copy of the anchor with
    /// its two points A (at the eyes) and B (<see cref="WorldBaseline"/> to the right), each a contact sender.
    /// </para>
    /// <para>
    /// Turned like the head, the receivers read the points in the headset's own frame: the app places them with the headset's pose
    /// and needs nothing else (batch 2026-11-30 M, round 8). The first anchor (Toolkit 0.5.6 to 0.5.9, <c>N4N0/World/A0..B3</c>)
    /// copied N4N0's <see cref="Head"/>, at the head bone and turned like the avatar's body: upright, but its heading in the room
    /// is the body's, which the app can only infer (round 7). Its N4N0s keep it (their prefab's room, or one given back by the World
    /// anchor option), and every controller made since reads both: <see cref="WorldValue(bool, int, bool)"/>. Both copies take the same offset below what they copy (it turns with the avatar, the same for
    /// both: a single frozen anchor in the room was 104 m off on an avatar tilted 30 degrees, the SDK's contact simulation), so every
    /// distance is the real one between the head and where the head was. The receivers' values (<see cref="WorldValue"/>: 1 at the
    /// receiver, 0 at <see cref="WorldReach"/> world metres or further) let the app trilaterate both points in the head's frame.
    /// </para>
    /// <para>
    /// The cost: 5 constraints (the anchor's parent constraint, a position and a rotation constraint for each copy), 10 contacts
    /// that VRChat leaves out of the performance rank (local only), and seventeen parameters (the hold, both anchors' eight values),
    /// none synced and none saved: no network bits.
    /// Placed on an avatar it is kept only when those 5 constraints do not lower the avatar's performance rank on PC or on mobile
    /// (<see cref="WorldAnchorFits"/>); the World anchor option adds or removes it.
    /// </para>
    /// </summary>
    public static partial class N4N0Installer
    {
        /// <summary>Local, set by Orbiters - N4N0 over OSC: the anchor is dropped and stays where it is in the world.</summary>
        public const string WorldHold = "N4N0/World/Hold";
        /// <summary>
        /// Local, read by Orbiters - N4N0: point A's or B's (<paramref name="b"/>) proximity at receiver <paramref name="i"/> (0: the
        /// eyes, 1: right, 2: up, 3: forward), <c>N4N0/World/Eyes/A0</c>; the first anchor's (<paramref name="eyes"/> false, receivers
        /// at the head bone turned like the body), <c>N4N0/World/A0</c>. Orbiters - N4N0 tells them apart by these names.
        /// </summary>
        public static string WorldValue(bool b, int i, bool eyes = true) => "N4N0/World/" + (eyes ? WorldEyes : "") + (b ? "B" : "A") + i;
        internal const string WorldEyes = "Eyes/";
        internal const string WorldAnchor = Shown + "/World";
        internal const string WorldRoom = ContactRoom + "/World room", WorldRoomHead = WorldRoom + "/Head", WorldRoomAnchor = WorldRoom + "/Anchor";
        internal const string WorldA = WorldRoomAnchor + "/A", WorldB = WorldRoomAnchor + "/B";
        internal const string WorldTagA = "N4N0WorldA", WorldTagB = "N4N0WorldB";
        // How far a receiver reads (the app drops the anchor again before it gets there): VRChat's contacts read no further than
        // 3 world metres, whatever the radius or the avatar's scale (the SDK's contact simulation, 2026-11-30: a radius of 10,
        // receivers scaled 10 times and an avatar scaled 2 times all read world metres against 3 m; in VRChat too). In N4N0's own
        // units (its eyes 1.6 m up: they scale with the avatar): the receivers' spacing and point B from A, from which the app
        // reads the avatar's size. Senders as small as contacts allow: a proximity reads from the sender's surface.
        internal const float WorldReach = 3f, WorldSpacing = .15f, WorldBaseline = .6f, WorldSenderRadius = .001f;
        internal const float WorldRoomDrop = 2 * RoomDrop;
        internal static readonly Vector3[] WorldReceivers = { Vector3.zero, Vector3.right * WorldSpacing, Vector3.up * WorldSpacing, Vector3.forward * WorldSpacing };
        /// <summary>The constraints the anchor adds (the anchor's one; two for each of the room's two copies).</summary>
        internal const int WorldAnchorConstraints = 5;

        /// <summary>Whether a placed N4N0 has the world anchor.</summary>
        public static bool HasWorldAnchor(Transform n4n0) => n4n0 != null && n4n0.Find(WorldRoomHead) != null && n4n0.Find(WorldB) != null;

        /// <summary>
        /// Adds the anchor and its room once the contact room exists (<see cref="AddContactRoom"/>), recorded with Undo; nothing
        /// when it is there, or when this N4N0 has no contact room (made before screen version 16: it comes whole from My
        /// Avatar's gallery instead). Its animator layer and parameters are in every N4N0 controller since Toolkit 0.5.6 (options
        /// folder Menu 26; both anchors' since Menu 27): without the room they animate nothing. The anchor at the eyes, unless this
        /// N4N0 had the first one (<see cref="WorldAnchorAtTheEyes"/>): its prefab's controller reads that one's names.
        /// </summary>
        public static void AddWorldAnchor(Transform n4n0) => AddWorldAnchor(n4n0, WorldAnchorAtTheEyes(n4n0));

        internal static void AddWorldAnchor(Transform n4n0, bool eyes)
        {
            var shown = n4n0 != null ? n4n0.Find(Shown) : null;
            var from = n4n0 != null ? n4n0.Find(eyes ? Gaze : Head) : null;
            var room = n4n0 != null ? n4n0.Find(ContactRoom) : null;
            if (shown == null || from == null || room == null || n4n0.Find(WorldRoom) != null) return;
            // The anchor: at the eyes (the first one: at the head) until dropped.
            var anchor = n4n0.Find(WorldAnchor);
            if (anchor == null)
            {
                anchor = Child(shown, "World");
                Undo.RegisterCreatedObjectUndo(anchor.gameObject, "N4N0 world anchor");
                var hold = anchor.gameObject.AddComponent<VRCParentConstraint>();
                hold.Sources.Add(new VRCConstraintSource(from, 1, Vector3.zero, Vector3.zero));
                hold.IsActive = true; hold.Locked = true;
            }
            // Its room: the eyes' copy with the receivers, the anchor's copy with the two points, one offset below for both (an
            // offset that turns with the avatar, the same for both: the distances stay the real ones even on a tilted avatar).
            var world = Child(room, "World room");
            Undo.RegisterCreatedObjectUndo(world.gameObject, "N4N0 world anchor");
            var headCopy = WorldCopy(world, "Head", from);
            var anchorCopy = WorldCopy(world, "Anchor", anchor);
            var a = Child(anchorCopy, "A");
            var b = Child(anchorCopy, "B");
            b.localPosition = Vector3.right * WorldBaseline;
            foreach (bool isB in new[] { false, true })
            {
                var sender = (isB ? b : a).gameObject.AddComponent<VRCContactSender>();
                sender.shapeType = ContactBase.ShapeType.Sphere; sender.radius = WorldSenderRadius; LocalOnlySender(sender, true);
                sender.collisionTags.Add(isB ? WorldTagB : WorldTagA);
                for (int i = 0; i < WorldReceivers.Length; i++)
                {
                    var at = Child(headCopy, (isB ? "B" : "A") + i);
                    at.localPosition = WorldReceivers[i];
                    var receiver = at.gameObject.AddComponent<VRCContactReceiver>();
                    receiver.shapeType = ContactBase.ShapeType.Sphere; receiver.radius = WorldReach;
                    receiver.allowSelf = true; receiver.allowOthers = false; receiver.localOnly = true;
                    receiver.receiverType = ContactReceiver.ReceiverType.Proximity; receiver.parameter = WorldValue(isB, i, eyes);
                    receiver.collisionTags.Add(isB ? WorldTagB : WorldTagA);
                }
            }
        }

        // A copy of `source` in the world room: as it is turned, where it is but for the room's drop.
        private static Transform WorldCopy(Transform parent, string name, Transform source)
        {
            var copy = Child(parent, name);
            var place = copy.gameObject.AddComponent<VRCPositionConstraint>();
            place.Sources.Add(new VRCConstraintSource(source, 1, Vector3.zero, Vector3.zero));
            place.PositionOffset = Vector3.down * WorldRoomDrop;
            place.IsActive = true; place.Locked = true;
            var turn = copy.gameObject.AddComponent<VRCRotationConstraint>();
            turn.Sources.Add(new VRCConstraintSource(source, 1, Vector3.zero, Vector3.zero));
            turn.IsActive = true; turn.Locked = true;
            return copy;
        }

        /// <summary>
        /// The World anchor option's choice on a placed N4N0: 1 with the anchor; 0 when its own prefab has one and it was taken
        /// away (a choice, carried to an update); -1 when nothing was chosen: it has no contact room, or its prefab was made before
        /// the anchor (an update from it keeps the new version's anchor; carried as "off", a 1.0.19's update to 1.0.25 lost it in
        /// My Avatar, 2026-12-01).
        /// </summary>
        public static int WorldAnchorChoice(Transform n4n0)
        {
            if (HasWorldAnchor(n4n0)) return 1;
            if (n4n0 == null || n4n0.Find(ContactRoom) == null) return -1;
            var source = PrefabUtility.GetCorrespondingObjectFromSource(n4n0.gameObject);
            return source != null && !HasWorldAnchor(source.transform) ? -1 : 0;
        }

        /// <summary>
        /// Which anchor an N4N0 has or had: its own room's (by its receivers' names), else its prefab's (an anchor taken away and given
        /// back is the one its controller reads); the one at the eyes when neither has any.
        /// </summary>
        public static bool WorldAnchorAtTheEyes(Transform n4n0)
        {
            if (n4n0 == null) return true;
            var source = PrefabUtility.GetCorrespondingObjectFromSource(n4n0.gameObject);
            foreach (var t in new[] { n4n0, source != null ? source.transform : null })
            {
                var room = t != null ? t.Find(WorldRoom) : null;
                var receiver = room != null ? room.GetComponentInChildren<VRCContactReceiver>(true) : null;
                if (receiver != null) return receiver.parameter.StartsWith("N4N0/World/" + WorldEyes, System.StringComparison.Ordinal);
            }
            return true;
        }

        /// <summary>Removes a placed N4N0's world anchor (recorded with Undo): Orbiters - N4N0 then estimates as without it.</summary>
        public static void RemoveWorldAnchor(Transform n4n0)
        {
            foreach (var path in new[] { WorldRoom, WorldAnchor })
            {
                var part = n4n0 != null ? n4n0.Find(path) : null;
                if (part != null) Undo.DestroyObjectImmediate(part.gameObject);
            }
        }

        /// <summary>
        /// Whether the anchor fits <paramref name="avatar"/>: without its <see cref="WorldAnchorConstraints"/> constraints, the
        /// avatar's performance rank (its worst category, VRChat's own ratings) would be no better on PC nor on mobile. VRChat's
        /// constraint depth grew by as much as the count with the anchor (SDK 3.10.6, 2026-11-30), so both lose the same. True
        /// while the SDK has not loaded its levels, or when the avatar has no anchor.
        /// </summary>
        public static bool WorldAnchorFits(GameObject avatar, Transform n4n0)
        {
            if (avatar == null || !HasWorldAnchor(n4n0) || !Budget.AvatarBudget.Ready) return true;
            foreach (bool mobile in new[] { false, true })
            {
                var stats = new AvatarPerformanceStats(mobile);
                AvatarPerformance.CalculatePerformanceStats(avatar.name, avatar, stats, mobile);
                if (!FitsIn(stats, mobile)) return false;
            }
            return true;
        }

        /// <summary>Whether an avatar rated <paramref name="stats"/> keeps its rank without the anchor's constraints.</summary>
        internal static bool FitsIn(AvatarPerformanceStats stats, bool mobile)
        {
            var ratings = new Dictionary<AvatarPerformanceCategory, PerformanceRating>();
            foreach (var category in Budget.RankPlan.Categories()) ratings[category] = stats.GetPerformanceRatingForCategory(category);
            return Fits(ratings,
                Budget.AvatarBudget.Rate(l => l.constraintsCount, System.Math.Max(0, Count(stats.constraintsCount) - WorldAnchorConstraints), mobile),
                Budget.AvatarBudget.Rate(l => l.constraintDepth, System.Math.Max(0, Count(stats.constraintDepth) - WorldAnchorConstraints), mobile));
        }

        /// <summary>
        /// Whether the anchor fits an avatar whose categories are rated <paramref name="ratings"/> with it, and whose two constraint
        /// categories would be rated <paramref name="countWithout"/> and <paramref name="depthWithout"/> without it: its rank (the
        /// worst category) is no better without it.
        /// </summary>
        internal static bool Fits(IReadOnlyDictionary<AvatarPerformanceCategory, PerformanceRating> ratings, PerformanceRating countWithout, PerformanceRating depthWithout)
        {
            var with = PerformanceRating.None;
            var without = PerformanceRating.None;
            foreach (var pair in ratings)
            {
                if (pair.Value == PerformanceRating.None) continue;
                var less = pair.Key == AvatarPerformanceCategory.ConstraintsCount ? countWithout : pair.Key == AvatarPerformanceCategory.ConstraintDepth ? depthWithout : pair.Value;
                if (pair.Value > with) with = pair.Value;
                if (less > without) without = less;
            }
            return without >= with;
        }

        // A stat the SDK keeps as a number or a nullable number, by version.
        private static int Count(object value) => value == null ? 0 : System.Convert.ToInt32(value);

        /// <summary>
        /// The anchor follows the head, or holds where it was when <see cref="WorldHold"/> came on. Both anchors' values: an N4N0
        /// with the first anchor (Toolkit 0.5.6 to 0.5.9) switched to these options keeps it, and its receivers write their names.
        /// </summary>
        private static void WorldAnchorController(AnimatorController controller, List<VRCExpressionParameters.Parameter> parameters)
        {
            controller.AddParameter(WorldHold, AnimatorControllerParameterType.Bool);
            foreach (bool eyes in new[] { true, false })
                foreach (bool isB in new[] { false, true })
                    for (int i = 0; i < WorldReceivers.Length; i++)
                        controller.AddParameter(WorldValue(isB, i, eyes), AnimatorControllerParameterType.Float);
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
            foreach (bool eyes in new[] { true, false })
                foreach (bool isB in new[] { false, true })
                    for (int i = 0; i < WorldReceivers.Length; i++)
                        parameters.Add(Parameter(WorldValue(isB, i, eyes), synced: false, type: VRCExpressionParameters.ValueType.Float));
        }
    }
}
