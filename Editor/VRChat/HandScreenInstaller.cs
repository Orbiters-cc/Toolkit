using System;
using System.Collections.Generic;
using System.Linq;
using Orbiters.Toolkit.Editor.VRChat.Attachments;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using VRC.Dynamics;
using VRC.SDK3.Dynamics.Constraint.Components;
using VRC.SDK3.Dynamics.PhysBone.Components;
using Object = UnityEngine.Object;

namespace Orbiters.Toolkit.Editor.VRChat
{
    /// <summary>
    /// The hand screen: the video the world is playing, on a screen held by a handle on each side. One hand carries it
    /// whole from where it was taken, turned to face its owner; both hands stretch it (each handle sits in its palm and the
    /// screen spans them, 16:9, like pulling a picture bigger on a phone), and let go it stays in the world. Native avatar
    /// components only: the size needs no animator maths, constraints work the corners out from the two handles. Grabbing
    /// is the drawing pen's method (<see cref="HeldPropRig"/>): a PhysBone pickup latched to the hand.
    /// <para>
    /// Everyone sees it where its owner does: the owner's hands are only known to others through their synced pose and 4
    /// synced bools, which reach each of them a little later than the pose, so every client works the screen out again on
    /// its own. It therefore never depends on the wrists' turn (the least exact part of a remote pose, and multiplied by
    /// the screen's width): a handle in a hand follows a frame at the middle of the palm that faces the owner's head and
    /// stands upright as the head does. Held in both hands, each handle sits exactly on its palm; carried in one hand, the
    /// screen keeps where it was taken from that frame. A late guest sees it again where the owner does as soon as it is
    /// held in both hands.
    /// </para>
    /// The prefab is avatar-independent and <see cref="Bind"/> fits it to the avatar it is attached to. It carries its own
    /// shader and no Orbiters script: Toolkit releases ship without .meta files, so its files get other GUIDs in every
    /// project and a gallery copy referring to them would find nothing there.
    /// </summary>
    public static partial class HandScreenInstaller
    {
        public const string MenuPath = "Hand screen";
        public const string PrefabName = "Hand screen.prefab";
        internal const string Enabled = "HandScreen/Enabled", HeldLeft = "HandScreen/HeldLeft", HeldRight = "HandScreen/HeldRight";
        // Both hands hold it, the left hand on the right handle and the right hand on the left one.
        internal const string Crossed = "HandScreen/Crossed", Drop = "HandScreen/Drop";
        internal const string GrabLeftHandle = "HandScreen/GrabLeftHandle", GrabRightHandle = "HandScreen/GrabRightHandle";
        // Which hand is at which handle.
        internal const string LeftAtLeft = "HandScreen/LeftHandAtLeft", RightAtLeft = "HandScreen/RightHandAtLeft";
        internal const string LeftAtRight = "HandScreen/LeftHandAtRight", RightAtRight = "HandScreen/RightHandAtRight";
        internal const string LeftHandle = "Left handle", RightHandle = "Right handle", Frame = "Left handle/Frame", Far = "Left handle/Frame/Far";
        // The owner's head and palms as the prop follows them (Bind ties them to the avatar's bones).
        internal const string Head = "Head", LeftGrip = "Left grip", RightGrip = "Right grip", Carry = "Carry";
        // A handle's constraint sources: its home, a palm's Carry frame with the handle on it (offsets always 0), and the
        // same frames again with the offsets measured where the screen was taken (carried whole in one hand). The animator
        // writes back the last value it set every update (Write Defaults off or not), so a source whose offsets it sets
        // can't keep measured ones: each Carry frame is listed twice.
        internal const int AtHome = 0, InLeftHand = 1, InRightHand = 2, CarriedLeft = 3, CarriedRight = 4, HandleSources = 5;
        internal const float DefaultWidth = .6f, Aspect = 16f / 9;
        private const float Margin = .012f;
        internal static readonly Color Accent = new Color(.1f, .85f, 1f);
        private const string ShaderTemplate = "Packages/orbiters.toolkit/Editor/VRChat/HandScreen.shader.txt";
        // Where the screen's middle waits: until it is bound to an avatar, then in front of its face wherever it looks.
        private static readonly Vector3 DefaultSpawn = new Vector3(0, 1.5f, .5f);
        private static readonly Vector3 FromHead = new Vector3(0, -.06f, .5f);
        // The screen's corners, in the order of the mesh's bones.
        internal static readonly string[] Corners = { Frame + "/Top left turn/Top left", Far + "/Top right turn/Top right", Frame + "/Bottom left turn/Bottom left", Far + "/Bottom right turn/Bottom right" };

