using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using VRC.Dynamics;
using VRC.SDK3.Avatars.ScriptableObjects;
using VRC.SDK3.Dynamics.Constraint.Components;
using static Orbiters.Toolkit.Editor.VRChat.HeldPropRig;
using Object = UnityEngine.Object;

namespace Orbiters.Toolkit.Editor.VRChat
{
    /// <summary>
    /// N4N0's light (Orbiters contracts' Docs/n4n0.md, the Light option on N4N0's card): N4N0 becomes a light, for a
    /// dark world or a photo. A point light under N4N0, without shadows, lit in one of eight colours at a brightness
    /// from 0 to 1; N4N0's patterns take the light's colour. Stay there leaves N4N0 (and its light) where it is in the
    /// world, a steady light, until turned off. Everyone around sees it (13 synced bits). Orbiters - N4N0 sets it from
    /// N4N0's menu, and N4N0 › Light in the expressions menu does too.
    /// </summary>
    public static partial class N4N0Installer
    {
        /// <summary>On (synced, not saved), its colour (an index of <see cref="LightColors"/>) and brightness (synced, saved).</summary>
        public const string Light = "N4N0/Light/On", LightColor = "N4N0/Light/Color", LightLevel = "N4N0/Light/Level";
        /// <summary>Synced, not saved: N4N0 stays where it is in the world (N4N0 › Light › Stay there) instead of following.</summary>
        public const string LightStay = "N4N0/Light/Stay";
        public const float LightLevelDefault = .6f;
        internal const string LightObject = Hop + "/Light";
        // How far the light reaches at ReferenceEyes (Bind scales it with the avatar), and its intensity at level 0 and 1.
        internal const float LightRange = 5f, LightDim = .15f, LightBright = 3f;

        /// <summary>The light's colours, as Orbiters - N4N0's menu names them (contracts <c>n4n0::LIGHT_COLORS</c>, sRGB).</summary>
        public static readonly IReadOnlyList<(string name, Color color)> LightColors = new[]
        {
            ("White", Srgb(255, 255, 255)), ("Warm", Srgb(255, 197, 143)), ("Sunset", Srgb(255, 128, 64)), ("Pink", Srgb(255, 105, 180)),
            ("Violet", Srgb(164, 104, 255)), ("Blue", Srgb(72, 132, 255)), ("Cyan", Srgb(64, 224, 232)), ("Green", Srgb(0, 218, 109)),
        };

        private static Color Srgb(int r, int g, int b) => new Color(r / 255f, g / 255f, b / 255f);

        /// <summary>Whether a placed N4N0 has its light.</summary>
        public static bool HasLight(Transform n4n0)
        {
            var light = n4n0 != null ? n4n0.Find(LightObject) : null;
            return light != null && light.GetComponent<UnityEngine.Light>() != null;
        }

        /// <summary>Adds the light under a placed N4N0, or takes it away (with Undo).</summary>
        internal static void SetLightObject(Transform n4n0, bool on)
        {
            var existing = n4n0.Find(LightObject);
            if (!on)
            {
                if (existing != null) Undo.DestroyObjectImmediate(existing.gameObject);
                return;
            }
            if (existing != null) return;
            var hop = n4n0.Find(Hop) ?? throw new InvalidOperationException("This N4N0 was modified: add it again.");
            var go = new GameObject("Light");
            Undo.RegisterCreatedObjectUndo(go, "N4N0 light");
            go.transform.SetParent(hop, false);
            var light = go.AddComponent<UnityEngine.Light>();
            light.type = LightType.Point;
            light.shadows = LightShadows.None;
            // A pixel light: what it lights shows it, not only the vertices nearby.
            light.renderMode = LightRenderMode.ForcePixel;
            light.color = LightColors[0].color;
            light.intensity = Mathf.Lerp(LightDim, LightBright, LightLevelDefault);
            if (HasPlayer(n4n0))
            {
                var place = go.AddComponent<VRCParentConstraint>();
                place.Sources.Add(new VRCConstraintSource(hop, 1));
                // The screen faces -Z. Equally weighted ends keep the light centred at every width.
                foreach (var end in new[] { HandScreenInstaller.Frame, HandScreenInstaller.Far })
                    place.Sources.Add(new VRCConstraintSource(n4n0.Find(PlayerRoot + "/" + end), 0, Vector3.back * .22f, Vector3.zero));
                place.IsActive = true; place.Locked = true;
                AddVideoSpill(go.transform);
            }
            FitLight(light);
            // The animator turns it on.
            go.SetActive(false);
        }

