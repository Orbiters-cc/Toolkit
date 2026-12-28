using System;
using System.Collections.Generic;
using System.Linq;
using Orbiters.Toolkit.Editor.VRChat.Attachments;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using VRC.Dynamics;
using VRC.SDK3.Avatars.Components;
using VRC.SDK3.Dynamics.Constraint.Components;
using VRC.SDK3.Dynamics.Contact.Components;
using VRC.SDK3.Dynamics.PhysBone.Components;
using static Orbiters.Toolkit.Editor.VRChat.HeldPropRig;
using Object = UnityEngine.Object;

namespace Orbiters.Toolkit.Editor.VRChat
{
    /// <summary>What N4N0 is doing (<see cref="N4N0Installer.State"/>); any other value shows as <see cref="Idle"/>.</summary>
    public enum N4N0State { Idle, Listening, Thinking, Talking, Sleeping, Happy, Annoyed, Surprised }

    /// <summary>
    /// N4N0, the Orbiters companion (Orbiters contracts, Docs/n4n0.md): a black sphere with a white face (N4N0Installer.Model) that floats beside its
    /// owner's head, carried by their hips, lazily and with a spring (a PhysBone chain anyone can grab and let spring back), and the text panel it
    /// projects in front of its owner, which everyone around reads. Orbiters - N4N0 drives it over OSC through global
    /// parameters: what N4N0 is doing (<see cref="State"/>: its expression, the projector beam) and the panel's text,
    /// a block of cells at a time (KillFrenzy Avatar Text's protocol under N4N0's names). Its owner talks to it by holding the
    /// menu's Talk button or touching it. The panel sits low and to N4N0's side of its owner's view and never in front of
    /// their face; seen from further away it grows away from the face. Native avatar components only, its two shaders and
    /// glyph atlas copied into its folder and no Orbiters script: <see cref="Bind"/> ties it to the avatar's head and eyes.
    /// Quest and other phones show a mobile N4N0 instead (<see cref="Mobile"/>), which their builds keep.
    /// </summary>
    public static partial class N4N0Installer
    {
        public const string MenuPath = "N4N0";
        public const string PrefabName = "N4N0.prefab";
        // The contract's avatar parameters: global, so they keep these names in the avatar.
        public const string Visible = "N4N0/Visible", State = "N4N0/State", Talk = "N4N0/Talk", Touch = "N4N0/Touch";
        public const string TextVisible = "N4N0/Text/Visible", TextPointer = "N4N0/Text/Pointer", TextSyncPrefix = "N4N0/Text/Sync";
        public const int Columns = 32, Rows = 4, Cells = Columns * Rows, DefaultTextSync = 8;
        /// <summary><see cref="TextPointer"/>: write nothing; clear every cell.</summary>
        public const int PointerNone = 0, PointerClear = 255;
        /// <summary>The numbers of text sync values N4N0 may have.</summary>
        public static readonly IReadOnlyList<int> TextSyncCounts = new[] { 4, 8, 16 };

        internal const string Shown = "Shown", Head = Shown + "/Head", StayFrame = Head + "/Stay", Tether = StayFrame + "/Tether", Ball = Tether + "/1/2/Ball";
        // Where N4N0 hangs follows the hips, not the head: its owner can lie down, lean or nod and look at it.
        internal const string HipsFrame = Shown + "/Hips", HipsAnchor = HipsFrame + "/Anchor";
        internal const string Hop = Ball + "/Hop", Body = Hop + "/Body", Emitter = Hop + "/Emitter", Toucher = Ball + "/Touch", Panel = Head + "/Panel";
        internal static readonly Color Colour = new Color(0, 218 / 255f, 109 / 255f);

