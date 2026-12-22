using System.Linq;
using UnityEngine;
using VRC.Dynamics;
using VRC.SDK3.Dynamics.Contact.Components;
using static Orbiters.Toolkit.Editor.VRChat.HeldPropRig;

namespace Orbiters.Toolkit.Editor.VRChat
{
    /// <summary>
    /// N4N0's "hit by a prop" receiver (Orbiters contracts, Docs/avatar-gun.md): whoever wears N4N0 can be reached by another
    /// player's prop whose shot carries a contact sender tagged <see cref="PropHitTag"/>. A capsule around the whole body,
    /// local only, touched by other players' senders and never by its own avatar's; while one touches it, it raises
    /// <see cref="PropHit"/> on its owner's client, which Orbiters - N4N0 reads over OSC and reports. It costs no synced bit
    /// and nothing in the performance rank. A prop may carry the same receiver for avatars without N4N0 (declared
    /// <c>keepOne</c> in its item settings): an upload then keeps one of them.
    /// </summary>
    public static partial class N4N0Installer
    {
        // The contract's names, as Orbiters - N4N0 reads and the props' senders write them.
        /// <summary>Local, raised while another player's prop sender touches the receiver.</summary>
        public const string PropHit = "AvatarGun/Hit";
        /// <summary>The contact tag of the props' senders and of the receiver.</summary>
        public const string PropHitTag = "OrbitersAvatarGun";
        /// <summary>The receiver's object, below N4N0's root.</summary>
        public const string PropHitReceiverName = "Prop hit receiver";
        // For an avatar whose eyes are ReferenceEyes up: VRChat's player capsule (about 0.2 m wide and as tall as the avatar)
        // inside it with room to spare, so a ray's end on that capsule lies in it.
        internal const float PropHitRadius = .45f, PropHitHeight = 2.3f, PropHitMiddle = .95f;

        /// <summary>Adds the receiver below <paramref name="root"/>, sized for an avatar of reference size.</summary>
        public static VRCContactReceiver AddPropHitReceiver(Transform root)
        {
            var at = Child(root, PropHitReceiverName);
            at.localPosition = Vector3.up * PropHitMiddle;
            var receiver = at.gameObject.AddComponent<VRCContactReceiver>();
            receiver.shapeType = ContactBase.ShapeType.Capsule;
            receiver.radius = PropHitRadius; receiver.height = PropHitHeight;
            receiver.localOnly = true; receiver.allowSelf = false; receiver.allowOthers = true;
            receiver.receiverType = ContactReceiver.ReceiverType.Constant;
            receiver.parameter = PropHit;
            receiver.collisionTags.Add(PropHitTag);
            return receiver;
        }

        /// <summary>The receiver right below <paramref name="root"/>, known by its parameter and tag; null without one.</summary>
        internal static VRCContactReceiver PropHitReceiver(Transform root) => root == null ? null :
            root.GetComponentsInChildren<VRCContactReceiver>(true).FirstOrDefault(r => r.transform.parent == root && r.parameter == PropHit && r.collisionTags.Contains(PropHitTag));

        // Upright around the body from the feet up, as large as its eye height says.
        private static void FitPropHitReceiver(Transform n4n0, Transform avatar) =>
            FitToBody(PropHitReceiver(n4n0), Vector3.up * PropHitMiddle, PropHitRadius, PropHitHeight, avatar);
    }
}
