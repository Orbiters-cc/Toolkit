using System.Collections.Generic;
using System.Linq;
using Orbiters.Toolkit.Editor.VRChat.Build;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using VRC.SDK3.Avatars.ScriptableObjects;
using VRC.SDK3.Dynamics.PhysBone.Components;
using static Orbiters.Toolkit.Editor.VRChat.HeldPropRig;

namespace Orbiters.Toolkit.Editor.VRChat
{
    /// <summary>
    /// N4N0's hand player (screen version <see cref="ScreenPlayer"/>; Orbiters contracts, Docs/n4n0.md, Hand player): a screen
    /// of N4N0's own, Hand screen's rig unchanged under N4N0's names (<see cref="PlayerRig"/>): it appears before its owner's
    /// eyes and stays there in the world, one hand carries it, a second hand can take over. It shows the world's video, as Hand screen
    /// does (world video, mode A), or a card Orbiters - N4N0 recognises (my video, mode B): a light field with N4N0-Quad5's
    /// marks and tag, and a QR code for whoever has no N4N0; Orbiters - N4N0 draws the video over it for everyone who has.
    /// <para>
    /// Four synced bits (<see cref="PlayerOpen"/> and the owner's latch). What it shows, its size and its codes come through
    /// the text channel to every client, the owner's too, as the card's memory does (<see cref="PlayerPointers"/>): a memory of
    /// <see cref="PlayerBytes"/> bytes, seven bits each, kept in animator parameters and in the face's material.
    /// </para>
    /// </summary>
    public static partial class N4N0Installer
    {
        /// <summary>Synced: the hand player is out (Orbiters - N4N0, or N4N0 › More › Hand player).</summary>
        public const string PlayerOpen = "N4N0/Player/Open";
        /// <summary>Synced, its owner's animator's latch: a hand at each handle, the hands crossed.</summary>
        public const string PlayerHeldLeft = "N4N0/Player/HeldLeft", PlayerHeldRight = "N4N0/Player/HeldRight", PlayerCrossed = "N4N0/Player/Crossed";
        /// <summary>Local: a pulse lets go of the hold.</summary>
        public const string PlayerDrop = "N4N0/Player/Drop";
        /// <summary>Local OSC readback of the active placement source: 0 free, 1 left, 2 right, 3 another player.</summary>
        public const string PlayerHolder = "N4N0/Player/Holder";
        /// <summary>The first screen version with the hand player.</summary>
        public const int ScreenPlayer = 19;
        // Under Shown, as the card: phones drop it with the PC N4N0 (no custom shader draws there).
        internal const string PlayerRoot = Shown + "/Hand player";
        internal const string PlayerScreen = PlayerRoot + "/" + HandScreenInstaller.Frame + "/Screen";
        // Animator-only: a new size brings it back home (every client), its block, the text's bytes, its words, which
        // blocks arrived since the last clear.
        internal const string PlayerFlags = "N4N0/Player/Flags";
        internal const string PlayerRespawn = "N4N0/Player/Respawn", PlayerBlock = "N4N0/Player/Block";
        internal static string PlayerDigit(int i) => "N4N0/Player/Digit" + i;
        internal static string PlayerWord(int j) => "N4N0/Player/Word" + j;
        internal static string PlayerArrived(int b) => "N4N0/Player/Arrived" + b;
        /// <summary>The width of each size code (flags bits 1-2): the first is the default, before anything arrived.</summary>
        internal static readonly float[] PlayerWidths = { .6f, .45f, .9f, 1.3f };
        /// <summary>Flags (byte 0): my video; the size code's two bits; the QR is sent.</summary>
        internal const int PlayerMine = 1, PlayerSizeShift = 1, PlayerQrSent = 8;
        // Its hands count closer than Hand screen's (0.12 m): large local receivers still fill VRChat's contact cells.
        internal static readonly HandScreenInstaller.Rig PlayerRig = new HandScreenInstaller.Rig
        {
            Prefix = PlayerRoot + "/", Layers = "Player ", Assets = "Hand player ",
            Enabled = PlayerOpen, HeldLeft = PlayerHeldLeft, HeldRight = PlayerHeldRight, Crossed = PlayerCrossed, Drop = PlayerDrop,
            GrabLeftHandle = "N4N0/Player/GrabLeft", GrabRightHandle = "N4N0/Player/GrabRight",
            LeftAtLeft = "N4N0/Player/LeftAtLeft", RightAtLeft = "N4N0/Player/RightAtLeft",
            LeftAtRight = "N4N0/Player/LeftAtRight", RightAtRight = "N4N0/Player/RightAtRight",
            Holder = PlayerHolder, Respawn = PlayerRespawn, HandRadius = .12f, CarryWithWrist = true,
        };