        /// <summary>
        /// The names one hand-screen rig uses: its animator parameters, where it is below the controller's root (its clips'
        /// paths), its layers' and files' names, how far around a handle a hand counts. Hand screen's own is
        /// <see cref="ScreenRig"/>; N4N0's hand player builds the same rig under its own names.
        /// </summary>
        internal sealed class Rig
        {
            public string Prefix = "", Layers = "", Assets = "";
            public string Enabled, HeldLeft, HeldRight, Crossed, Drop, GrabLeftHandle, GrabRightHandle, LeftAtLeft, RightAtLeft, LeftAtRight, RightAtRight;
            /// <summary>When set, the animator bool that brings the rig back home before its owner's eyes (a size change).</summary>
            public string Respawn, Holder;
            public string Guest(int side) => (side == 0 ? GrabLeftHandle : GrabRightHandle) + "Guest";
            public float HandRadius = .22f;
            /// <summary>
            /// One hand carries the screen as the hand turns (the palm itself, wrist and all), not by the palm's frame that faces
            /// the head; and two hands never stretch it: the second hand leaves it in the first, which still carries it. N4N0's
            /// hand player: Orbiters - N4N0 lays its video exactly over it, riding the controller, and knows its width only from
            /// its size code (batch 1216, Enzo: "always turned towards the player's head ... as free as the overlay screen").
            /// </summary>
            public bool CarryWithWrist;
        }

        internal static readonly Rig ScreenRig = new Rig
        {
            Enabled = Enabled, HeldLeft = HeldLeft, HeldRight = HeldRight, Crossed = Crossed, Drop = Drop,
            GrabLeftHandle = GrabLeftHandle, GrabRightHandle = GrabRightHandle,
            LeftAtLeft = LeftAtLeft, RightAtLeft = RightAtLeft, LeftAtRight = LeftAtRight, RightAtRight = RightAtRight,
        };

        /// <summary>The hand screens below <paramref name="root"/>, known by their left handle's grab.</summary>
        internal static IEnumerable<Transform> FindAll(GameObject root) => root == null ? Enumerable.Empty<Transform>() :
            root.GetComponentsInChildren<VRCPhysBone>(true).Where(p => p.parameter == GrabLeftHandle).Select(ScreenOf).Where(s => s != null).ToList();

        // The grab is "Left handle/Grab", two levels below the hand screen's root.
        private static Transform ScreenOf(VRCPhysBone grab)
        {
            var root = grab.transform.parent != null ? grab.transform.parent.parent : null;
            return root != null && root.Find(LeftHandle + "/Grab") == grab.transform ? root : null;
        }

        [InitializeOnLoadMethod]
        private static void RegisterAttachHook() => AttachmentHooks.Register((root, avatar) =>
        {
            foreach (var screen in FindAll(root)) Bind(screen, avatar);
        }, root => FindAll(root).Any());

        /// <summary>Creates the hand screen prefab with its controller, menu, parameters, mesh and materials in <paramref name="folder"/>.</summary>
        public static string CreatePrefab(string folder) =>
            HeldPropRig.SavePrefab(folder, PrefabName, "Hand screen", "hand screen", root => Build(root, folder));

