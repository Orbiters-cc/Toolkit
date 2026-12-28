using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using VRC.SDK3.Avatars.ScriptableObjects;
using VRC.SDK3.Dynamics.Constraint.Components;
using static Orbiters.Toolkit.Editor.VRChat.HeldPropRig;

namespace Orbiters.Toolkit.Editor.VRChat
{
    public static partial class N4N0Installer
    {
        // The text's own animator parameters (never avatar parameters): the block the sync values write, one update late,
        // and the values, ValueLag updates later still; what each cell holds, as the float its glyph was sent as; a
        // constant 1.
        internal const string Block = "N4N0/Text/Block", One = "N4N0/One";
        internal static string Value(int index) => "N4N0/Text/Value" + index;
        // How many updates later than the pointer the sync values reach the cells: VRChat may apply the values a frame
        // or two before the pointer sent with them, which wrote each block with the next one's letters. The values go
        // through ValueLag copies, an update each, before the value the cells read (TextLate(i, ValueLag)).
        internal const int ValueLag = 2;
        internal static string TextLate(int index, int stage) => "N4N0/Text/Late" + stage + "/" + index;
        internal static string Cell(int cell) => "N4N0/Text/Cell" + cell;
        // The panel's cell properties (the text shader's _Char0 to _Char127).
        internal static string CellProperty(int cell) => "material._Char" + cell;
        // How long a change of state takes to show (the eyes morph meanwhile).
        internal const float StateBlend = .18f;

        /// <summary>
        /// How a state looks: the model's expression (its blendshapes' weights, out of 100), whether its eyes blink now and
        /// then and its mouth moves, its bob (1 for 1.1 cm at a 3.2 s pace; slow is 5.5 s) or Surprised's jump, the projector
        /// beam, and anger (the Colour layer's red).
        /// </summary>
        internal sealed class Look
        {
            public readonly Dictionary<string, float> Shapes = new Dictionary<string, float>();
            public float Bob = 1, Beam, Anger, Loud;
            public bool Blinks, Talks, Hops, Slow;

            /// <summary>A blendshape's weight, at <paramref name="pulse"/> 1 its owner's voice at its loudest (Listening's eyes widen up to <see cref="Loud"/>).</summary>
            public float Weight(string shape, float pulse)
            {
                Shapes.TryGetValue(shape, out float weight);
                return shape == "Surprised" && Loud > 0 ? Mathf.Lerp(weight, Loud, pulse) : weight;
            }
        }

        // Docs/n4n0.md's states, in their order.
        internal static readonly Look[] Looks =
        {
            // Idle: calm, a slow bob, a blink now and then.
            new Look { Blinks = true },
            // Listening: eyes a little wider, more with its owner's voice (no blink: one expression at a time).
            new Look { Shapes = { ["Surprised"] = 20 }, Loud = 45, Bob = .6f },
            // Thinking: one eye raised, the mouth aside.
            new Look { Shapes = { ["Thinking"] = 100 }, Bob = .8f },
            // Talking: the mouth moving, the beam that projects the panel.
            new Look { Talks = true, Blinks = true, Beam = 1 },
            // Sleeping (its owner is away): flat lids, a slow low bob.
            new Look { Shapes = { ["Sleeping"] = 100 }, Bob = .5f, Slow = true },
            // Happy: flat smiling eyes and an open smile.
            new Look { Shapes = { ["Happy"] = 100 }, Bob = 1.2f },
            // Annoyed: brows down, a frown, a red tint.
            new Look { Shapes = { ["Annoyed"] = 100 }, Anger = 1, Bob = .5f },
            // Surprised: tall eyes, a round mouth and a short jump.
            new Look { Shapes = { ["Surprised"] = 100 }, Hops = true },
        };

        // The anger the PC State layer hands its Colour layer: an animated animator parameter, never an avatar one (the
        // mobile N4N0's is MobileAnger, which tells its controller apart).
        internal const string Anger = "N4N0/Anger";
        // When the blinking states blink in their 9.6 s loop, and for how long.
        private static readonly float[] Blinks = { 3.1f, 7.6f };
        private const float BlinkLength = .1f;
        // The patterns' glow in the Light option's colour: how dark and how bright its brightness makes it; annoyed red.
        internal const float TintDim = .8f, TintBright = 1.2f;
        private static readonly Color AngerRed = new Color(1, .1f, .07f);