        // The layout is for an avatar whose eyes are 1.6 m up; Bind scales it with the avatar's eye height.
        internal const float ReferenceEyes = HeldPropRig.ReferenceEyes;
        // N4N0's radius; each of the tether's two links (N4N0 rests on its tip, above its root: longer links let it lag further).
        internal const float Radius = .045f, Link = .07f, TouchRadius = .07f;
        // A cell of the panel (a glyph twice as tall as wide), the plate's margin around the text and the glow past it
        // (the text shader's Margin).
        internal const float CellWidth = .009f, CellHeight = .018f, PlatePad = .006f, PlateGlow = .004f;
        internal const float PageWidth = Columns * CellWidth + 2 * PlatePad, PageHeight = Rows * CellHeight + 2 * PlatePad;
        // From the eyes (right, up, forward, turned with the avatar): N4N0 floats beside the head, a little before the
        // ear, out of the way between the face and the people around; the panel's corner nearest the face is low and to
        // the right of its owner's view, out of its middle, and below the face as people in front see it.
        internal static readonly Vector3 N4N0FromEyes = new Vector3(.26f, .02f, .12f), PanelFromEyes = new Vector3(.06f, -.18f, .5f);
        // Until Bind: the head bone 1.51 m up, the eyes 9 cm above it and 7 cm before it.
        private static readonly Vector3 DefaultHips = new Vector3(0, .95f, 0), DefaultHead = new Vector3(0, 1.51f, 0), DefaultEyes = EyesFromHead;

        private const string TextShaderTemplate = "Packages/orbiters.toolkit/Editor/VRChat/N4N0Text.shader.txt";
        // Drawn by the contracts' Tools~/N4N0TextAtlas from the glyph table: 2048 × 4096, 16 × 16 tiles of 128 × 256.
        private const string AtlasTemplate = "Packages/orbiters.toolkit/Editor/VRChat/N4N0Text.png.bytes";

        /// <summary><see cref="TextSyncPrefix"/> and <paramref name="index"/>: "N4N0/Text/Sync3".</summary>
        public static string TextSync(int index) => TextSyncPrefix + index;

        /// <summary>
        /// The N4N0s below <paramref name="root"/>, known by a part of theirs: the floating N4N0's touch contact, or, in the build of
        /// one without the drone (<see cref="Drone"/>), its hand player or its capture kit.
        /// </summary>
        internal static IEnumerable<Transform> FindAll(GameObject root) => root == null ? Enumerable.Empty<Transform>() :
            root.GetComponentsInChildren<Transform>(true).Where(t => t.Find(Shown) != null && (Touched(t) || HasPlayer(t) || HasCapture(t))).ToList();

        private static bool Touched(Transform n4n0)
        {
            var touch = n4n0.Find(Toucher);
            return touch != null && touch.TryGetComponent(out VRCContactReceiver receiver) && receiver.parameter == Touch;
        }

        [InitializeOnLoadMethod]
        private static void RegisterAttachHook() => AttachmentHooks.Register((root, avatar) =>
        {
            foreach (var n4n0 in FindAll(root))
            {
                Bind(n4n0, avatar);
                // The world anchor stays only when it does not lower the avatar's performance rank (its option adds it back).
                if (!WorldAnchorFits(avatar.gameObject, n4n0)) RemoveWorldAnchor(n4n0);
            }
        }, root => FindAll(root).Any());

        /// <summary>
        /// Creates the N4N0 prefab with its controller, menu, parameters, shaders, glyph atlas, meshes and materials in
        /// <paramref name="folder"/>; <paramref name="textSync"/> (4, 8 or 16) is its number of text sync values: more
        /// fill the panel sooner and cost more of the avatar's synced bits (<see cref="Bits"/>);
        /// <paramref name="thumbnailBytes"/> (72 or 128, 128 with 8 text sync values or more) the size of each thumbnail
        /// its screen keeps; <paramref name="drone"/> whether its drone is on from the start (<see cref="Drone"/>: off, a choice of
        /// whoever wears it).
        /// </summary>
        public static string CreatePrefab(string folder, int textSync = DefaultTextSync, int thumbnailBytes = DefaultThumbnailBytes, bool drone = false)
        {
            if (!HeldPropRig.SendersCanBeLocalOnly)
                throw new InvalidOperationException("N4N0 needs VRChat SDK 3.7.6 or newer (its contact senders are local only): update the VRChat SDK packages of this project.");
            if (!TextSyncCounts.Contains(textSync)) throw new ArgumentOutOfRangeException(nameof(textSync), "N4N0 has 4, 8 or 16 text sync values.");
            if (!OfferedThumbnailBytes.Contains(thumbnailBytes) || !ScreenFits(textSync, thumbnailBytes))
                throw new ArgumentOutOfRangeException(nameof(thumbnailBytes), "N4N0's thumbnails are 72 or 128 bytes, 128 with 8 text sync values or more.");
            string path = SavePrefab(folder, PrefabName, "N4N0", "N4N0", root => Build(root, folder, textSync, thumbnailBytes, drone));
            // Its files are made, not edited: Ctrl+Z after making them would empty its controllers (ForgetUndo).
            ForgetUndo(folder);
            return path;
        }