        private const string Spill = LightObject + "/Video spill";
        private static readonly string[] SpillChannels = { "_Red", "_Green", "_Blue" };

        // One small closed mesh for the receiver-independent part of the light. The screen
        // is 22 cm behind the lamp, outside the 20 cm half-depth, so the marks stay intact.
        private static void AddVideoSpill(Transform lamp)
        {
            const string path = OptionsFolder + "Video spill";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path + ".mat");
            if (material == null)
            {
                System.IO.Directory.CreateDirectory(OptionsFolder);
                AssetDatabase.ImportAsset(OptionsFolder.TrimEnd('/'));
                var shader = CopyShader("Packages/orbiters.toolkit/Editor/VRChat/N4N0PlayerSpill.shader.txt", path + ".shader");
                material = new Material(shader) { name = "Video spill" };
                AssetDatabase.CreateAsset(material, path + ".mat");
            }
            var spill = Child(lamp, "Video spill");
            spill.gameObject.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Sphere.fbx");
            var renderer = spill.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            renderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            renderer.enabled = false;
        }

        // As far as N4N0 is large: the light's range never scales with its object.
        private static void FitLight(UnityEngine.Light light)
        {
            float size = Mathf.Abs(light.transform.lossyScale.x);
            light.range = LightRange * size;
            // Bind scales the companion to the avatar's eyes. The player and its
            // constraint offsets stay in metres. Sphere.fbx has unit radius.
            var spill = light.transform.Find("Video spill");
            if (spill == null) return;
            Undo.RecordObject(spill, "Fit N4N0");
            spill.localScale = new Vector3(.45f, .31f, .20f) / Mathf.Max(size, 1e-4f);
        }

        /// <summary>Fits a placed N4N0's light to how large Bind made it.</summary>
        private static void FitLight(Transform n4n0)
        {
            var light = n4n0.Find(LightObject)?.GetComponent<UnityEngine.Light>();
            if (light == null) return;
            Undo.RecordObject(light, "Fit N4N0");
            FitLight(light);
        }