        /// <param name="walkBoost">Adds the Walk boost radial (<see cref="WalkBoost"/>, local and saved): Orbiters - N4N0's walk boost.</param>
        /// <param name="replace">The projected screen shows N4N0's menu in VR too, instead of Orbiters - N4N0's SteamVR
        /// overlay (<see cref="ScreenReplace"/>'s default). Every N4N0 has the screen (<see cref="ScreenController"/>).</param>
        /// <param name="thumbnailBytes">The bytes of each thumbnail the screen keeps, 72 or 128 (<see cref="ScreenThumbnailBytes"/>'s default).</param>
        /// <param name="light">Adds the light's parameters, layer and submenu (<see cref="LightController"/>).</param>
        /// <param name="drone">With the drone (<see cref="Drone"/>): N4N0 floating beside its wearer, its speech panel, its menu on
        /// a screen, the link card and the screen mirror. Without it none of their parameters, layers or menu entries are there.</param>
        /// <param name="designs">How many designs the hand player switches between (<see cref="PlayerDesignLayers"/>).</param>
        internal static void BuildController(GameObject root, string folder, int textSync, bool walkBoost = false, bool replace = false, int thumbnailBytes = DefaultThumbnailBytes,
            bool light = false, bool player = true, float manualRange = LightRange, bool drone = false, int designs = 1)
        {
            var controller = AnimatorController.CreateAnimatorControllerAtPath(folder + "/N4N0.controller");
            if (drone)
            {
                controller.AddParameter(new AnimatorControllerParameter { name = Visible, type = AnimatorControllerParameterType.Bool, defaultBool = true });
                controller.AddParameter(State, AnimatorControllerParameterType.Int);
                controller.AddParameter(Touch, AnimatorControllerParameterType.Bool);
                controller.AddParameter(Menu, AnimatorControllerParameterType.Bool);
                controller.AddParameter(CallMenu, AnimatorControllerParameterType.Bool);
                controller.AddParameter(CallPick, AnimatorControllerParameterType.Float);
                controller.AddParameter(TextVisible, AnimatorControllerParameterType.Bool);
                // VRChat's: how loud its owner's voice is.
                controller.AddParameter("Voice", AnimatorControllerParameterType.Float);
                controller.AddParameter(Anger, AnimatorControllerParameterType.Float);
                controller.AddParameter(Block, AnimatorControllerParameterType.Float);
                for (int i = 0; i < textSync; i++) controller.AddParameter(Value(i), AnimatorControllerParameterType.Float);
                for (int c = 0; c < Cells; c++) controller.AddParameter(Cell(c), AnimatorControllerParameterType.Float);
            }
            controller.AddParameter(Talk, AnimatorControllerParameterType.Bool);
            // Read by Orbiters - N4N0 over OSC only, as the walk boost.
            controller.AddParameter(Photo3DPeople, AnimatorControllerParameterType.Bool);
            controller.AddParameter(Photo3DWorld, AnimatorControllerParameterType.Bool);
            foreach (var button in new[] { CallGo, CallEnd }) controller.AddParameter(button, AnimatorControllerParameterType.Bool);
            controller.AddParameter(TextPointer, AnimatorControllerParameterType.Int);
            for (int i = 0; i < textSync; i++) controller.AddParameter(TextSync(i), AnimatorControllerParameterType.Float);
            // VRChat's: whether this client is its owner's.
            controller.AddParameter("IsLocal", AnimatorControllerParameterType.Bool);
            // The Light option's, which the Colour layer reads (an N4N0 without the option never sets them: white).
            controller.AddParameter(Light, AnimatorControllerParameterType.Bool);
            controller.AddParameter(LightColor, AnimatorControllerParameterType.Int);
            controller.AddParameter(new AnimatorControllerParameter { name = LightLevel, type = AnimatorControllerParameterType.Float, defaultFloat = LightLevelDefault });
            for (int stage = 1; stage <= ValueLag; stage++)
            for (int i = 0; i < textSync; i++) controller.AddParameter(TextLate(i, stage), AnimatorControllerParameterType.Float);
            controller.AddParameter(new AnimatorControllerParameter { name = One, type = AnimatorControllerParameterType.Float, defaultFloat = 1 });
            // Read by Orbiters - N4N0 over OSC only: no layer uses it.
            if (walkBoost) controller.AddParameter(WalkBoost, AnimatorControllerParameterType.Float);
            // Written by the "hit by a prop" receiver, read by Orbiters - N4N0 over OSC only.
            controller.AddParameter(PropHit, AnimatorControllerParameterType.Bool);

            if (drone)
            {
                // N4N0/Visible shows the bot; its menu (the screen, its contacts and place) opens and works without it.
                BotLayer(controller, controller.layers[0].stateMachine, light);
                ModelStates(controller, "State", Body, Hop, Anger, beam: true);
                TintLayer(controller, "Colour", Body, Anger);
                FacingLayer(controller, "Facing", Body);
                TextPanelLayer(controller, Layer(controller, "Text visible"));
                Blocks(controller, textSync);
            }
            // The hand player reads the text channel's values too, as late as the panel does.
            Text(controller, textSync, panel: drone);
            // N4N0/State reaches everyone else on 3 synced bits (screen version 18).
            if (drone) PackedLayers(controller, State);
            // The layer a new controller starts with is the bot's.
            else controller.RemoveLayer(0);

            var parameters = new List<VRCExpressionParameters.Parameter>();
            void Add(bool here, VRCExpressionParameters.Parameter parameter) { if (here) parameters.Add(parameter); }
            Add(drone, Parameter(Visible, saved: true, defaultValue: 1));
            // Local from screen version 18: its 3 bits are synced in its place (PackedLayers), set by its owner's animator.
            Add(drone, Parameter(State, synced: false, type: VRCExpressionParameters.ValueType.Int));
            // Local, but expression parameters all the same: OSC reads and sets those only.
            Add(true, Parameter(Talk, synced: false));
            Add(drone, Parameter(Touch, synced: false));
            Add(true, Parameter(Photo3DPeople, synced: false));
            Add(true, Parameter(Photo3DWorld, synced: false));
            Add(drone, Parameter(Menu, synced: false));
            Add(drone, Parameter(CallMenu, synced: false));
            Add(drone, Parameter(CallPick, synced: false, type: VRCExpressionParameters.ValueType.Float));
            Add(true, Parameter(CallGo, synced: false));
            Add(true, Parameter(CallEnd, synced: false));
            Add(drone, Parameter(TextVisible));
            foreach (var bit in PackedParameters(State)) Add(drone, bit);
            Add(true, Parameter(TextPointer, type: VRCExpressionParameters.ValueType.Int));
            for (int i = 0; i < textSync; i++) parameters.Add(Parameter(TextSync(i), type: VRCExpressionParameters.ValueType.Float));
            if (drone) ScreenController(controller, textSync, parameters, replace, thumbnailBytes);
            // The world anchor and the room its contacts are in: no part of the drone, which has its own there.
            RoomController(controller);
            WorldAnchorController(controller, parameters);
            var controls = new List<VRCExpressionsMenu.Control>();
            void Show(bool here, VRCExpressionsMenu.Control control) { if (here) controls.Add(control); }
            Show(drone, Control("Show N4N0", VRCExpressionsMenu.Control.ControlType.Toggle, Visible));
            // Opens N4N0's menu directly (the other triggers go through Orbiters - N4N0: a binding, a word, a touch).
            Show(drone, Control("Menu", VRCExpressionsMenu.Control.ControlType.Toggle, Menu));
            Show(drone, Control("Stay here", VRCExpressionsMenu.Control.ControlType.Toggle, ScreenPinned));
            Show(true, Control("Talk", VRCExpressionsMenu.Control.ControlType.Button, Talk));
            Show(true, Control("3D picture of people", VRCExpressionsMenu.Control.ControlType.Button, Photo3DPeople));
            Show(true, Control("3D picture of the world", VRCExpressionsMenu.Control.ControlType.Button, Photo3DWorld));
            Show(true, CallSubmenu(folder, contacts: drone));
            if (walkBoost)
            {
                parameters.Add(Parameter(WalkBoost, synced: false, type: VRCExpressionParameters.ValueType.Float, saved: true));
                // A radial sets its first sub-parameter; its own parameter (none here) is only on while it is open.
                var radial = Control("Walk boost", VRCExpressionsMenu.Control.ControlType.RadialPuppet, "");
                radial.subParameters = new[] { new VRCExpressionsMenu.Control.Parameter { name = WalkBoost } };
                controls.Add(radial);
            }
            if (light) LightController(controller, folder, parameters, controls, player, manualRange, drone);
            CaptureController(controller, parameters, controls, drone);
            // An N4N0 placed from a gallery release before the hand player has no player to drive (its options' controllers).
            if (player)
            {
                PlayerController(controller, parameters, controls, textSync, light);
                PlayerDesignLayers(controller, parameters, controls, designs);
            }
            else
            {
                // Without the player it is the packed layout (screen version 18): Orbiters - N4N0 counts its bits and offers no player.
                var animatorParameters = controller.parameters;
                foreach (var p in animatorParameters.Where(p => p.name == ScreenVersionParameter)) p.defaultInt = ScreenPackedLayout;
                controller.parameters = animatorParameters;
                foreach (var p in parameters.Where(p => p.name == ScreenVersionParameter)) p.defaultValue = ScreenPackedLayout;
            }
            FitActionMenu(folder, controls);
            InputParametersOf(parameters);
            if (drone)
            {
                MirrorController(controller, parameters);
                // Read by the Toolkit alone: this N4N0's wearer turned the drone on.
                parameters.Add(Parameter(Drone, synced: false, defaultValue: 1));
            }
            // The "hit by a prop" receiver's: local, no synced bit.
            parameters.Add(Parameter(PropHit, synced: false));
            Install(root, folder, controller, MenuPath, "N4N0 menu", controls, parameters.ToArray(), parameters.Select(p => p.name), MenuIcon(folder));
        }