        private const string PlayerShaderTemplate = "Packages/orbiters.toolkit/Editor/VRChat/N4N0HandPlayer.shader.txt";
        // What people who hide custom shaders see: N4N0's mark and orbiters.cc/n4n0 on Hand screen's shell colour.
        private const string PlayerFallbackTemplate = "Packages/orbiters.toolkit/Editor/VRChat/N4N0PlayerFallback.png.bytes";

        /// <summary>The player's memory in bytes: flags, the tag and the QR's 625 modules with 8 values or more; flags and tag with 4.</summary>
        internal static int PlayerBytes(int textSync) => textSync >= 8 ? 96 : 8;

        /// <summary>
        /// The text channel's pointers of the player's memory for <paramref name="textSync"/> values: its clear, its first block
        /// and how many, right below the place block's (Docs/n4n0.md, Hand player).
        /// </summary>
        internal static (int clear, int first, int blocks) PlayerPointers(int textSync)
        {
            int blocks = (PlayerBytes(textSync) + textSync - 1) / textSync;
            int last = PlacePointers(textSync).quiet - 1;
            return (last - blocks, last - blocks + 1, blocks);
        }

        /// <summary>Whether a placed N4N0 has the hand player.</summary>
        internal static bool HasPlayer(Transform n4n0) => n4n0 != null && n4n0.Find(PlayerScreen) != null;

        // ---- On the prop ----

        /// <summary>The hand player under a placed N4N0 as its prefab is built: Hand screen's rig with the player's face.</summary>
        internal static void AddPlayer(Transform n4n0, string folder)
        {
            var shown = n4n0.Find(Shown) ?? throw new System.InvalidOperationException("This N4N0 was modified: add it again.");
            var root = Child(shown, "Hand player");
            var shader = CopyShader(PlayerShaderTemplate, folder + "/N4N0 hand player.shader");
            var fallback = PlayerTexture(folder, PlayerFallbackTemplate, "N4N0 hand player fallback.png", 1024);
            var mark = AssetDatabase.LoadAssetAtPath<Texture2D>(folder + "/N4N0 icon.png") ?? MenuIcon(folder);
            Material Face(string name, bool front)
            {
                var material = new Material(shader) { name = name };
                material.SetFloat("_Aspect", HandScreenInstaller.Aspect);
                material.SetColor("_Accent", HandScreenInstaller.Accent);
                material.SetFloat("_Video", front ? 1 : 0);
                material.SetTexture("_MainTex", fallback);
                material.SetTexture("_Mark", mark);
                AssetDatabase.CreateAsset(material, folder + "/" + name + ".mat");
                return material;
            }
            HandScreenInstaller.BuildRig(root, folder, PlayerRig, Face("Hand player picture", true), Face("Hand player back", false), PlayerWidths.Max());
            root.Find(HandScreenInstaller.Frame).gameObject.SetActive(false);
            foreach (var grab in root.GetComponentsInChildren<VRCPhysBone>(true)) grab.enabled = false;
        }