        private static void Build(GameObject root, string folder)
        {
            var shader = CopyShader(folder);
            BuildRig(root.transform, folder, ScreenRig, PictureMaterial(folder, shader, "Screen picture", video: true), PictureMaterial(folder, shader, "Screen back", video: false));
            BuildController(root, folder);
            root.transform.Find(Frame).gameObject.SetActive(false);
            foreach (var grab in root.GetComponentsInChildren<VRCPhysBone>(true)) grab.enabled = false;
        }

        /// <summary>
        /// The rig under <paramref name="root"/>: its home before the eyes, the head and palms it follows, the two handles and
        /// the screen spanning them, drawn with <paramref name="picture"/> (its face), the rig's shell and <paramref name="back"/>.
        /// </summary>
        internal static void BuildRig(Transform root, string folder, Rig rig, Material picture, Material back, float? maxWidth = null)
        {
            var home = HeldPropRig.Home(root, DefaultSpawn);
            var leftHome = HeldPropRig.Child(home, "Left home"); leftHome.localPosition = Vector3.left * DefaultWidth / 2;
            var rightHome = HeldPropRig.Child(home, "Right home"); rightHome.localPosition = Vector3.right * DefaultWidth / 2;
            // The head, upright as the avatar stands: what a carried screen faces and what keeps the screen upright.
            var head = HeldPropRig.Child(root, Head); head.localPosition = DefaultSpawn - FromHead;
            var follow = head.gameObject.AddComponent<VRCParentConstraint>();
            follow.Sources.Add(new VRCConstraintSource(null, 1, Vector3.zero, Vector3.zero));
            follow.IsActive = true; follow.Locked = true;
            var grips = new[] { Grip(root, LeftGrip, leftHome, head), Grip(root, RightGrip, rightHome, head) };
            var left = Handle(root, LeftHandle, leftHome, grips, rig.GrabLeftHandle, rig.LeftAtLeft, rig.RightAtLeft, rig.HandRadius, rig.CarryWithWrist);
            var right = Handle(root, RightHandle, rightHome, grips, rig.GrabRightHandle, rig.LeftAtRight, rig.RightAtRight, rig.HandRadius, rig.CarryWithWrist);

            if (rig.Holder != null)
            {
                // A guest has no wrist transform on this avatar. As in HeldPropRig, the base follows the
                // resting prop until grabbed, then freezes. Both handles follow the same moving tip.
                var handles = new[] { left, right };
                for (int side = 0; side < handles.Length; side++)
                {
                    var basis = HeldPropRig.Child(root, GuestBase(side));
                    basis.position = handles[side].position;
                    var anchor = basis.gameObject.AddComponent<VRCParentConstraint>();
                    anchor.Sources.Add(new VRCConstraintSource(handles[side], 1, Vector3.zero, Vector3.zero));
                    anchor.RebakeOffsetsWhenUnfrozen = false;
                    anchor.IsActive = true; anchor.Locked = true;
                    var bone = HeldPropRig.Child(basis, "Grab");
                    var tip = HeldPropRig.Child(bone, "Grip");
                    tip.localPosition = Vector3.up * .02f;
                    var guest = HeldPropRig.GrabChain(bone, .1f, rig.Guest(side), othersGrab: false);
                    var filter = guest.grabFilter;
                    filter.allowSelf = false; filter.allowOthers = true;
                    guest.grabFilter = filter;
                    // Copy only translation. A stretching PhysBone rotates along its chain, not with the wrist.
                    var source = HeldPropRig.Child(basis, "Source");
                    var position = source.gameObject.AddComponent<VRCPositionConstraint>();
                    position.Sources.Add(new VRCConstraintSource(tip, 1, Vector3.zero, Vector3.zero));
                    position.IsActive = true; position.Locked = true;
                    foreach (var handle in handles)
                        handle.GetComponent<VRCParentConstraint>().Sources.Add(new VRCConstraintSource(source, 0, Vector3.zero, Vector3.zero));
                }
            }

            // The frame runs from the left handle towards the right one, upright as the left handle is (turned as a palm's
            // Carry frame, never as a wrist); Far sits on the right handle, so its position in the frame is the screen's
            // width. Held from behind (crossed), it shows its back.
            var frame = HeldPropRig.Child(left, "Frame");
            var aim = frame.gameObject.AddComponent<VRCAimConstraint>();
            aim.Sources.Add(new VRCConstraintSource(right, 1, Vector3.zero, Vector3.zero));
            aim.AimAxis = Vector3.right; aim.UpAxis = Vector3.up;
            aim.WorldUp = VRCConstraintBase.WorldUpType.ObjectRotationUp; aim.WorldUpTransform = left; aim.WorldUpVector = Vector3.up;
            aim.IsActive = true; aim.Locked = true;
            var far = HeldPropRig.Child(frame, "Far"); far.localPosition = Vector3.right * DefaultWidth;
            var reach = far.gameObject.AddComponent<VRCPositionConstraint>();
            reach.Sources.Add(new VRCConstraintSource(right, 1, Vector3.zero, Vector3.zero));
            reach.IsActive = true; reach.Locked = true;
            // Each corner copies the width, turned a quarter up or down and scaled to half the 16:9 height.
            var corners = new[] { Corner(frame, far, "Top left", true), Corner(far, far, "Top right", true), Corner(frame, far, "Bottom left", false), Corner(far, far, "Bottom right", false) };

            var shell = HeldPropRig.Material(folder, rig.Assets + "Screen shell", new Color(.055f, .07f, .09f), "VRChat/Mobile/Toon Standard");
            var accent = HeldPropRig.Material(folder, rig.Assets + "Screen accent", Accent, "VRChat/Mobile/Toon Standard");
            // The handles keep their size; the bars show where to grab.
            HeldPropRig.Primitive(frame, "Left bar", PrimitiveType.Capsule, new Vector3(.016f, .06f, .016f), Vector3.left * .024f, accent);
            HeldPropRig.Primitive(far, "Right bar", PrimitiveType.Capsule, new Vector3(.016f, .06f, .016f), Vector3.right * .024f, accent);
            var screen = HeldPropRig.Child(frame, "Screen").gameObject.AddComponent<SkinnedMeshRenderer>();
            screen.sharedMesh = ScreenMesh(folder, rig.Assets, screen.transform, corners);
            screen.bones = corners; screen.rootBone = frame; screen.quality = SkinQuality.Bone1;
            screen.sharedMaterials = new[] { picture, shell, back };
            // The skinned mesh follows the left handle's Frame, even while frozen in the world.
            // Fixed sizes grow along +X from that handle. Keep room for the bezel and for
            // small constraint errors. Only the standalone two-hand screen stretches freely.
            const float padding = Margin + .018f;
            screen.localBounds = maxWidth is float width
                ? new Bounds(Vector3.right * (width * .5f),
                    new Vector3(width, width / Aspect, 0) + Vector3.one * (2 * padding))
                : new Bounds(Vector3.zero, Vector3.one * 8);
            screen.shadowCastingMode = ShadowCastingMode.Off; screen.receiveShadows = false;
        }