        private static void Build(GameObject root, string folder, int textSync, int thumbnailBytes, bool drone)
        {
            // Everything N4N0 has. N4N0/Visible turns off the bot alone (its Stay frame below: N4N0 on its tether) and its
            // beams; the menu's screen, contacts and place stay (N4N0Installer.Controller, BotLayer).
            var shown = Child(root.transform, Shown);
            // On the head bone, turned like the avatar (sources set by Bind), and as large as the avatar's eyes are high.
            var head = Child(shown, "Head");
            head.localPosition = DefaultHead;
            var follow = head.gameObject.AddComponent<VRCPositionConstraint>();
            follow.Sources.Add(new VRCConstraintSource(null, 1, Vector3.zero, Vector3.zero));
            follow.IsActive = true; follow.Locked = true;
            var level = head.gameObject.AddComponent<VRCRotationConstraint>();
            level.Sources.Add(new VRCConstraintSource(null, 1, Vector3.zero, Vector3.zero));
            level.IsActive = true; level.Locked = true;

            // Where N4N0 hangs: beside the head as the avatar stands, carried by the hips (turned like the avatar, so it stays
            // upright and beside its owner whether they stand, sit or lie down), or where it is in the world while it stays
            // there (N4N0 › Light › Stay there freezes it). Bind puts the anchor where the head is at rest.
            var hips = Child(shown, "Hips");
            hips.localPosition = DefaultHips;
            var carry = hips.gameObject.AddComponent<VRCPositionConstraint>();
            carry.Sources.Add(new VRCConstraintSource(null, 1, Vector3.zero, Vector3.zero));
            carry.IsActive = true; carry.Locked = true;
            var turn = hips.gameObject.AddComponent<VRCRotationConstraint>();
            turn.Sources.Add(new VRCConstraintSource(null, 1, Vector3.zero, Vector3.zero));
            turn.IsActive = true; turn.Locked = true;
            var rest = Child(hips, "Anchor");
            rest.localPosition = DefaultHead - DefaultHips;
            var stay = Child(head, "Stay");
            var anchor = stay.gameObject.AddComponent<VRCParentConstraint>();
            anchor.Sources.Add(new VRCConstraintSource(rest, 1, Vector3.zero, Vector3.zero));
            anchor.IsActive = true; anchor.Locked = true;
            // The tether's root stays with it; its two links and N4N0 on their tip lag behind and drift back lazily
            // (a weak pull and a soft spring: it barely overshoots).
            var tether = Child(stay, "Tether");
            var link = Child(tether, "1"); link.localPosition = Vector3.up * Link;
            var tip = Child(link, "2"); tip.localPosition = Vector3.up * Link;
            var ball = Child(tip, "Ball");
            var hop = Child(ball, "Hop");
            // Upright and turned like the avatar, however the swinging tether tilts its tip: N4N0 never nods as its owner
            // walks.
            var upright = hop.gameObject.AddComponent<VRCRotationConstraint>();
            upright.Sources.Add(new VRCConstraintSource(stay, 1, Vector3.zero, Vector3.zero));
            upright.IsActive = true; upright.Locked = true;
            var emitter = Child(hop, "Emitter");
            var panel = Child(head, "Panel");
            Layout(tether, panel, DefaultEyes);

            var phys = tether.gameObject.AddComponent<VRCPhysBone>();
            phys.rootTransform = tether; phys.integrationType = VRCPhysBoneBase.IntegrationType.Simplified;
            phys.pull = .05f; phys.spring = .35f; phys.gravity = 0; phys.gravityFalloff = 0;
            phys.immobileType = VRCPhysBoneBase.ImmobileType.AllMotion; phys.immobile = .05f;
            // Only the tip, where N4N0 is, can be grabbed; pulled, the tether stretches and springs back.
            phys.radius = Radius; phys.radiusCurve = AnimationCurve.Constant(0, .49f, 0);
            phys.radiusCurve.AddKey(new Keyframe(.5f, 1)); phys.radiusCurve.AddKey(new Keyframe(1, 1));
            phys.allowCollision = VRCPhysBoneBase.AdvancedBool.False;
            phys.allowGrabbing = VRCPhysBoneBase.AdvancedBool.True; phys.allowPosing = VRCPhysBoneBase.AdvancedBool.False;
            phys.grabMovement = .7f; phys.snapToHand = false; phys.maxStretch = 1.5f; phys.resetWhenDisabled = true;
            // What N4N0 holds is no part of the chain.
            phys.ignoreTransforms = new List<Transform> { ball };

            TouchReceiver(Child(ball, "Touch"));

            // N4N0's model (N4N0Installer.Model), the same on phones; the animator turns it ahead, or to its owner on their
            // own client, and sets its expressions.
            var model = ModelMesh(folder);
            var material = ModelMaterial(folder);
            var body = Child(hop, "Body");
            AddModel(body, model, material);

            // Desktop mode's pointer (the screen's eye and gaze receivers find it): the owner's eyes and a point on their
            // line of sight, held to the head bone (sources set by Bind), two local contacts that cost nothing in VRChat's
            // performance rank, and the dot that shows where they look.
            var gaze = Child(head, "Gaze");
            gaze.localPosition = DefaultEyes;
            var sight = gaze.gameObject.AddComponent<VRCParentConstraint>();
            sight.Sources.Add(new VRCConstraintSource(null, 1, Vector3.zero, Vector3.zero));
            sight.IsActive = true; sight.Locked = true;
            var point = Child(gaze, "Point");
            point.localPosition = Vector3.forward * GazeDistance;
            var dot = Child(point, "Dot");
            dot.localScale = Vector3.one * GazeDotRadius;
            dot.gameObject.AddComponent<MeshFilter>().sharedMesh = N4N0Mesh(folder);
            var dotRenderer = dot.gameObject.AddComponent<MeshRenderer>();
            // A plain dot, not N4N0's face.
            dotRenderer.sharedMaterial = PointerMaterial(folder, false);
            Quiet(dotRenderer);
            dot.gameObject.SetActive(false);

            // The panel and its beam are one skinned mesh: the plate and the beam's far end on the panel, its near end on
            // N4N0, wherever the tether takes it.
            var textShader = CopyShader(TextShaderTemplate, folder + "/N4N0 text.shader");
            var screen = panel.gameObject.AddComponent<SkinnedMeshRenderer>();
            screen.sharedMesh = PanelMesh(folder, panel, emitter);
            screen.bones = new[] { panel, emitter }; screen.rootBone = panel; screen.quality = SkinQuality.Bone1;
            screen.sharedMaterials = new[] { TextMaterial(folder, textShader, "N4N0 text", Atlas(folder), false), TextMaterial(folder, textShader, "N4N0 beam", null, true) };
            // The plate grown twice for far viewers, the beam and N4N0 on its tether, wherever they sway.
            screen.localBounds = new Bounds(new Vector3(.15f, 0, -.1f), Vector3.one * 1.4f);
            Quiet(screen);

            BuildController(root, folder, textSync, thumbnailBytes: thumbnailBytes, drone: drone);
            // Its files in N4N0's folder, which a gallery package carries.
            AddScreen(root.transform, folder, thumbnailBytes);
            panel.gameObject.SetActive(false);
            // The hand player (N4N0Installer.Player), after the controller made N4N0's icon it shows.
            AddPlayer(root.transform, folder);
            PlaceDesigns(root.transform, Designs.Where(d => d.Id == DefaultDesign).ToList(), folder, undo: false);
            // Quest's N4N0, which mobile builds keep instead (N4N0Installer.Mobile).
            AddMobile(root.transform, folder, model, material);
            // The capture kit and camera rig Orbiters - N4N0 records with (N4N0Installer.Capture).
            AddCapture(root.transform, folder);
            // The screen mirror's camera (N4N0Installer.Mirror).
            AddMirror(root.transform, folder);
            AddParts(root.transform, folder);
            // The "hit by a prop" receiver (N4N0Installer.PropHit): whoever wears N4N0 can be reached by another player's prop.
            // Around the body, not the bot, and kept in both platforms' builds.
            AddPropHitReceiver(root.transform);
            SetDroneObjects(root.transform, drone);
        }