        private static Texture2D PlayerTexture(string folder, string template, string name, int size)
        {
            string path = folder + "/" + name;
            CopyFile(template, path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Default; importer.sRGBTexture = true;
            importer.mipmapEnabled = true; importer.streamingMipmaps = true; importer.maxTextureSize = size; importer.wrapMode = TextureWrapMode.Clamp;
            importer.textureCompression = TextureImporterCompression.Compressed;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// <summary>
        /// The owner's ruling: the hand player replaces Hand screen on an avatar that has both. A build copy (never the scene)
        /// whose N4N0 has the player loses its hand screens, their menu and their 4 synced bits with them. Returns how many.
        /// </summary>
        internal static int DropHandScreens(GameObject avatar)
        {
            if (avatar == null || !FindAll(avatar).Any(HasPlayer)) return 0;
            int dropped = 0;
            foreach (var screen in HandScreenInstaller.FindAll(avatar).ToList())
            {
                if (PrefabUtility.IsPartOfAnyPrefab(screen)) continue;
                Object.DestroyImmediate(screen.gameObject);
                dropped++;
            }
            if (dropped > 0) Debug.Log("[Orbiters] N4N0's hand player replaces the hand screen in this build (" + dropped + " left out).");
            return dropped;
        }

        /// <summary>Fits a placed N4N0's hand player to <paramref name="avatar"/>, as Hand screen is fitted.</summary>
        private static void BindPlayer(Transform n4n0, Transform avatar)
        {
            var player = n4n0.Find(PlayerRoot);
            if (player != null) HandScreenInstaller.Bind(player, avatar);
        }

        // ---- The animator ----

        /// <summary>
        /// The player's layers and parameters: Hand screen's place and grip under the player's names, its size, its memory;
        /// and its toggle in N4N0's menu.
        /// </summary>
        private static void PlayerController(AnimatorController controller, List<VRCExpressionParameters.Parameter> parameters, List<VRCExpressionsMenu.Control> controls, int textSync, bool light)
        {
            HandScreenInstaller.RigLayers(controller, PlayerRig);
            PlayerMemoryLayers(controller, textSync, light);
            PlayerSizeLayer(controller);
            PlayerLocalLayer(controller);
            parameters.Add(Parameter(PlayerOpen));
            parameters.Add(Parameter(PlayerHeldLeft));
            parameters.Add(Parameter(PlayerHeldRight));
            parameters.Add(Parameter(PlayerCrossed));
            parameters.Add(Parameter(PlayerDrop, synced: false));
            parameters.Add(Parameter(PlayerHolder, synced: false, type: VRCExpressionParameters.ValueType.Int));
            controls.Add(Control("Hand player", VRCExpressionsMenu.Control.ControlType.Toggle, PlayerOpen));
        }

        /// <summary>
        /// The face knows its owner's client (<c>_Local</c>, from IsLocal): there, world video with no picture from the world
        /// shows the card whose tag says so, which Orbiters - N4N0 reads to tell its owner why (batch 1216); everyone else sees
        /// the idle screen.
        /// </summary>
        private static void PlayerLocalLayer(AnimatorController controller)
        {
            if (!controller.parameters.Any(p => p.name == "IsLocal")) controller.AddParameter("IsLocal", AnimatorControllerParameterType.Bool);
            var machine = Layer(controller, "Player local");
            AnimatorState LocalState(string name, float value)
            {
                var clip = new AnimationClip { name = "Player " + name.ToLowerInvariant() };
                Curve(clip, PlayerScreen, typeof(SkinnedMeshRenderer), "material._Local", value);
                return State(controller, machine, name, clip);
            }
            var remote = LocalState("Remote", 0);
            var own = LocalState("Local", 1);
            machine.defaultState = remote;
            Transition(remote, own, ("IsLocal", AnimatorConditionMode.If, 0));
            Transition(own, remote, ("IsLocal", AnimatorConditionMode.IfNot, 0));
        }

        // The home's two handles as far apart as the size code says, on every client; a new size brings the player back home.
        private static void PlayerSizeLayer(AnimatorController controller)
        {
            var machine = Layer(controller, "Player size");
            for (int code = 0; code < PlayerWidths.Length; code++)
            {
                var clip = new AnimationClip { name = "Player size " + code };
                foreach (var (handle, side) in new[] { ("Left home", -1f), ("Right home", 1f) })
                {
                    string path = PlayerRoot + "/" + Spawn + "/" + handle;
                    Curve(clip, path, typeof(Transform), "m_LocalPosition.x", side * PlayerWidths[code] / 2);
                    Curve(clip, path, typeof(Transform), "m_LocalPosition.y", 0);
                    Curve(clip, path, typeof(Transform), "m_LocalPosition.z", 0);
                }
                var state = State(controller, machine, "Size " + code, clip);
                DriveEverywhere(state, (PlayerRespawn, true));
                if (code == 0) machine.defaultState = state;
                // Flags: my video (1), the code (2, 4), the QR sent (8).
                float low = code << PlayerSizeShift;
                Jump(machine, state, (PlayerFlags, AnimatorConditionMode.Greater, low - .5f), (PlayerFlags, AnimatorConditionMode.Less, low + 1.5f));
                Jump(machine, state, (PlayerFlags, AnimatorConditionMode.Greater, low + PlayerQrSent - .5f), (PlayerFlags, AnimatorConditionMode.Less, low + PlayerQrSent + 1.5f));
            }
        }

        /// <summary>
        /// The player's memory, on every client, as the card's (<see cref="CardMemoryLayers"/>): the text channel's pointer as
        /// its block (one update late; its clear empties it), one direct blend tree keeping every word and which blocks
        /// arrived, writing a block's words from the text's late values while it is pointed at, and setting the face's
        /// properties (<c>_P0</c>… and <c>_Arrived</c>, how many blocks arrived) from them.
        /// </summary>
        private static void PlayerMemoryLayers(AnimatorController controller, int textSync, bool light)
        {
            var (clear, first, blocks) = PlayerPointers(textSync);
            int words = PlayerBytes(textSync) / 2;
            controller.AddParameter(PlayerBlock, AnimatorControllerParameterType.Float);
            for (int i = 0; i < textSync; i++) controller.AddParameter(PlayerDigit(i), AnimatorControllerParameterType.Float);
            for (int j = 0; j < words; j++) controller.AddParameter(PlayerWord(j), AnimatorControllerParameterType.Float);
            for (int b = 0; b < blocks; b++) controller.AddParameter(PlayerArrived(b), AnimatorControllerParameterType.Float);

            var blockMachine = Layer(controller, "Player block");
            AnimatorState Set(string name, float block) => State(controller, blockMachine, name, ParameterClip("Player " + name, PlayerBlock, block));
            var none = Set("None", 0);
            blockMachine.defaultState = none;
            for (int b = 1; b <= blocks; b++) Jump(blockMachine, Set("Block " + b, b), (TextPointer, AnimatorConditionMode.Equals, first + b - 1));
            Jump(blockMachine, Set("Clear", ScreenLocalClear), (TextPointer, AnimatorConditionMode.Equals, clear));
            Jump(blockMachine, none, (TextPointer, AnimatorConditionMode.Less, clear));
            Jump(blockMachine, none, (TextPointer, AnimatorConditionMode.Greater, first + blocks - 1));

            AnimationClip WordClip(int j, float value)
            {
                var clip = Hidden(new AnimationClip { name = "Player word " + j + " " + value });
                Curve(clip, "", typeof(Animator), PlayerWord(j), value);
                Curve(clip, PlayerScreen, typeof(SkinnedMeshRenderer), "material._P" + j, value);
                return clip;
            }
            AnimationClip ArrivedClip(int b, float value)
            {
                var clip = Hidden(new AnimationClip { name = "Player arrived " + b + " " + value });
                Curve(clip, "", typeof(Animator), PlayerArrived(b), value);
                // The face's share of the blocks arrived: 1 once every one did, whatever their number.
                Curve(clip, PlayerScreen, typeof(SkinnedMeshRenderer), "material._Arrived", value / blocks);
                return clip;
            }
            // The high byte of word zero now carries red. Keep the low flags separately for
            // size transitions, so changing a colour can never send the screen home.
            var header = new List<(int index, string name)> { (0, PlayerFlags) };
            if (light) header.AddRange(new[] { (1, Remote(0)), (5, Remote(1)), (4, Remote(2)) });
            foreach (var (_, name) in header) controller.AddParameter(name, AnimatorControllerParameterType.Float);
            var plus = Enumerable.Range(0, words).Select(j => WordClip(j, 1)).ToArray();
            var minus = Enumerable.Range(0, words).Select(j => WordClip(j, -1)).ToArray();
            var high = Enumerable.Range(0, words).Select(j => WordClip(j, 256)).ToArray();
            var came = Enumerable.Range(0, blocks).Select(b => ArrivedClip(b, 1)).ToArray();
            var gone = Enumerable.Range(0, blocks).Select(b => ArrivedClip(b, -1)).ToArray();
            void Add(List<ChildMotion> list, Motion motion, string weight) => list.Add(new ChildMotion { motion = motion, directBlendParameter = weight, timeScale = 1 });
            var children = new List<ChildMotion>();
            for (int i = 0; i < textSync; i++) Add(children, Digit(PlayerDigit(i), TextLate(i, ValueLag)), One);
            var keep = Hidden(new BlendTree { name = "Player keeps", blendType = BlendTreeType.Direct });
            var keeps = new List<ChildMotion>();
            for (int j = 0; j < words; j++) Add(keeps, plus[j], PlayerWord(j));
            for (int b = 0; b < blocks; b++) Add(keeps, came[b], PlayerArrived(b));
            foreach (var (_, name) in header) Add(keeps, ParameterClip("Keep " + name, name, 1), name);
            keep.children = keeps.ToArray();
            Add(children, keep, One);
            var writes = Hidden(new BlendTree { name = "Player writes", blendType = BlendTreeType.Simple1D, blendParameter = PlayerBlock, useAutomaticThresholds = false });
            writes.AddChildQuietly(Hidden(new AnimationClip { name = "Player writes none" }), 0);
            for (int b = 1; b <= blocks; b++)
            {
                var block = Hidden(new BlendTree { name = "Player writes " + b, blendType = BlendTreeType.Direct });
                var parts = new List<ChildMotion>();
                for (int k = 0; k < textSync / 2; k++)
                {
                    int j = (b - 1) * textSync / 2 + k;
                    if (j >= words) break;
                    Add(parts, minus[j], PlayerWord(j));
                    Add(parts, plus[j], PlayerDigit(2 * k));
                    Add(parts, high[j], PlayerDigit(2 * k + 1));
                }
                foreach (var (index, name) in header.Where(h => h.index / textSync == b - 1))
                {
                    Add(parts, ParameterClip("Forget " + name, name, -1), name);
                    string digit = PlayerDigit(index % textSync);
                    if (index == 4)
                    {
                        // Only the four high bits are blue. A tag alone (0..7) must be black.
                        var blue = Hidden(new BlendTree { name = "Player blue", blendType = BlendTreeType.Simple1D, blendParameter = digit, useAutomaticThresholds = false });
                        for (int level = 0; level < 16; level++)
                        {
                            var value = ParameterClip("Blue " + level, name, level / 15f);
                            blue.AddChildQuietly(value, level * 8);
                            blue.AddChildQuietly(value, level * 8 + 7);
                        }
                        Add(parts, blue, One);
                    }
                    else Add(parts, ParameterClip("Read " + name, name, index == 0 ? 1f : 1f / 127), digit);
                }
                // The block has arrived: whatever it held, 1 now.
                Add(parts, gone[b - 1], PlayerArrived(b - 1));
                Add(parts, came[b - 1], One);
                block.children = parts.ToArray();
                writes.AddChildQuietly(block, b);
            }
            var clearTree = Hidden(new BlendTree { name = "Player writes clear", blendType = BlendTreeType.Direct });
            var cleared = new List<ChildMotion>();
            for (int j = 0; j < words; j++) Add(cleared, minus[j], PlayerWord(j));
            for (int b = 0; b < blocks; b++) Add(cleared, gone[b], PlayerArrived(b));
            foreach (var (_, name) in header) Add(cleared, ParameterClip("Clear " + name, name, -1), name);
            clearTree.children = cleared.ToArray();
            writes.AddChildQuietly(clearTree, ScreenLocalClear);
            Add(children, writes, One);
            var tree = Hidden(new BlendTree { name = "Player", blendType = BlendTreeType.Direct, children = children.ToArray() });
            var memory = Layer(controller, "Player");
            var state = State(controller, memory, "Player", tree);
            state.writeDefaultValues = true;
            memory.defaultState = state;
        }
    }

    /// <summary>Builds of an avatar whose N4N0 has the hand player leave Hand screen out (<see cref="N4N0Installer.DropHandScreens"/>).</summary>
    internal sealed class N4N0PlayerReplacesHandScreenStep : BuildStep
    {
        public override BuildPhase Phase => BuildPhase.BeforeVrcFury;

        public override bool Run(BuildContext context)
        {
            N4N0Installer.DropHandScreens(context.Avatar);
            return true;
        }
    }
}