        /// <summary>
        /// The middle of a palm (Bind ties it to the hand bone). Its Carry child stays there facing the head, upright as the
        /// head is: what a handle in that hand follows, whatever way the wrist turns.
        /// </summary>
        private static Transform Grip(Transform root, string name, Transform waits, Transform head)
        {
            var grip = HeldPropRig.Child(root, name); grip.position = waits.position;
            var follow = grip.gameObject.AddComponent<VRCParentConstraint>();
            follow.Sources.Add(new VRCConstraintSource(null, 1, Vector3.zero, Vector3.zero));
            follow.IsActive = true; follow.Locked = true;
            var carry = HeldPropRig.Child(grip, Carry);
            var face = carry.gameObject.AddComponent<VRCAimConstraint>();
            face.Sources.Add(new VRCConstraintSource(head, 1, Vector3.zero, Vector3.zero));
            face.AimAxis = Vector3.back; face.UpAxis = Vector3.up;
            face.WorldUp = VRCConstraintBase.WorldUpType.ObjectRotationUp; face.WorldUpTransform = head; face.WorldUpVector = Vector3.up;
            face.IsActive = true; face.Locked = true;
            return grip;
        }

        // A handle follows its home or a palm's Carry frame (its sources: AtHome, InLeftHand… CarriedRight). Unfreezing
        // measures each source's offset where the handle is: the carried ones keep it, so a screen carried in one hand stays
        // where it was taken; the animator sets the others back to 0, so a handle in a hand sits on its palm. Its short
        // PhysBone chain only reports the grab; nothing follows it. <paramref name="withWrist"/>: the carried sources are the
        // palms themselves, so a screen carried in one hand turns with it (<see cref="Rig.CarryWithWrist"/>).
        internal static string GuestBase(int side) => side == 0 ? "Left guest" : "Right guest";

