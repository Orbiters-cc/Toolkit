using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using Newtonsoft.Json;
using Orbiters.Toolkit.Editor.VRChat.Attachments;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Rendering;
using VRC.SDK3.Avatars.ScriptableObjects;
using static Orbiters.Toolkit.Editor.VRChat.HeldPropRig;
using Object = UnityEngine.Object;

namespace Orbiters.Toolkit.Editor.VRChat
{
    /// <summary>
    /// The hand player's designs: the 3D body around its picture, one of <see cref="Designs"/> (Dune Light unless its wearer
    /// chooses). Its wearer picks which ones their avatar carries on N4N0's card; only those are on the avatar, so only those
    /// are uploaded. With several, <see cref="PlayerNextDesign"/> shows the next one (Orbiters - N4N0's "Change design", and the
    /// Action Menu's), for everyone, on the fewest synced bits (<see cref="DesignBits"/>).
    /// <para>
    /// A design is one skinned mesh in one material: the four corners the picture hangs from carry it, so its corners and
    /// handles keep their size at every width of the player while what is between them stretches (<see cref="Reach"/>). Its colours are a
    /// few pixels of a palette, darker down each column for the shade its shape keeps (baked, so it shows in any world).
    /// </para>
    /// <para>An N4N0 placed before the designs keeps its plain frame until its wearer picks one, or updates it.</para>
    /// </summary>
    public static partial class N4N0Installer
    {
        /// <summary>Local: a pulse shows the next design. Only an avatar carrying several has it, which is how Orbiters - N4N0 knows.</summary>
        public const string PlayerNextDesign = "N4N0/Player/NextDesign";
        /// <summary>Synced and saved, set by the avatar alone: the design shown, its place among those the avatar carries, on <see cref="DesignBits"/> bools.</summary>
        internal const string PlayerDesign = "N4N0/Player/Design";
        public const string DefaultDesign = "dune-light";

        private const string DesignsFolder = "Packages/orbiters.toolkit/Editor/VRChat/N4N0 designs/";
        // The files of the designs picked on a card, shared by every N4N0. New meshes get a new folder.
        internal const string PickedDesignsFolder = "Assets/Orbiters/N4N0/Designs 1";
        private const string DesignAsset = "Hand player ";

        /// <summary>One of the hand player's designs (<c>N4N0 designs/designs.json</c>, in the order an avatar shows them).</summary>
        public sealed class Design
        {
            [JsonProperty("id")] public string Id { get; private set; }
            [JsonProperty("name")] public string Name { get; private set; }
            [JsonProperty("idea")] public string Idea { get; private set; }
            [JsonProperty("triangles")] public int Triangles { get; private set; }
            /// <summary>What it adds to an avatar's download, compressed as VRChat's uploads are (measured, in bytes).</summary>
            [JsonProperty("download")] public int Download { get; private set; }
            [JsonProperty("palette")] internal List<Paint> Palette { get; private set; }

            /// <summary>Material slots.</summary>
            public int Materials => 1;
            /// <summary>Texture memory in bytes: its palettes.</summary>
            public int TextureMemory => PaletteWidth * PaletteHeight * 4 * (Glows ? 3 : 2);
            internal bool Glows => Palette.Any(p => p.Glow > 0);

            internal sealed class Paint
            {
                /// <summary>Linear.</summary>
                [JsonProperty("rgb")] public float[] Rgb;
                [JsonProperty("metal")] public float Metal;
                [JsonProperty("rough")] public float Rough;
                [JsonProperty("emit")] public float Glow;
                public Color Linear => new Color(Rgb[0], Rgb[1], Rgb[2]);
            }
        }

        private static IReadOnlyList<Design> designs;

        /// <summary>Every design, in the order an avatar that carries several shows them.</summary>
        public static IReadOnlyList<Design> Designs => designs ??= JsonConvert.DeserializeObject<List<Design>>(File.ReadAllText(DesignsFolder + "designs.json"));

        /// <summary>The synced bits of a choice among <paramref name="count"/> designs: none for one.</summary>
        public static int DesignBits(int count)
        {
            int bits = 0;
            while (1 << bits < count) bits++;
            return bits;
        }

        private static string DesignPath(int index) => PlayerRoot + "/" + HandScreenInstaller.Frame + "/Design " + index;