        /// <summary>
        /// Places the tether (so N4N0 rests on its tip) and the panel from where the eyes are in the head object's space.
        /// The panel faces ahead, upright: a plain rectangle for its owner looking ahead (its rows level, slightly
        /// foreshortened when looked at) and for the people in front.
        /// </summary>
        private static void Layout(Transform tether, Transform panel, Vector3 eyes)
        {
            tether.localPosition = eyes + N4N0FromEyes - Vector3.up * 2 * Link;
            panel.localPosition = eyes + PanelFromEyes;
            panel.localRotation = Quaternion.identity;
        }

        /// <summary>
        /// The frame N4N0 hangs from (<see cref="HipsFrame"/>): on the hips bone, turned like the avatar, as large as the head
        /// object, its anchor where the head object is at rest, which Stay follows. An N4N0 from before it keeps hanging
        /// from the head.
        /// </summary>
        private static void BindHips(Transform n4n0, Transform avatar, Animator animator, Transform head, float size)
        {
            var hips = n4n0.Find(HipsFrame);
            var rest = n4n0.Find(HipsAnchor);
            var bone = animator.GetBoneTransform(HumanBodyBones.Hips);
            var carry = hips != null ? hips.GetComponent<VRCPositionConstraint>() : null;
            var turn = hips != null ? hips.GetComponent<VRCRotationConstraint>() : null;
            if (rest == null || bone == null || carry == null || turn == null || carry.Sources.Count < 1 || turn.Sources.Count < 1) return;
            Undo.RecordObjects(new Object[] { hips, rest, carry, turn }, "Fit N4N0");
            hips.SetPositionAndRotation(bone.position, avatar.rotation);
            float parent = hips.parent != null ? Mathf.Abs(hips.parent.lossyScale.x) : 1;
            hips.localScale = Vector3.one * (size / Mathf.Max(parent, 1e-4f));
            rest.SetPositionAndRotation(head.position, head.rotation);
            carry.Sources[0] = new VRCConstraintSource(bone, 1, Vector3.zero, Vector3.zero);
            turn.Sources[0] = new VRCConstraintSource(avatar, 1, Vector3.zero, Vector3.zero);
            EditorUtility.SetDirty(carry); EditorUtility.SetDirty(turn);
        }