        /// <summary>
        /// VRChat's Action Menu shows eight controls on a page, and the SDK refuses a menu with more. An N4N0 without options has
        /// eight since Stay here; its options (Walk boost, Light) go in a submenu, More, and that takes Record and the hand
        /// player along so that it fits: what a person reaches for while they stand before their menu stays on the first page
        /// (Orbiters - N4N0 opens the hand player itself).
        /// </summary>
        private static void FitActionMenu(string folder, List<VRCExpressionsMenu.Control> controls)
        {
            if (controls.Count <= VRCExpressionsMenu.MAX_CONTROLS) return;
            var options = controls.Where(c => c.name == "Walk boost" || c.name == "Light" || c.name == "Record" || c.name == "Hand player" || c.name == "Change design").ToList();
            var menu = ScriptableObject.CreateInstance<VRCExpressionsMenu>();
            menu.controls = options;
            AssetDatabase.CreateAsset(menu, AssetDatabase.GenerateUniqueAssetPath(folder + "/N4N0 more menu.asset"));
            var more = Control("More", VRCExpressionsMenu.Control.ControlType.SubMenu, "");
            more.subMenu = menu;
            controls.Insert(controls.IndexOf(options[0]), more);
            controls.RemoveAll(options.Contains);
        }

        // N4N0's own icon on its folder in the expressions menu: the N4N0 mark, aqua to lime (256 px).
        private const string MenuIconTemplate = "Packages/orbiters.toolkit/Editor/VRChat/N4N0MenuIcon.png.bytes";