        /// <summary>The designs a placed N4N0's hand player carries, in order; none for one with the plain frame.</summary>
        public static IReadOnlyList<Design> DesignsOf(Transform n4n0)
        {
            var found = new List<Design>();
            for (int i = 0; n4n0 != null && n4n0.Find(DesignPath(i)) is Transform part; i++)
            {
                string name = part.TryGetComponent(out SkinnedMeshRenderer renderer) && renderer.sharedMesh != null ? renderer.sharedMesh.name : "";
                var design = Designs.FirstOrDefault(d => name == DesignAsset + d.Id);
                if (design != null) found.Add(design);
            }
            return found;
        }

        /// <summary>
        /// Gives a placed N4N0's hand player these designs (at least one), in the catalogue's order; its controller, parameters and
        /// menu follow when their number changes. Recorded with Undo.
        /// </summary>
        public static void SetDesigns(Transform n4n0, IEnumerable<string> ids)
        {
            var wanted = ids.ToList();
            var chosen = Designs.Where(d => wanted.Contains(d.Id)).ToList();
            if (chosen.Count == 0 || wanted.Any(id => Designs.All(d => d.Id != id))) throw new ArgumentException("Choose at least one of the hand player's designs.", nameof(ids));
            if (!HasPlayer(n4n0)) throw new InvalidOperationException("This N4N0 has no hand player: update it from the gallery.");
            // Before its objects change: an N4N0 whose files can't follow keeps what it has.
            int driven = DesignsDriven(FullController(n4n0, out _)?.controller);
            if (driven != (chosen.Count > 1 ? chosen.Count : 0))
            {
                var now = OptionsOf(n4n0);
                ApplyOptions(n4n0, now.textSync, now.walkBoost, now.replace, now.thumbnailBytes, now.light, HasDrone(n4n0), refit: false, chosen.Count);
            }
            PlaceDesigns(n4n0, chosen, PickedDesignsFolder, undo: true);
            Undo.SetCurrentGroupName("Hand player designs");
        }

        // ---- On the player ----

        internal static void PlaceDesigns(Transform n4n0, IReadOnlyList<Design> chosen, string folder, bool undo)
        {
            var screen = n4n0.Find(PlayerScreen).GetComponent<SkinnedMeshRenderer>();
            var frame = screen.transform.parent;
            void Changed(Object target)
            {
                if (undo && PrefabUtility.IsPartOfPrefabInstance(target)) PrefabUtility.RecordPrefabInstancePropertyModifications(target);
            }
            for (int i = 0; i < chosen.Count; i++)
            {
                var (mesh, material) = DesignAssets(chosen[i], folder, screen);
                var part = n4n0.Find(DesignPath(i));
                if (part == null)
                {
                    part = Child(frame, "Design " + i);
                    part.gameObject.layer = screen.gameObject.layer;
                    if (undo) Undo.RegisterCreatedObjectUndo(part.gameObject, "Hand player designs");
                }
                if (!part.TryGetComponent(out SkinnedMeshRenderer body)) body = part.gameObject.AddComponent<SkinnedMeshRenderer>();
                if (undo) Undo.RecordObjects(new Object[] { part.gameObject, body }, "Hand player designs");
                body.sharedMesh = mesh;
                body.sharedMaterials = new[] { material };
                body.bones = screen.bones; body.rootBone = frame; body.quality = SkinQuality.Bone4;
                body.localBounds = DesignBounds(mesh.bounds);
                body.updateWhenOffscreen = false; body.skinnedMotionVectors = false;
                // The first one shows until the animator says another.
                part.gameObject.SetActive(i == 0);
                Changed(body); Changed(part.gameObject);
            }
            for (int i = chosen.Count; n4n0.Find(DesignPath(i)) is Transform extra; i++)
            {
                if (undo) Undo.DestroyObjectImmediate(extra.gameObject);
                else Object.DestroyImmediate(extra.gameObject);
            }
            // The design is the screen's frame and back: the plain shell, back and bars are left out.
            if (undo) Undo.RecordObject(screen, "Hand player designs");
            screen.sharedMaterials = screen.sharedMaterials.Take(1).ToArray();
            Changed(screen);
            foreach (var bar in new[] { frame.Find("Left bar"), frame.Find("Far/Right bar") }.Where(b => b != null))
            {
                if (!undo) { Object.DestroyImmediate(bar.gameObject); continue; }
                // A placed prefab's own objects can't be removed: the upload leaves them out.
                Undo.RecordObject(bar.gameObject, "Hand player designs");
                bar.gameObject.SetActive(false);
                bar.tag = LeftOut;
                Changed(bar.gameObject);
            }
        }