        /// <summary>
        /// The light's parameters, its layer and the N4N0 › Light submenu: on, a brightness radial and the colours. One state
        /// per colour, its brightness a blend of a dim and a bright clip; each state sets everything the layer animates (the
        /// light's object, colour and intensity), off included, so any Write Defaults leave nothing behind.
        /// </summary>
        private static void LightController(AnimatorController controller, string folder, List<VRCExpressionParameters.Parameter> parameters, List<VRCExpressionsMenu.Control> controls, bool player)
        {
            var machine = Layer(controller, "Light");
            var off = new AnimationClip { name = "Light off" };
            Curve(off, LightObject, typeof(GameObject), "m_IsActive", 0);
            var dark = HeldPropRig.State(controller, machine, "Off", off);
            machine.defaultState = dark;
            if (player) PlayerLamp(controller, machine, dark, parameters);
            else Enter(machine, dark, (Light, AnimatorConditionMode.IfNot, 0));
            for (int i = 0; i < LightColors.Count; i++)
            {
                var (name, color) = LightColors[i];
                var tree = new BlendTree { name = name, blendType = BlendTreeType.Simple1D, blendParameter = LightLevel, useAutomaticThresholds = false };
                var dim = LightClip(name + " dim", color, LightDim);
                var bright = LightClip(name + " bright", color, LightBright);
                if (player) { PlaceLamp(dim, false); PlaceLamp(bright, false); }
                tree.AddChildQuietly(dim, 0);
                tree.AddChildQuietly(bright, 1);
                var state = HeldPropRig.State(controller, machine, name, tree);
                // Restore the actual bound range, including the scale of this avatar.
                if (player) state.writeDefaultValues = true;
                Enter(machine, state, (Light, AnimatorConditionMode.If, 0), (LightColor, AnimatorConditionMode.Equals, i));
                // A colour past the last is the first.
                if (i == 0) Enter(machine, state, (Light, AnimatorConditionMode.If, 0), (LightColor, AnimatorConditionMode.Greater, LightColors.Count - 1));
            }

            parameters.Add(Parameter(Light));
            // The colour stays saved, local from screen version 18: its 3 bits are synced in its place (PackedLayers).
            parameters.Add(Parameter(LightColor, synced: false, type: VRCExpressionParameters.ValueType.Int, saved: true));
            parameters.AddRange(PackedParameters(LightColor));
            PackedLayers(controller, LightColor);
            parameters.Add(Parameter(LightLevel, type: VRCExpressionParameters.ValueType.Float, saved: true, defaultValue: LightLevelDefault));
            parameters.Add(Parameter(LightStay));

            // Stay there: N4N0's stay frame frozen in the world (each client where it sees N4N0 then), following again after.
            controller.AddParameter(LightStay, AnimatorControllerParameterType.Bool);
            var stays = Layer(controller, "Light stay");
            AnimationClip Frozen(string name, bool on)
            {
                var clip = new AnimationClip { name = name };
                Curve(clip, StayFrame, typeof(VRCParentConstraint), "FreezeToWorld", on ? 1 : 0);
                return clip;
            }
            var following = HeldPropRig.State(controller, stays, "Following", Frozen("N4N0 following", false));
            var staying = HeldPropRig.State(controller, stays, "Staying", Frozen("N4N0 staying", true));
            stays.defaultState = following;
            Transition(following, staying, (LightStay, AnimatorConditionMode.If, 0));
            Transition(staying, following, (LightStay, AnimatorConditionMode.IfNot, 0));

            var colours = ScriptableObject.CreateInstance<VRCExpressionsMenu>();
            colours.controls = LightColors.Select((c, i) =>
            {
                var toggle = Control(c.name, VRCExpressionsMenu.Control.ControlType.Toggle, LightColor);
                toggle.value = i;
                return toggle;
            }).ToList();
            AssetDatabase.CreateAsset(colours, AssetDatabase.GenerateUniqueAssetPath(folder + "/N4N0 light colours.asset"));
            var colourMenu = Control("Colour", VRCExpressionsMenu.Control.ControlType.SubMenu, "");
            colourMenu.subMenu = colours;
            // A radial sets its first sub-parameter; its own parameter (none here) is only on while it is open.
            var brightness = Control("Brightness", VRCExpressionsMenu.Control.ControlType.RadialPuppet, "");
            brightness.subParameters = new[] { new VRCExpressionsMenu.Control.Parameter { name = LightLevel } };
            var menu = ScriptableObject.CreateInstance<VRCExpressionsMenu>();
            menu.controls = new List<VRCExpressionsMenu.Control>
            {
                Control("Light", VRCExpressionsMenu.Control.ControlType.Toggle, Light), brightness, colourMenu,
                Control("Stay there", VRCExpressionsMenu.Control.ControlType.Toggle, LightStay),
            };
            AssetDatabase.CreateAsset(menu, AssetDatabase.GenerateUniqueAssetPath(folder + "/N4N0 light menu.asset"));
            var light = Control("Light", VRCExpressionsMenu.Control.ControlType.SubMenu, "");
            light.subMenu = menu;
            controls.Add(light);
        }

        // The optional lamp does both jobs. Its own switch wins, including Stay there.
        internal static readonly string[] PlayerRgb = { "N4N0/Player/Red", "N4N0/Player/Green", "N4N0/Player/Blue" };
        private static string Remote(int i) => PlayerRgb[i] + "Remote";
        private static string Smoothed(int i) => PlayerRgb[i] + "Smooth";