        private static Texture2D MenuIcon(string folder)
        {
            string path = folder + "/N4N0 icon.png";
            CopyFile(MenuIconTemplate, path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Default; importer.sRGBTexture = true;
            importer.alphaSource = TextureImporterAlphaSource.FromInput; importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false; importer.maxTextureSize = 256; importer.wrapMode = TextureWrapMode.Clamp;
            importer.textureCompression = TextureImporterCompression.Compressed;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// <summary>
        /// N4N0 › Call (Orbiters contracts' Docs/n4n0-calls.md): the contacts on the panel, a radial choosing one, call or
        /// answer, decline or hang up. All read by Orbiters - N4N0 over OSC. Without the panel (<paramref name="contacts"/> false,
        /// no drone) contacts are chosen in Orbiters - N4N0.
        /// </summary>
        private static VRCExpressionsMenu.Control CallSubmenu(string folder, bool contacts)
        {
            var menu = ScriptableObject.CreateInstance<VRCExpressionsMenu>();
            menu.controls = new List<VRCExpressionsMenu.Control>();
            if (contacts)
            {
                var choose = Control("Choose", VRCExpressionsMenu.Control.ControlType.RadialPuppet, "");
                choose.subParameters = new[] { new VRCExpressionsMenu.Control.Parameter { name = CallPick } };
                menu.controls.Add(Control("Contacts", VRCExpressionsMenu.Control.ControlType.Button, CallMenu));
                menu.controls.Add(choose);
            }
            menu.controls.Add(Control("Call / Answer", VRCExpressionsMenu.Control.ControlType.Button, CallGo));
            menu.controls.Add(Control("Hang up", VRCExpressionsMenu.Control.ControlType.Button, CallEnd));
            AssetDatabase.CreateAsset(menu, AssetDatabase.GenerateUniqueAssetPath(folder + "/N4N0 call menu.asset"));
            var call = Control("Call", VRCExpressionsMenu.Control.ControlType.SubMenu, "");
            call.subMenu = menu;
            return call;
        }

        // An object shown while a bool is on: in "Shown" by default (N4N0), else "Hidden" (the panel).
        private static void Toggled(AnimatorController controller, AnimatorStateMachine machine, string parameter, string path)
        {
            var hidden = new AnimationClip(); Curve(hidden, path, typeof(GameObject), "m_IsActive", 0);
            var shown = new AnimationClip(); Curve(shown, path, typeof(GameObject), "m_IsActive", 1);
            var off = HeldPropRig.State(controller, machine, "Hidden", hidden);
            var on = HeldPropRig.State(controller, machine, "Shown", shown);
            machine.defaultState = parameter == Visible ? on : off;
            Transition(off, on, (parameter, AnimatorConditionMode.If, 0));
            Transition(on, off, (parameter, AnimatorConditionMode.IfNot, 0));
        }

        /// <summary>
        /// The bot, shown while <see cref="Visible"/> is on (its default): N4N0 on its tether (<see cref="StayFrame"/>: the
        /// ball, its touch, the PhysBone that carries it) and its beam towards the screen. Off hides only the bot: the light
        /// (<paramref name="light"/>) goes from N4N0 to where N4N0 rests, and
        /// the menu's screen, its contacts and its place are no part of it, so the menu opens, presses and stays where it
        /// is without the bot (the screen then hangs before the eyes alone, no beam reaching it). Before screen version
        /// <see cref="ScreenWithoutBot"/> the whole of N4N0 (<see cref="Shown"/>) turned off.
        /// </summary>
        private static void BotLayer(AnimatorController controller, AnimatorStateMachine machine, bool light)
        {
            void Lamp(AnimationClip clip, bool onN4N0)
            {
                if (!light) return;
                Curve(clip, LightPoint, typeof(VRCParentConstraint), "Sources.source0.Weight", onN4N0 ? 0 : 1);
                Curve(clip, LightPoint, typeof(VRCParentConstraint), "Sources.source1.Weight", onN4N0 ? 1 : 0);
            }
            var hidden = new AnimationClip { name = "Bot hidden" };
            Curve(hidden, StayFrame, typeof(GameObject), "m_IsActive", 0);
            Curve(hidden, ScreenObject, typeof(SkinnedMeshRenderer), "material._Beam", 0);
            Lamp(hidden, false);
            var shown = new AnimationClip { name = "Bot shown" };
            Curve(shown, StayFrame, typeof(GameObject), "m_IsActive", 1);
            Curve(shown, ScreenObject, typeof(SkinnedMeshRenderer), "material._Beam", ScreenBeamLevel);
            Lamp(shown, true);
            var off = HeldPropRig.State(controller, machine, "Hidden", hidden);
            var on = HeldPropRig.State(controller, machine, "Shown", shown);
            machine.defaultState = on;
            Transition(off, on, (Visible, AnimatorConditionMode.If, 0));
            Transition(on, off, (Visible, AnimatorConditionMode.IfNot, 0));
        }

        /// <summary>
        /// The speech panel: shown while <see cref="TextVisible"/> is on and the bot is (what N4N0 says, its beam from N4N0);
        /// the text channel keeps writing its cells (and everyone else's screen) either way.
        /// </summary>
        private static void TextPanelLayer(AnimatorController controller, AnimatorStateMachine machine)
        {
            var hidden = new AnimationClip(); Curve(hidden, Panel, typeof(GameObject), "m_IsActive", 0);
            var shown = new AnimationClip(); Curve(shown, Panel, typeof(GameObject), "m_IsActive", 1);
            var off = HeldPropRig.State(controller, machine, "Hidden", hidden);
            var on = HeldPropRig.State(controller, machine, "Shown", shown);
            machine.defaultState = off;
            Transition(off, on, (TextVisible, AnimatorConditionMode.If, 0), (Visible, AnimatorConditionMode.If, 0));
            Transition(on, off, (TextVisible, AnimatorConditionMode.IfNot, 0));
            Transition(on, off, (Visible, AnimatorConditionMode.IfNot, 0));
        }

        // ---- What N4N0 is doing ----

        /// <summary>
        /// One state for each value of N4N0/State (any other value is Idle), each entered through its intro: for half of
        /// <see cref="StateBlend"/> the old expression blends out while the intro holds the normal face, then the new one
        /// ramps in. One expression moves at a time, along its in-between frames (N4N0Installer.Model), so the face never
        /// cuts through the ball. Every state sets everything the layer animates (the model at <paramref name="body"/>,
        /// floating on <paramref name="lift"/>, its anger in <paramref name="anger"/>, and, with <paramref name="beam"/>,
        /// the panel's beam), so nothing is left behind (Write Defaults on or off). Listening widens its eyes with its
        /// owner's voice.
        /// </summary>
        private static void ModelStates(AnimatorController controller, string layer, string body, string lift, string anger, bool beam = false)
        {
            var machine = Layer(controller, layer);
            var intros = new AnimatorState[Looks.Length];
            var states = new AnimatorState[Looks.Length];
            for (int s = 0; s < Looks.Length; s++)
            {
                string name = ((N4N0State)s).ToString();
                Motion motion = ModelClip(name, Looks[s], 0, body, lift, anger, beam);
                if (Looks[s].Loud > 0)
                {
                    var voice = new BlendTree { name = name, blendType = BlendTreeType.Simple1D, blendParameter = "Voice", useAutomaticThresholds = false };
                    voice.AddChildQuietly(motion, 0);
                    voice.AddChildQuietly(ModelClip(name + " loud", Looks[s], 1, body, lift, anger, beam), 1);
                    motion = voice;
                }
                states[s] = HeldPropRig.State(controller, machine, name, motion);
                intros[s] = HeldPropRig.State(controller, machine, name + " in", IntroClip(name + " in", Looks[s], body, lift, anger, beam));
                Exit(intros[s], states[s]);
            }
            machine.defaultState = states[0];
            // From any other state or intro into a state's intro (Idle's for 0 and for any value that is no state).
            for (int to = 0; to < Looks.Length; to++)
            for (int from = 0; from < Looks.Length; from++)
            {
                if (from == to) continue;
                foreach (var source in new[] { intros[from], states[from] })
                {
                    if (to > 0) Into(source, intros[to], (State, AnimatorConditionMode.Equals, to));
                    else
                    {
                        Into(source, intros[0], (State, AnimatorConditionMode.Less, 1));
                        Into(source, intros[0], (State, AnimatorConditionMode.Greater, Looks.Length - 1));
                    }
                }
            }
        }

        // Into a state's intro, blending for its first half.
        private static void Into(AnimatorState from, AnimatorState to, params (string name, AnimatorConditionMode mode, float value)[] conditions)
        {
            var transition = Transition(from, to, conditions);
            transition.hasFixedDuration = true; transition.duration = StateBlend / 2;
        }

        // A state's intro (StateBlend long, played once): the normal face for its first half, then the state's expression
        // ramping in (no blink, no talking mouth yet); the float still, the anger and the beam as the state has them.
        private static AnimationClip IntroClip(string name, Look look, string body, string lift, string anger, bool beam)
        {
            var clip = new AnimationClip { name = name };
            void Hold(string path, Type type, string property, float value) => SetCurve(clip, path, type, property, AnimationCurve.Constant(0, StateBlend, value));
            foreach (var shape in ModelShapes)
            {
                float weight = shape == "Blink" || shape == "Talk" ? 0 : look.Weight(shape, 0);
                var ramp = new AnimationCurve(new Keyframe(0, 0), new Keyframe(StateBlend / 2, 0), new Keyframe(StateBlend, weight));
                for (int i = 0; i < ramp.length; i++)
                {
                    AnimationUtility.SetKeyLeftTangentMode(ramp, i, AnimationUtility.TangentMode.Linear);
                    AnimationUtility.SetKeyRightTangentMode(ramp, i, AnimationUtility.TangentMode.Linear);
                }
                SetCurve(clip, body, typeof(SkinnedMeshRenderer), "blendShape." + shape, ramp);
            }
            Hold("", typeof(Animator), anger, look.Anger);
            if (beam) Hold(Panel, typeof(SkinnedMeshRenderer), "material._Beam", look.Beam);
            foreach (char axis in "xyz") Hold(lift, typeof(Transform), "m_LocalPosition." + axis, 0);
            Once(clip);
            return clip;
        }

        /// <summary>
        /// A state's clip, looping whole bobs (three of 3.2 s, two of 5.5 s when slow): every blendshape's weight (the blinks
        /// and the talking mouth moving in it), the bob or Surprised's jump (which plays once), the anger and the beam.
        /// </summary>
        private static AnimationClip ModelClip(string name, Look look, float pulse, string body, string lift, string anger, bool beam)
        {
            float period = look.Slow ? 5.5f : 3.2f, length = period * (look.Slow ? 2 : 3);
            var clip = new AnimationClip { name = name };
            foreach (var shape in ModelShapes)
            {
                string property = "blendShape." + shape;
                if (shape == "Blink" && look.Blinks) SetCurve(clip, body, typeof(SkinnedMeshRenderer), property, Steps(length, 0, 100, Blinks));
                else if (shape == "Talk" && look.Talks)
                    SetCurve(clip, body, typeof(SkinnedMeshRenderer), property, Sampled(length, t => 100 * Mathf.Clamp01(.2f + .55f * Mathf.Sin(t * 17) + .35f * Mathf.Sin(t * 7.3f + 1))));
                else Curve(clip, body, typeof(SkinnedMeshRenderer), property, look.Weight(shape, pulse));
            }
            Curve(clip, "", typeof(Animator), anger, look.Anger);
            if (beam) Curve(clip, Panel, typeof(SkinnedMeshRenderer), "material._Beam", look.Beam);
            // Up 3.5 cm and back down in 0.36 s, over the bob.
            var jump = new AnimationCurve(new Keyframe(0, 0), new Keyframe(.14f, .035f), new Keyframe(.36f, 0), new Keyframe(.6f, 0));
            float bob = .22f * look.Bob * Radius;
            SetCurve(clip, lift, typeof(Transform), "m_LocalPosition.y",
                Sampled(length, t => bob * Mathf.Sin(t * 2 * Mathf.PI / period) + (look.Hops && t <= .6f ? jump.Evaluate(t) : 0)));
            foreach (char axis in "xz") Curve(clip, lift, typeof(Transform), "m_LocalPosition." + axis, 0);
            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = !look.Hops;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            return clip;
        }

        /// <summary>
        /// The patterns' glow (their emission, which the shell's material doesn't use): white while the light is off, else
        /// the light's colour, darker or brighter with its brightness; red while annoyed (<paramref name="anger"/>). One state
        /// per colour, as the Light layer's, each setting every colour the layer animates. Without the Light option its
        /// parameters stay off: white.
        /// </summary>
        private static void TintLayer(AnimatorController controller, string layer, string body, string anger)
        {
            var machine = Layer(controller, layer);
            var off = HeldPropRig.State(controller, machine, "Off", TintTree("N4N0", PatternColour, 1, body, anger));
            machine.defaultState = off;
            Enter(machine, off, (Light, AnimatorConditionMode.IfNot, 0));
            for (int i = 0; i < LightColors.Count; i++)
            {
                var (name, color) = LightColors[i];
                var level = new BlendTree { name = name, blendType = BlendTreeType.Simple1D, blendParameter = LightLevel, useAutomaticThresholds = false };
                level.AddChildQuietly(TintTree(name + " dim", Color.Lerp(color, Color.white, .35f), TintDim, body, anger), 0);
                level.AddChildQuietly(TintTree(name + " bright", Color.Lerp(color, Color.white, .35f), TintBright, body, anger), 1);
                var state = HeldPropRig.State(controller, machine, name, level);
                Enter(machine, state, (Light, AnimatorConditionMode.If, 0), (LightColor, AnimatorConditionMode.Equals, i));
                // A colour past the last is the first.
                if (i == 0) Enter(machine, state, (Light, AnimatorConditionMode.If, 0), (LightColor, AnimatorConditionMode.Greater, LightColors.Count - 1));
            }
        }

        // A glow and its annoyed red, by anger.
        private static BlendTree TintTree(string name, Color colour, float brightness, string body, string anger)
        {
            var tree = new BlendTree { name = name, blendType = BlendTreeType.Simple1D, blendParameter = anger, useAutomaticThresholds = false };
            tree.AddChildQuietly(TintClip(name, colour * brightness, body), 0);
            tree.AddChildQuietly(TintClip(name + " annoyed", Color.Lerp(colour, AngerRed, .9f) * brightness, body), 1);
            return tree;
        }

        private static AnimationClip TintClip(string name, Color glow, string body)
        {
            var clip = new AnimationClip { name = name };
            Curve(clip, body, typeof(SkinnedMeshRenderer), "material._EmissionColor.r", glow.r);
            Curve(clip, body, typeof(SkinnedMeshRenderer), "material._EmissionColor.g", glow.g);
            Curve(clip, body, typeof(SkinnedMeshRenderer), "material._EmissionColor.b", glow.b);
            Curve(clip, body, typeof(SkinnedMeshRenderer), "material._EmissionColor.a", 1);
            return clip;
        }

        /// <summary>
        /// The face (the object at <paramref name="path"/>) looks ahead, at whoever is in front; on its owner's client, at
        /// its owner's eyes.
        /// </summary>
        private static void FacingLayer(AnimatorController controller, string layer, string path)
        {
            var machine = Layer(controller, layer);
            AnimationClip Turned(string name, Quaternion turn)
            {
                var clip = new AnimationClip { name = name };
                Curve(clip, path, typeof(Transform), "m_LocalRotation.x", turn.x);
                Curve(clip, path, typeof(Transform), "m_LocalRotation.y", turn.y);
                Curve(clip, path, typeof(Transform), "m_LocalRotation.z", turn.z);
                Curve(clip, path, typeof(Transform), "m_LocalRotation.w", turn.w);
                return clip;
            }
            var ahead = HeldPropRig.State(controller, machine, "Ahead", Turned("Face ahead", Quaternion.identity));
            var owner = HeldPropRig.State(controller, machine, "At its owner", Turned("Face its owner", OwnerFacing));
            machine.defaultState = ahead;
            Transition(ahead, owner, ("IsLocal", AnimatorConditionMode.If, 0));
            Transition(owner, ahead, ("IsLocal", AnimatorConditionMode.IfNot, 0));
        }

        private static void SetCurve(AnimationClip clip, string path, Type type, string property, AnimationCurve curve) =>
            AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(path, type, property), curve);

        // A value that holds, then jumps to `shut` for BlinkLength at each blink, and back.
        private static AnimationCurve Steps(float length, float open, float shut, IEnumerable<float> blinks)
        {
            var keys = new List<Keyframe> { new Keyframe(0, open) };
            foreach (float t in blinks) { keys.Add(new Keyframe(t, shut)); keys.Add(new Keyframe(t + BlinkLength, open)); }
            keys.Add(new Keyframe(length, open));
            var curve = new AnimationCurve(keys.ToArray());
            for (int i = 0; i < curve.length; i++)
            {
                AnimationUtility.SetKeyLeftTangentMode(curve, i, AnimationUtility.TangentMode.Constant);
                AnimationUtility.SetKeyRightTangentMode(curve, i, AnimationUtility.TangentMode.Constant);
            }
            return curve;
        }

        // A value over `length`, sampled 30 times a second, straight between samples.
        private static AnimationCurve Sampled(float length, Func<float, float> value)
        {
            int count = Mathf.CeilToInt(length * 30);
            var curve = new AnimationCurve(Enumerable.Range(0, count + 1).Select(i => { float t = Mathf.Min(length, i / 30f); return new Keyframe(t, value(t)); }).ToArray());
            for (int i = 0; i < curve.length; i++)
            {
                AnimationUtility.SetKeyLeftTangentMode(curve, i, AnimationUtility.TangentMode.Linear);
                AnimationUtility.SetKeyRightTangentMode(curve, i, AnimationUtility.TangentMode.Linear);
            }
            return curve;
        }

        // A transition from any state (not to itself) that blends for StateBlend.
        private static void Enter(AnimatorStateMachine machine, AnimatorState to, params (string name, AnimatorConditionMode mode, float value)[] conditions)
        {
            var transition = machine.AddAnyStateTransition(to);
            transition.hasExitTime = false; transition.hasFixedDuration = true; transition.duration = StateBlend;
            transition.canTransitionToSelf = false;
            foreach (var condition in conditions) transition.AddCondition(condition.mode, condition.value, condition.name);
        }

        // ---- The text ----

        /// <summary>
        /// N4N0/Text/Pointer as a float (<see cref="Block"/>, for the text's blend trees): one state per block, clearing and
        /// nothing, each setting it. It is one update late (the values the text layer copies are later still).
        /// </summary>
        private static void Blocks(AnimatorController controller, int textSync)
        {
            var machine = Layer(controller, "Text block");
            AnimatorState Set(string name, float block) => HeldPropRig.State(controller, machine, name, ParameterClip(name, Block, block));
            var none = Set("None", PointerNone);
            machine.defaultState = none;
            int blocks = Cells / textSync;
            for (int p = 1; p <= blocks; p++) Jump(machine, Set("Block " + p, p), (TextPointer, AnimatorConditionMode.Equals, p));
            Jump(machine, Set("Clear", PointerClear), (TextPointer, AnimatorConditionMode.Equals, PointerClear));
            // Nothing for 0 and for any other pointer.
            Jump(machine, none, (TextPointer, AnimatorConditionMode.Less, 1));
            Jump(machine, none, (TextPointer, AnimatorConditionMode.Greater, blocks), (TextPointer, AnimatorConditionMode.Less, PointerClear));
            Jump(machine, none, (TextPointer, AnimatorConditionMode.Greater, PointerClear));
        }

        // A transition from any other state, at once.
        private static void Jump(AnimatorStateMachine machine, AnimatorState to, params (string name, AnimatorConditionMode mode, float value)[] conditions)
        {
            var transition = machine.AddAnyStateTransition(to);
            transition.hasExitTime = false; transition.duration = 0; transition.canTransitionToSelf = false;
            foreach (var condition in conditions) transition.AddCondition(condition.mode, condition.value, condition.name);
        }

        /// <summary>
        /// The panel's cells (Docs/n4n0.md, Text): sync value i of block p writes cell (p − 1) × N + i for as long as the
        /// pointer stays at p; every other cell keeps what it holds; pointer 255 clears them all. KillFrenzy Avatar Text keeps
        /// cells with Write Defaults off, but VRCFury turns a Full Controller's layers to the avatar's setting, and with Write
        /// Defaults on a cell would fall back to a space as soon as its pointer moves on. Here each cell's glyph is kept in an
        /// animator parameter (<see cref="Cell"/>) that one direct blend tree writes back every update, Write Defaults on (as
        /// VRCFury keeps direct blend trees): it holds the cell, takes the sync value while its block is pointed at, or
        /// clears, and sets the cell's material property from it. The pointer is one update late (<see cref="Block"/>) and
        /// the values it reads <see cref="ValueLag"/> updates later still (<see cref="Value"/>), so neither a new pointer
        /// nor values VRChat applied a little before their pointer write the previous block's cells with the new values.
        /// Signed values go through 1D trees between −1 and 1 (direct blend weights can't be negative). Without the panel (no
        /// drone) only the late values are kept, which the hand player's memory reads.
        /// </summary>
        private static void Text(AnimatorController controller, int textSync, bool panel)
        {
            var machine = Layer(controller, "Text");
            var tree = Hidden(new BlendTree { name = "Text", blendType = BlendTreeType.Direct });
            var children = new List<ChildMotion>();
            void Add(Motion motion) => children.Add(new ChildMotion { motion = motion, directBlendParameter = One, timeScale = 1 });
            for (int i = 0; i < textSync; i++)
            {
                string from = TextSync(i);
                for (int stage = 1; stage <= ValueLag; stage++)
                {
                    Add(Copy("Value " + i + " late " + stage, from, Clip(TextLate(i, stage), -1), Clip(TextLate(i, stage), 1)));
                    from = TextLate(i, stage);
                }
                if (panel) Add(Copy("Value " + i, from, Clip(Value(i), -1), Clip(Value(i), 1)));
            }
            int blocks = Cells / textSync;
            for (int c = 0; panel && c < Cells; c++)
            {
                int block = c / textSync + 1;
                // −127 and 127 on the panel, the ends of a glyph's float.
                var low = Hidden(new AnimationClip { name = "Cell " + c + " low" });
                Curve(low, "", typeof(Animator), Cell(c), -1); Curve(low, Panel, typeof(SkinnedMeshRenderer), CellProperty(c), -127);
                var high = Hidden(new AnimationClip { name = "Cell " + c + " high" });
                Curve(high, "", typeof(Animator), Cell(c), 1); Curve(high, Panel, typeof(SkinnedMeshRenderer), CellProperty(c), 127);
                var clear = Hidden(new AnimationClip { name = "Cell " + c + " clear" });
                Curve(clear, "", typeof(Animator), Cell(c), 0); Curve(clear, Panel, typeof(SkinnedMeshRenderer), CellProperty(c), 0);
                var keep = Copy("Cell " + c + " keeps", Cell(c), low, high);
                var write = Copy("Cell " + c + " takes value " + c % textSync, Value(c % textSync), low, high);
                // By the block: kept everywhere but at its own block (written) and at 255 (cleared).
                var cell = Hidden(new BlendTree { name = "Cell " + c, blendType = BlendTreeType.Simple1D, blendParameter = Block, useAutomaticThresholds = false });
                cell.AddChildQuietly(keep, PointerNone);
                if (block - 1 > PointerNone) cell.AddChildQuietly(keep, block - 1);
                cell.AddChildQuietly(write, block);
                if (block + 1 < PointerClear - 1) cell.AddChildQuietly(keep, block + 1);
                cell.AddChildQuietly(keep, PointerClear - 1);
                cell.AddChildQuietly(clear, PointerClear);
                Add(cell);
            }
            tree.children = children.ToArray();
            var state = HeldPropRig.State(controller, machine, "Text", tree);
            state.writeDefaultValues = true;
        }

        // A clip setting the animator parameter that holds a value or a cell.
        private static AnimationClip Clip(string parameter, float value)
        {
            var clip = Hidden(new AnimationClip { name = parameter + " = " + value });
            Curve(clip, "", typeof(Animator), parameter, value);
            return clip;
        }

        // What `low` and `high` set, as far between them as `from` is between −1 and 1.
        private static BlendTree Copy(string name, string from, Motion low, Motion high)
        {
            var tree = Hidden(new BlendTree { name = name, blendType = BlendTreeType.Simple1D, blendParameter = from, useAutomaticThresholds = false });
            tree.AddChildQuietly(low, -1);
            tree.AddChildQuietly(high, 1);
            return tree;
        }

        // The text's hundreds of motions stay out of the Project window's view of the controller.
        private static T Hidden<T>(T motion) where T : Motion
        {
            motion.hideFlags = HideFlags.HideInHierarchy;
            return motion;
        }
    }
}