        /// <summary>
        /// Fits a placed N4N0 to <paramref name="avatar"/>: it follows the head bone, turned like the avatar, sized by how
        /// high the avatar's eyes are, N4N0 beside the eyes and the panel below them. Recorded with Undo; binding again
        /// (another avatar, a moved armature) replaces the earlier fit.
        /// </summary>
        public static void Bind(Transform n4n0, Transform avatar)
        {
            if (n4n0 == null) throw new ArgumentNullException(nameof(n4n0));
            var animator = Humanoid(avatar, "N4N0");
            var head = n4n0.Find(Head);
            var tether = n4n0.Find(Tether);
            var panel = n4n0.Find(Panel);
            var gaze = n4n0.Find(Gaze);
            var follow = head != null ? head.GetComponent<VRCPositionConstraint>() : null;
            var level = head != null ? head.GetComponent<VRCRotationConstraint>() : null;
            var sight = gaze != null ? gaze.GetComponent<VRCParentConstraint>() : null;
            if (follow == null || level == null || follow.Sources.Count < 1 || level.Sources.Count < 1 || tether == null || panel == null ||
                sight == null || sight.Sources.Count < 1)
                throw new InvalidOperationException("This N4N0 was modified: add it again.");
            var bone = animator.GetBoneTransform(HumanBodyBones.Head) ?? animator.GetBoneTransform(HumanBodyBones.Neck) ?? animator.GetBoneTransform(HumanBodyBones.Hips);
            var eyes = Eyes(avatar, bone);
            float size = BodySize(avatar, eyes);
            Undo.RecordObjects(new Object[] { head, follow, level, tether, panel, gaze, sight }, "Fit N4N0");
            head.SetPositionAndRotation(bone.position, avatar.rotation);
            float parent = head.parent != null ? Mathf.Abs(head.parent.lossyScale.x) : 1;
            head.localScale = Vector3.one * (size / Mathf.Max(parent, 1e-4f));
            follow.Sources[0] = new VRCConstraintSource(bone, 1, Vector3.zero, Vector3.zero);
            level.Sources[0] = new VRCConstraintSource(avatar, 1, Vector3.zero, Vector3.zero);
            Layout(tether, panel, head.InverseTransformPoint(eyes));
            BindHips(n4n0, avatar, animator, head, size);
            // The eyes and the gaze point before them turn with the head bone (in desktop mode, with where its owner
            // looks), looking ahead at rest. Offsets are in the head bone's axes, unscaled.
            gaze.SetPositionAndRotation(eyes, avatar.rotation);
            var turn = Quaternion.Inverse(bone.rotation);
            sight.Sources[0] = new VRCConstraintSource(bone, 1, turn * (gaze.position - bone.position), (turn * gaze.rotation).eulerAngles);
            FitPlacement(n4n0, avatar, animator);
            BindPointers(n4n0, avatar, animator, size);
            FitRoom(n4n0, size);
            BindCardHands(n4n0, animator, size);
            BindPlayer(n4n0, avatar);
            FitLight(n4n0);
            BindMobile(n4n0, avatar, bone, eyes, size);
            FitPropHitReceiver(n4n0, avatar);
            EditorUtility.SetDirty(follow); EditorUtility.SetDirty(level); EditorUtility.SetDirty(sight);
        }