        private static void PlayerLamp(AnimatorController controller, AnimatorStateMachine machine, AnimatorState dark,
            List<VRCExpressionParameters.Parameter> parameters)
        {
            // Wearer reads local OSC. The remote observer receives the colour in the player
            // memory and eases toward it every animator update, even between sync packets.
            var filter = Layer(controller, "Player light colour");
            for (int i = 0; i < 3; i++)
            {
                parameters.Add(Parameter(PlayerRgb[i], synced: false, type: VRCExpressionParameters.ValueType.Float));
                controller.AddParameter(PlayerRgb[i], AnimatorControllerParameterType.Float);
                controller.AddParameter(Smoothed(i), AnimatorControllerParameterType.Float);
            }
            AnimatorState Smooth(bool local)
            {
                var parts = new List<ChildMotion>();
                void Add(int i, string weight, float value) => parts.Add(new ChildMotion
                {
                    directBlendParameter = weight, timeScale = 1,
                    motion = ParameterClip("Player glow " + weight, Smoothed(i), value)
                });
                float step = local ? .12f : .03f;
                for (int i = 0; i < 3; i++)
                {
                    Add(i, Smoothed(i), 1 - step);
                    Add(i, local ? PlayerRgb[i] : Remote(i), step);
                }
                var tree = new BlendTree { name = "Player glow", blendType = BlendTreeType.Direct, children = parts.ToArray() };
                var state = HeldPropRig.State(controller, filter, local ? "Here" : "Nearby", tree);
                state.writeDefaultValues = true;
                return state;
            }
            var here = Smooth(true);
            var nearby = Smooth(false);
            filter.defaultState = nearby;
            Transition(nearby, here, ("IsLocal", AnimatorConditionMode.If, 0));
            Transition(here, nearby, ("IsLocal", AnimatorConditionMode.IfNot, 0));

            var channels = new List<ChildMotion>();
            var constant = LightClip("Player light", Color.black, .65f);
            PlaceLamp(constant, true);
            channels.Add(new ChildMotion { directBlendParameter = One, motion = constant, timeScale = 1 });
            for (int i = 0; i < 3; i++)
            {
                var clip = new AnimationClip { name = "Player " + "rgb"[i] };
                Curve(clip, LightObject, typeof(UnityEngine.Light), "m_Color." + "rgb"[i], 1);
                Curve(clip, Spill, typeof(MeshRenderer), "material." + SpillChannels[i], 1);
                channels.Add(new ChildMotion { directBlendParameter = Smoothed(i), timeScale = 1, motion = clip });
            }
            var glow = HeldPropRig.State(controller, machine, "Video", new BlendTree
                { name = "Video", blendType = BlendTreeType.Direct, children = channels.ToArray() });
            glow.writeDefaultValues = true;
            for (int i = 0; i < 3; i++)
                Jump(machine, glow, (Light, AnimatorConditionMode.IfNot, 0), (PlayerOpen, AnimatorConditionMode.If, 0),
                    (Smoothed(i), AnimatorConditionMode.Greater, .005f));
            Jump(machine, dark, (Light, AnimatorConditionMode.IfNot, 0), (PlayerOpen, AnimatorConditionMode.IfNot, 0));
            Jump(machine, dark, (Light, AnimatorConditionMode.IfNot, 0), (Smoothed(0), AnimatorConditionMode.Less, .003f),
                (Smoothed(1), AnimatorConditionMode.Less, .003f), (Smoothed(2), AnimatorConditionMode.Less, .003f));
        }

        private static void PlaceLamp(AnimationClip clip, bool player)
        {
            for (int i = 0; i < 3; i++)
                Curve(clip, LightObject, typeof(VRCParentConstraint), "Sources.source" + i + ".Weight",
                    player ? (i == 0 ? 0 : .5f) : (i == 0 ? 1 : 0));
            Curve(clip, Spill, typeof(MeshRenderer), "m_Enabled", player ? 1 : 0);
            foreach (var channel in SpillChannels) Curve(clip, Spill, typeof(MeshRenderer), "material." + channel, 0);
            if (player) Curve(clip, LightObject, typeof(UnityEngine.Light), "m_Range", 1.65f);
        }

        // The light on, in a colour at an intensity (N4N0's patterns take the colour in the Colour layer).
        private static AnimationClip LightClip(string name, Color color, float intensity)
        {
            var clip = new AnimationClip { name = name };
            Curve(clip, LightObject, typeof(GameObject), "m_IsActive", 1);
            Curve(clip, LightObject, typeof(UnityEngine.Light), "m_Color.r", color.r);
            Curve(clip, LightObject, typeof(UnityEngine.Light), "m_Color.g", color.g);
            Curve(clip, LightObject, typeof(UnityEngine.Light), "m_Color.b", color.b);
            Curve(clip, LightObject, typeof(UnityEngine.Light), "m_Color.a", 1);
            Curve(clip, LightObject, typeof(UnityEngine.Light), "m_Intensity", intensity);
            return clip;
        }

    }
}