        // From the left handle, at every width the player has: what is past the picture keeps its size.
        private static Bounds DesignBounds(Bounds mesh)
        {
            const float room = .02f;
            float grow = PlayerWidths.Max() - HandScreenInstaller.DefaultWidth, taller = grow / HandScreenInstaller.Aspect / 2;
            var bounds = new Bounds();
            bounds.SetMinMax(mesh.min - new Vector3(room, taller + room, room), mesh.max + new Vector3(grow + room, taller + room, room));
            return bounds;
        }

        // ---- Its files ----

        // Its colours side by side, two pixels each (read in the middle, so filtering never mixes them), at most four.
        private const int PaletteWidth = 8, PaletteHeight = 16;
        // The darkest its baked shade makes a colour.
        private const float DeepestShade = .28f;

        // A design's mesh, material and palettes, one file in the folder, made once.
        private static (Mesh mesh, Material material) DesignAssets(Design design, string folder, SkinnedMeshRenderer screen)
        {
            string path = folder + "/" + DesignAsset + design.Id + ".asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            var material = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Material>().FirstOrDefault();
            if (mesh != null && material != null) return (mesh, material);
            if (!AssetDatabase.IsValidFolder(folder))
            {
                Directory.CreateDirectory(folder);
                AssetDatabase.ImportAsset(folder);
            }
            mesh = DesignMesh(design, screen.sharedMesh.bindposes);
            AssetDatabase.CreateAsset(mesh, path);
            material = DesignMaterial(design);
            foreach (var name in new[] { "_MainTex", "_MetallicGlossMap", "_EmissionMap" })
                if (material.GetTexture(name) is Texture palette) AssetDatabase.AddObjectToAsset(palette, mesh);
            AssetDatabase.AddObjectToAsset(material, mesh);
            AssetDatabase.SaveAssetIfDirty(mesh);
            return (mesh, material);
        }

        /// <summary>
        /// Where a point at <paramref name="at"/> of a side <paramref name="length"/> long goes when that side grows: 0 with its
        /// near corner, 1 with its far one, in proportion between them past <paramref name="fixedEnd"/>. The ends that keep their
        /// size are as long, for their side, across and up: what is between grows as much both ways, so round things stay round.
        /// </summary>
        private static float Reach(float at, float length, float fixedEnd) => Mathf.Clamp01((at - fixedEnd) / (length - 2 * fixedEnd));

        /// <summary>
        /// A design's mesh from its file (made from its Blender model): the counts and bounds, then deflated, one value after
        /// the other: positions on 16 bits within the bounds, normals on 8, which colour, its shade, and the triangles as
        /// steps from one corner to the next. Metres from the picture's left middle, the picture facing −Z as the screen's.
        /// </summary>
        internal static Mesh DesignMesh(Design design, Matrix4x4[] bindposes)
        {
            byte[] file = File.ReadAllBytes(DesignsFolder + design.Id + ".mesh.bytes");
            int count = BitConverter.ToInt32(file, 0), corners = BitConverter.ToInt32(file, 4);
            Vector3 Read(int at) => new Vector3(BitConverter.ToSingle(file, at), BitConverter.ToSingle(file, at + 4), BitConverter.ToSingle(file, at + 8));
            Vector3 low = Read(8), size = Read(20) - low;
            byte[] data;
            using (var packed = new DeflateStream(new MemoryStream(file, 32, file.Length - 32), CompressionMode.Decompress))
            using (var all = new MemoryStream())
            {
                packed.CopyTo(all);
                data = all.ToArray();
            }
            int Wide(int block, int length, int i) => data[block + i] | data[block + length + i] << 8;
            var positions = new Vector3[count]; var normals = new Vector3[count]; var colours = new Vector2[count]; var weights = new BoneWeight[count];
            const float width = HandScreenInstaller.DefaultWidth, height = width / HandScreenInstaller.Aspect, end = .05f;
            for (int i = 0; i < count; i++)
            {
                for (int axis = 0; axis < 3; axis++)
                {
                    positions[i][axis] = low[axis] + size[axis] * Wide(axis * 2 * count, count, i) / 65535f;
                    normals[i][axis] = (sbyte)data[(6 + axis) * count + i] / 127f;
                }
                normals[i].Normalize();
                colours[i] = new Vector2((data[9 * count + i] * 2 + 1f) / PaletteWidth, (.5f + data[10 * count + i] / 255f * (PaletteHeight - 1)) / PaletteHeight);
                // The screen's corners: top left, top right, bottom left, bottom right.
                float across = Reach(positions[i].x, width, end), up = Reach(positions[i].y + height / 2, height, end / HandScreenInstaller.Aspect);
                var pulls = new[] { (1 - across) * up, across * up, (1 - across) * (1 - up), across * (1 - up) };
                var order = new[] { 0, 1, 2, 3 }.OrderByDescending(c => pulls[c]).ToArray();
                weights[i] = new BoneWeight
                {
                    boneIndex0 = order[0], boneIndex1 = order[1], boneIndex2 = order[2], boneIndex3 = order[3],
                    weight0 = pulls[order[0]], weight1 = pulls[order[1]], weight2 = pulls[order[2]], weight3 = pulls[order[3]],
                };
            }
            var triangles = new int[corners];
            for (int i = 0, last = 0; i < corners; i++) triangles[i] = last = (last + Wide(11 * count, corners, i)) & 0xFFFF;
            var mesh = new Mesh { name = DesignAsset + design.Id };
            mesh.vertices = positions; mesh.normals = normals; mesh.uv = colours; mesh.triangles = triangles;
            mesh.boneWeights = weights; mesh.bindposes = bindposes;
            mesh.RecalculateBounds();
            MeshUtility.Optimize(mesh);
            return mesh;
        }