        // ---- Assets ----

        private static Material TextMaterial(string folder, Shader shader, string name, Texture atlas, bool beam)
        {
            var material = new Material(shader) { name = name };
            material.SetVector("_Cell", new Vector4(CellWidth, CellHeight, 0, 0));
            material.SetFloat("_Pad", PlatePad);
            material.SetFloat("_Part", beam ? 1 : 0);
            if (atlas != null) material.SetTexture("_MainTex", atlas);
            // The plate is drawn over the beam's end.
            material.SetFloat("_SrcBlend", (float)(beam ? BlendMode.One : BlendMode.SrcAlpha));
            material.SetFloat("_DstBlend", (float)(beam ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            material.renderQueue = (int)RenderQueue.Transparent + (beam ? 0 : 1);
            AssetDatabase.CreateAsset(material, folder + "/" + name + ".mat");
            return material;
        }

        // The glyph atlas, at most 2048 on its longest side, alpha (the glyphs and their outline) as transparency, mipmaps.
        // Its colour is the glyphs' coverage, not a colour: read linearly.
        private static Texture2D Atlas(string folder)
        {
            string path = folder + "/N4N0 text.png";
            CopyFile(AtlasTemplate, path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Default; importer.sRGBTexture = false;
            importer.alphaSource = TextureImporterAlphaSource.FromInput; importer.alphaIsTransparency = true;
            importer.mipmapEnabled = true; importer.streamingMipmaps = true; importer.maxTextureSize = 2048; importer.npotScale = TextureImporterNPOTScale.None;
            importer.wrapMode = TextureWrapMode.Clamp; importer.filterMode = FilterMode.Trilinear; importer.anisoLevel = 4;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        // The desktop pointer's dot: a unit sphere (and a wider one its material leaves undrawn).
        private static Mesh N4N0Mesh(string folder)
        {
            var vertices = new List<Vector3>();
            var core = Sphere(vertices, 1, 28, 18);
            var halo = Sphere(vertices, 1.7f, 18, 12);
            var mesh = new Mesh { name = "N4N0" };
            mesh.SetVertices(vertices); mesh.SetNormals(vertices.Select(v => v.normalized).ToList());
            mesh.subMeshCount = 2;
            mesh.SetTriangles(core, 0); mesh.SetTriangles(halo, 1);
            mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh, folder + "/N4N0 mesh.asset");
            return mesh;
        }

        // A latitude-longitude sphere added to vertices; its triangles face outwards.
        private static List<int> Sphere(List<Vector3> vertices, float radius, int segments, int rings)
        {
            int first = vertices.Count;
            for (int r = 0; r <= rings; r++)
            {
                float polar = Mathf.PI * r / rings;
                for (int s = 0; s <= segments; s++)
                {
                    float around = 2 * Mathf.PI * s / segments;
                    vertices.Add(radius * new Vector3(Mathf.Sin(polar) * Mathf.Cos(around), Mathf.Cos(polar), Mathf.Sin(polar) * Mathf.Sin(around)));
                }
            }
            var triangles = new List<int>();
            for (int r = 0; r < rings; r++)
            for (int s = 0; s < segments; s++)
            {
                int a = first + r * (segments + 1) + s, b = a + segments + 1;
                triangles.AddRange(new[] { a, a + 1, b, a + 1, b + 1, b });
            }
            return triangles;
        }

        /// <summary>
        /// The panel's mesh, made for a full page (the text shader shrinks it to the text): the plate (with the margin its glow
        /// takes) facing the owner, and the beam, a pyramid from N4N0's middle to the plate's corners. A plate vertex's
        /// first UV is its corner; a beam vertex's second UV is where it is across its side and along the beam.
        /// </summary>
        private static Mesh PanelMesh(string folder, Transform panel, Transform emitter)
        {
            var vertices = new List<Vector3>(); var corners = new List<Vector2>(); var beam = new List<Vector2>(); var weights = new List<BoneWeight>();
            void Add(Vector3 position, Vector2 corner, Vector2 along, int bone)
            {
                vertices.Add(position); corners.Add(corner); beam.Add(along); weights.Add(new BoneWeight { boneIndex0 = bone, weight0 = 1 });
            }
            Vector3 OnPage(Vector2 corner, float margin) =>
                new Vector3(corner.x * (PageWidth + 2 * margin) - margin, (corner.y - 1) * (PageHeight + 2 * margin) + margin, 0);
            // Bottom left, bottom right, top left, top right; seen by the owner (looking along +Z), top left, top right,
            // bottom right turns clockwise: the front.
            foreach (var corner in new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) })
                Add(OnPage(corner, PlateGlow), corner, Vector2.zero, 0);
            var plate = new List<int> { 2, 3, 1, 2, 1, 0 };
            var n4n0 = panel.InverseTransformPoint(emitter.position);
            var ring = new[] { new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0), new Vector2(0, 0) };
            var sides = new List<int>();
            for (int k = 0; k < 4; k++)
            {
                sides.Add(vertices.Count); Add(n4n0, Vector2.zero, new Vector2(.5f, 0), 1);
                sides.Add(vertices.Count); Add(OnPage(ring[k], 0), ring[k], new Vector2(0, 1), 0);
                sides.Add(vertices.Count); Add(OnPage(ring[(k + 1) % 4], 0), ring[(k + 1) % 4], new Vector2(1, 1), 0);
            }
            var mesh = new Mesh { name = "N4N0 panel" };
            mesh.SetVertices(vertices); mesh.SetUVs(0, corners); mesh.SetUVs(1, beam);
            mesh.SetNormals(vertices.Select(_ => Vector3.back).ToList());
            mesh.subMeshCount = 2;
            mesh.SetTriangles(plate, 0); mesh.SetTriangles(sides, 1);
            mesh.boneWeights = weights.ToArray();
            mesh.bindposes = new[] { Matrix4x4.identity, emitter.worldToLocalMatrix * panel.localToWorldMatrix };
            mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh, folder + "/N4N0 panel mesh.asset");
            return mesh;
        }
    }
}