        private static Transform Handle(Transform root, string name, Transform home, Transform[] grips, string grab, string leftAt, string rightAt, float handRadius, bool withWrist = false)
        {
            var handle = HeldPropRig.Child(root, name); handle.position = home.position;
            var follow = handle.gameObject.AddComponent<VRCParentConstraint>();
            follow.Sources.Add(new VRCConstraintSource(home, 1, Vector3.zero, Vector3.zero));
            follow.Sources.Add(new VRCConstraintSource(grips[0].Find(Carry), 0, Vector3.zero, Vector3.zero));
            follow.Sources.Add(new VRCConstraintSource(grips[1].Find(Carry), 0, Vector3.zero, Vector3.zero));
            follow.Sources.Add(new VRCConstraintSource(withWrist ? grips[0] : grips[0].Find(Carry), 0, Vector3.zero, Vector3.zero));
            follow.Sources.Add(new VRCConstraintSource(withWrist ? grips[1] : grips[1].Find(Carry), 0, Vector3.zero, Vector3.zero));
            follow.IsActive = true; follow.Locked = true; follow.RebakeOffsetsWhenUnfrozen = true;
            var bone = HeldPropRig.Child(handle, "Grab");
            HeldPropRig.Child(bone, "Grip").localPosition = Vector3.up * .02f;
            HeldPropRig.GrabChain(bone, .1f, grab, othersGrab: false);
            // Generous, so a grab at the edge of the PhysBone's reach still knows its hand.
            HeldPropRig.HandContact(handle, "Left hand", leftAt, true, handRadius, localOnly: true);
            HeldPropRig.HandContact(handle, "Right hand", rightAt, false, handRadius, localOnly: true);
            return handle;
        }

        private static Transform Corner(Transform parent, Transform far, string name, bool top)
        {
            var turn = HeldPropRig.Child(parent, name + " turn");
            turn.localRotation = Quaternion.Euler(0, 0, top ? 90 : -90); turn.localScale = Vector3.one * (.5f / Aspect);
            var corner = HeldPropRig.Child(turn, name); corner.localPosition = far.localPosition;
            var copy = corner.gameObject.AddComponent<VRCPositionConstraint>();
            copy.Sources.Add(new VRCConstraintSource(far, 1, Vector3.zero, Vector3.zero));
            copy.SolveInLocalSpace = true; copy.IsActive = true; copy.Locked = true;
            return corner;
        }