        internal static Material DesignMaterial(Design design)
        {
            float brightest = Mathf.Max(design.Palette.Max(p => p.Glow), 1e-4f);
            Texture2D Palette(string name, bool colour, Func<Design.Paint, float, Color> pixel)
            {
                var texture = new Texture2D(PaletteWidth, PaletteHeight, TextureFormat.RGBA32, false, !colour) { name = name, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
                for (int x = 0; x < PaletteWidth; x++)
                for (int y = 0; y < PaletteHeight; y++)
                    texture.SetPixel(x, y, pixel(design.Palette[Mathf.Min(x / 2, design.Palette.Count - 1)], y / (PaletteHeight - 1f)));
                texture.Apply();
                return texture;
            }
            // Standard: people who hide custom shaders see the design as everyone does.
            var material = new Material(Shader.Find("Standard")) { name = DesignAsset + design.Name };
            material.SetTexture("_MainTex", Palette("Colours", true, (paint, light) => (paint.Linear * Mathf.Lerp(DeepestShade, 1, light)).gamma));
            material.SetTexture("_MetallicGlossMap", Palette("Metal and gloss", false, (paint, light) => new Color(paint.Metal, 0, 0, 1 - paint.Rough)));
            material.SetFloat("_GlossMapScale", 1);
            material.EnableKeyword("_METALLICGLOSSMAP");
            if (!design.Glows) return material;
            material.SetTexture("_EmissionMap", Palette("Glow", true, (paint, light) => (paint.Linear * (paint.Glow / brightest)).gamma));
            material.SetColor("_EmissionColor", Color.white * brightest);
            material.EnableKeyword("_EMISSION");
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
            return material;
        }

        // ---- The animator ----

        private const string DesignLayer = "Player design";

        // How many designs a controller switches between, 0 when it has no choice to make.
        private static int DesignsDriven(AnimatorController controller) =>
            controller == null ? 0 : controller.layers.FirstOrDefault(l => l.name == DesignLayer)?.stateMachine.states.Length ?? 0;

        /// <summary>
        /// The choice among <paramref name="count"/> designs: everyone's client shows the one the bits name (a number no design has,
        /// kept from an avatar that carried more, is the first), and its owner's goes one on for each pulse of
        /// <see cref="PlayerNextDesign"/>, round to the first. Nothing for one design.
        /// </summary>
        private static void PlayerDesignLayers(AnimatorController controller, List<VRCExpressionParameters.Parameter> parameters, List<VRCExpressionsMenu.Control> controls, int count)
        {
            if (count < 2) return;
            var bits = Enumerable.Range(0, DesignBits(count)).Select(b => PackedBit(PlayerDesign, b)).ToList();
            foreach (var bit in bits)
            {
                controller.AddParameter(bit, AnimatorControllerParameterType.Bool);
                parameters.Add(Parameter(bit, saved: true));
            }
            controller.AddParameter(PlayerNextDesign, AnimatorControllerParameterType.Bool);
            parameters.Add(Parameter(PlayerNextDesign, synced: false));
            IEnumerable<(string, AnimatorConditionMode, float)> Says(int number) =>
                bits.Select((bit, b) => (bit, (number >> b & 1) == 1 ? AnimatorConditionMode.If : AnimatorConditionMode.IfNot, 0f));

            var shown = Layer(controller, DesignLayer);
            var next = Layer(controller, "Player next design");
            var waiting = State(controller, next, "Waiting", Empty("Player next design waits"));
            next.defaultState = waiting;
            for (int i = 0; i < count; i++)
            {
                var clip = new AnimationClip { name = "Player design " + i };
                for (int other = 0; other < count; other++) Curve(clip, DesignPath(other), typeof(GameObject), "m_IsActive", other == i ? 1 : 0);
                var state = State(controller, shown, "Design " + i, clip);
                if (i == 0) shown.defaultState = state;
                var step = State(controller, next, "After " + i, Empty("Player design after " + i));
                int following = (i + 1) % count;
                Drive(step, bits.Select((bit, b) => (bit, (following >> b & 1) == 1)).ToArray());
                Transition(step, waiting, (PlayerNextDesign, AnimatorConditionMode.IfNot, 0));
                foreach (int number in Enumerable.Range(0, 1 << bits.Count).Where(n => (n < count ? n : 0) == i))
                {
                    Jump(shown, state, Says(number).ToArray());
                    Transition(waiting, step, Says(number).Prepend(("IsLocal", AnimatorConditionMode.If, 0f)).Prepend((PlayerNextDesign, AnimatorConditionMode.If, 0f)).ToArray());
                }
            }
            controls.Add(Control("Change design", VRCExpressionsMenu.Control.ControlType.Button, PlayerNextDesign));
        }

        // ---- The card ----

        /// <summary>A picture of a design, from the front or the back.</summary>
        internal static Texture2D DesignPicture(Design design, bool back)
        {
            string file = DesignsFolder + design.Id + (back ? "-back" : "") + ".jpg.bytes";
            if (designPictures.TryGetValue(file, out var picture) && picture != null) return picture;
            if (!File.Exists(file)) return null;
            picture = new Texture2D(2, 2, TextureFormat.RGB24, true) { name = design.Name, hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear };
            picture.LoadImage(File.ReadAllBytes(file), true);
            return designPictures[file] = picture;
        }

        private static readonly Dictionary<string, Texture2D> designPictures = new Dictionary<string, Texture2D>();

        [InitializeOnLoadMethod]
        private static void RegisterDesigns() => AttachmentHooks.RegisterPickers(root => FindAll(root).Where(HasPlayer).Select(n4n0 =>
        {
            var chosen = DesignsOf(n4n0);
            return new AttachmentPicker
            {
                Label = "Hand player designs",
                Tooltip = "The body of your hand player. Only the designs you choose are uploaded with your avatar. Choose several to switch between them in VRChat.",
                Items = Designs.Select(design => new AttachmentPicker.Item
                {
                    Name = design.Name, Tooltip = design.Idea,
                    Details = new[] { Count(design.Triangles) + " triangles", $"{Plural(design.Materials, "material")} · {Bytes(design.TextureMemory)} textures", Bytes(design.Download) + " download" },
                    Picture = () => DesignPicture(design, false), OtherPicture = () => DesignPicture(design, true),
                }).ToList(),
                Chosen = chosen.Select(d => Designs.ToList().IndexOf(d)).ToList(),
                None = "The plain frame, until you choose a design.",
                Cost = picked =>
                {
                    var those = picked.Select(i => Designs[i]).ToList();
                    int bits = DesignBits(those.Count);
                    // A line breaks between the costs, never inside one.
                    return string.Join(" · ", new[]
                    {
                        Count(those.Sum(d => d.Triangles)) + " triangles", Plural(those.Sum(d => d.Materials), "material"), Bytes(those.Sum(d => d.TextureMemory)) + " textures",
                        Bytes(those.Sum(d => d.Download)) + " download", bits == 0 ? "no synced bits" : Plural(bits, "synced bit"),
                    }.Select(cost => cost.Replace(' ', '\u00A0')));
                },
                Says = picked => picked.Count < 2 ? "Choose another one to switch between them in VRChat." : "Your hand player gets a Change design button.",
                Choose = picked => SetDesigns(n4n0, picked.Select(i => Designs[i].Id)),
            };
        }).ToList());

        private static string Count(int number) => number.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);
        private static string Plural(int number, string what) => number + " " + what + (number == 1 ? "" : "s");
        private static string Bytes(int bytes) => bytes < 1024 ? bytes + " B" : bytes < 1024 * 1024 ? (bytes / 1024f).ToString(bytes < 10240 ? "0.#" : "0", System.Globalization.CultureInfo.InvariantCulture) + " KB" :
            (bytes / 1048576f).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " MB";
    }
}