        /// <summary>
        /// The picture, the dark bezel behind it and the idle back, each vertex held by one corner: the bezel and the gaps
        /// between the layers keep their size in metres whatever the screen's.
        /// </summary>
        private static Mesh ScreenMesh(string folder, string assets, Transform renderer, Transform[] corners)
        {
            float w = DefaultWidth, h = DefaultWidth / Aspect / 2, m = Margin;
            var vertices = new List<Vector3>(); var uv = new List<Vector2>(); var normals = new List<Vector3>(); var weights = new List<BoneWeight>();
            void Layer(float grow, float z, bool backFacing)
            {
                for (int i = 0; i < 4; i++)
                {
                    vertices.Add(new Vector3(i % 2 == 0 ? -grow : w + grow, i < 2 ? h + grow : -h - grow, z));
                    // Seen from behind, the back's left is the screen's right: its picture is not mirrored.
                    uv.Add(new Vector2((i % 2 == 0) != backFacing ? 0 : 1, i < 2 ? 1 : 0));
                    normals.Add(backFacing ? Vector3.forward : Vector3.back);
                    weights.Add(new BoneWeight { boneIndex0 = i, weight0 = 1 });
                }
            }
            Layer(0, 0, false); Layer(m, .002f, false); Layer(m, .004f, true);
            var mesh = new Mesh { name = assets.Length > 0 ? assets.Trim() : "Hand screen" };
            mesh.SetVertices(vertices); mesh.SetUVs(0, uv); mesh.SetNormals(normals);
            mesh.subMeshCount = 3;
            // Facing the owner (-Z): top left, top right, bottom right, then the other half; the back the other way round.
            mesh.SetTriangles(new[] { 0, 1, 3, 0, 3, 2 }, 0);
            mesh.SetTriangles(new[] { 4, 5, 7, 4, 7, 6 }, 1);
            mesh.SetTriangles(new[] { 8, 11, 9, 8, 10, 11 }, 2);
            mesh.boneWeights = weights.ToArray();
            mesh.bindposes = corners.Select(c => c.worldToLocalMatrix * renderer.localToWorldMatrix).ToArray();
            mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh, folder + "/" + assets + "Screen mesh.asset");
            return mesh;
        }

        // The shader goes into the prop's folder, so the published package holds it.
        private static Shader CopyShader(string folder) => HeldPropRig.CopyShader(ShaderTemplate, folder + "/Hand screen.shader");

        private static Material PictureMaterial(string folder, Shader shader, string name, bool video)
        {
            var material = new Material(shader) { name = name };
            material.SetFloat("_Aspect", Aspect); material.SetColor("_Accent", Accent); material.SetFloat("_Video", video ? 1 : 0);
            AssetDatabase.CreateAsset(material, folder + "/" + name + ".mat");
            return material;
        }

        /// <summary>
        /// Fits a placed hand screen to <paramref name="avatar"/>: it waits in front of the face (following the head while
        /// it is off), its grips sit in the middle of each palm and its head on the head bone. Recorded with Undo; binding
        /// again (another avatar, a moved armature) replaces the earlier fit.
        /// </summary>
        public static void Bind(Transform screen, Transform avatar)
        {
            if (screen == null) throw new ArgumentNullException(nameof(screen));
            var animator = HeldPropRig.Humanoid(avatar, "hand screen");
            var home = screen.Find(HeldPropRig.Spawn);
            var head = screen.Find(Head);
            var grips = new[] { screen.Find(LeftGrip), screen.Find(RightGrip) };
            var handles = new[] { screen.Find(LeftHandle), screen.Find(RightHandle) };
            var follows = handles.Select(h => h != null ? h.GetComponent<VRCParentConstraint>() : null).ToArray();
            if (home == null || head == null || grips.Any(g => g == null || g.Find(Carry) == null) ||
                follows.Any(f => f == null || f.Sources.Count < HandleSources))
                throw new InvalidOperationException("This hand screen was modified or made by an older Orbiters Toolkit: add it again.");
            Undo.RecordObjects(new Object[] { home, head, grips[0], grips[1], handles[0], handles[1] }, "Fit hand screen");
            HeldPropRig.FollowHead(home, animator, avatar, FromHead, "hand screen");
            HeldPropRig.FollowHead(head, animator, avatar, Vector3.zero, "hand screen");
            for (int i = 0; i < 2; i++)
            {
                HeldPropRig.FollowPalm(grips[i], animator, avatar, i == 0, "hand screen");
                var waits = follows[i].Sources[AtHome].SourceTransform;
                handles[i].SetPositionAndRotation(waits.position, waits.rotation);
            }
        }
    }
}
