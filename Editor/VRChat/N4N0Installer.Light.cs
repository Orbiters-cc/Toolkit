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
    /// N4N0's light (Orbiters contracts' Docs/n4n0.md, the Light option on N4N0's card): a light beside its wearer's head, for
    /// a dark world or a photo. A point light without shadows, lit in one of eight colours at a brightness from 0 to 1; with the
    /// drone (<see cref="Drone"/>) it is where N4N0 floats, and N4N0's patterns take its colour. Stay there leaves it (and N4N0)
    /// where it is in the world, a steady light, until turned off. Everyone around sees it (13 synced bits). Orbiters - N4N0 sets
    /// it from its menu, and N4N0 › Light in the expressions menu does too. The hand player's video lights its surroundings
    /// with the same light, so it is no part of the drone: hidden or left out, the drone takes no light with it.
    /// </summary>
    public static partial class N4N0Installer
    {
        /// <summary>On (synced, not saved), its colour (an index of <see cref="LightColors"/>) and brightness (synced, saved).</summary>
        public const string Light = "N4N0/Light/On", LightColor = "N4N0/Light/Color", LightLevel = "N4N0/Light/Level";
        /// <summary>Synced, not saved: the light, and N4N0 with it, stays where it is in the world (N4N0 › Light › Stay there) instead of following.</summary>
        public const string LightStay = "N4N0/Light/Stay";
        public const float LightLevelDefault = .6f;
        internal const string LightObject = Shown + "/Light";
        // Where the light is beside its wearer: a frame at the head's rest carried by the hips, as Stay (the light's own, which its
        // layer freezes in the world), the drone's place in it, and with the drone a point that is on N4N0 while it shows.
        internal const string LightPlace = Shown + "/Light place", LightRest = LightPlace + "/Rest", LightPoint = LightPlace + "/Point";
        // Before Toolkit 0.5.34 the light hung under the floating N4N0, and went out with it.
        internal const string LightOnTheDrone = Hop + "/Light";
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
            return n4n0 != null && new[] { LightObject, LightOnTheDrone }.Select(n4n0.Find).Any(t => t != null && t.GetComponent<UnityEngine.Light>() != null);
        }

        // Whether the light's objects are this version's for an N4N0 with or without the drone.
        private static bool LightSet(Transform n4n0, bool on, bool drone)
        {
            if (!on) return !HasLight(n4n0);
            var light = n4n0.Find(LightObject);
            return light != null && light.GetComponent<UnityEngine.Light>() != null && n4n0.Find(LightRest) != null && n4n0.Find(LightPoint) != null == drone;
        }

        /// <summary>
        /// Adds the light to a placed N4N0, or takes it away (with Undo). With the <paramref name="drone"/> it is on N4N0 while it
        /// shows, and beside its wearer's head, where N4N0 would be, while it is hidden.
        /// </summary>
        internal static void SetLightObject(Transform n4n0, bool on, bool drone)
        {
            if (LightSet(n4n0, on, drone)) return;
            foreach (var path in new[] { LightOnTheDrone, LightObject, LightPlace })
            {
                var existing = n4n0.Find(path);
                if (existing != null) Undo.DestroyObjectImmediate(existing.gameObject);
            }
            if (!on) return;
            var shown = n4n0.Find(Shown);
            var head = n4n0.Find(Head);
            var hop = n4n0.Find(Hop);
            // An N4N0 from before the hips' frame hangs from its head.
            var rest = n4n0.Find(HipsAnchor) ?? head;
            if (shown == null || head == null || drone && hop == null) throw new InvalidOperationException("This N4N0 was modified: add it again.");
            VRCParentConstraint Follow(Transform at, params Transform[] sources)
            {
                var follow = at.gameObject.AddComponent<VRCParentConstraint>();
                for (int i = 0; i < sources.Length; i++) follow.Sources.Add(new VRCConstraintSource(sources[i], i == sources.Length - 1 ? 1 : 0, Vector3.zero, Vector3.zero));
                follow.IsActive = true; follow.Locked = true;
                return follow;
            }
            var frame = Child(shown, "Light place");
            Undo.RegisterCreatedObjectUndo(frame.gameObject, "N4N0 light");
            Follow(frame, rest);
            var place = Child(frame, "Rest");
            // On N4N0 while it shows, at its rest while it is hidden (BotLayer).
            if (drone)
            {
                var point = Child(frame, "Point");
                Follow(point, place, hop);
                place = point;
            }
            var go = new GameObject("Light");
            Undo.RegisterCreatedObjectUndo(go, "N4N0 light");
            go.transform.SetParent(shown, false);
            var light = go.AddComponent<UnityEngine.Light>();
            light.type = LightType.Point;
            light.shadows = LightShadows.None;
            // A pixel light: what it lights shows it, not only the vertices nearby.
            light.renderMode = LightRenderMode.ForcePixel;
            light.color = LightColors[0].color;
            light.intensity = Mathf.Lerp(LightDim, LightBright, LightLevelDefault);
            var held = Follow(go.transform, place);
            if (HasPlayer(n4n0))
            {
                // The screen faces -Z. Equally weighted ends keep the light centred at every width.
                foreach (var end in new[] { HandScreenInstaller.Frame, HandScreenInstaller.Far })
                    held.Sources.Add(new VRCConstraintSource(n4n0.Find(PlayerRoot + "/" + end), 0, Vector3.back * VideoOffset, Vector3.zero));
                AddVideoSpill(go.transform);
            }
            FitLight(n4n0, light);
            // The animator turns it on.
            go.SetActive(false);
        }

        private const string Spill = LightObject + "/Video spill";
        private static readonly string[] SpillChannels = { "_Red", "_Green", "_Blue" };

        // The player faces -Z. Place the light just in front of the picture so it
        // illuminates the viewer from the screen's direction and matches the manual
        // lamp's room reach on dark floors and walls. The video colour is gamma-encoded
        // for Unity's linear pipeline so 100% strength lights dark rooms cleanly and
        // 200% stays twice as strong without clipping.
        private const float VideoOffset = .06f, VideoRange = 5.5f, VideoIntensity = 4.0f;

        // A single mesh and material. Nested shells let the depth buffer attenuate
        // the colour with distance even in worlds without a camera depth texture.
        private static Mesh SpillMesh(string path)
        {
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh != null) return mesh;
            const int layers = 8, slices = 16, rings = 8;
            var vertices = new List<Vector3>();
            var shells = new List<Vector4>();
            var triangles = new List<int>();
            for (int layer = 0; layer < layers; layer++)
            {
                float t = layer / (layers - 1f);
                var radius = new Vector3(.38f + .55f * t, .45f + .39f * t, .12f + .44f * t);
                // Stagger the near edges to avoid a single bright line across the floor.
                float center = VideoOffset - (.02f + .06f * (1 - t)) - radius.z;
                int start = vertices.Count;
                void Add(Vector3 normal)
                {
                    vertices.Add(Vector3.forward * center + Vector3.Scale(normal, radius));
                    // Alternate the diffuse and exposure passes. The sign is a flag,
                    // so no extra vertex stream or material slot is needed.
                    shells.Add(new Vector4((layer % 2 == 0 ? 1f : -1f) / radius.x, 1 / radius.y, 1 / radius.z, center));
                }
                Add(Vector3.forward);
                for (int ring = 1; ring < rings; ring++)
                {
                    float angle = Mathf.PI * ring / rings;
                    for (int slice = 0; slice < slices; slice++)
                    {
                        float azimuth = 2 * Mathf.PI * slice / slices;
                        Add(new Vector3(Mathf.Cos(azimuth) * Mathf.Sin(angle), Mathf.Sin(azimuth) * Mathf.Sin(angle), Mathf.Cos(angle)));
                    }
                }
                int end = vertices.Count;
                Add(Vector3.back);
                for (int slice = 0; slice < slices; slice++)
                {
                    int a = start + 1 + slice, b = start + 1 + (slice + 1) % slices;
                    triangles.AddRange(new[] { start, a, b });
                    for (int ring = 1; ring < rings - 1; ring++, a += slices, b += slices)
                        triangles.AddRange(new[] { a, a + slices, b, b, a + slices, b + slices });
                    triangles.AddRange(new[] { a, end, b });
                }
            }
            mesh = new Mesh { name = "Video spill" };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, shells);
            mesh.SetTriangles(triangles, 0);
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        private static void AddVideoSpill(Transform lamp)
        {
            const string path = OptionsFolder + "Video surface light";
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
            spill.gameObject.AddComponent<MeshFilter>().sharedMesh = SpillMesh(path + ".asset");
            var renderer = spill.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            renderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            renderer.enabled = false;
        }

        // As far, and as far beside the eyes, as Bind made N4N0 large (its head's scale): the light's range never scales with
        // its object. The player and its constraint offsets stay in metres, and the video's glow with them.
        private static void FitLight(Transform n4n0, UnityEngine.Light light)
        {
            var head = n4n0.Find(Head);
            light.range = LightRange * Mathf.Abs(head.lossyScale.x);
            var place = n4n0.Find(LightPlace);
            var rest = n4n0.Find(LightRest);
            Undo.RecordObjects(new Object[] { place, rest, light.transform }, "Fit N4N0");
            place.localScale = head.localScale;
            place.SetPositionAndRotation(head.position, head.rotation);
            var eyes = n4n0.Find(Gaze);
            rest.localPosition = (eyes != null ? eyes.localPosition : DefaultEyes) + N4N0FromEyes;
            light.transform.SetPositionAndRotation(rest.position, rest.rotation);
            var spill = light.transform.Find("Video spill");
            if (spill == null) return;
            Undo.RecordObject(spill, "Fit N4N0");
            spill.localScale = Vector3.one / Mathf.Max(Mathf.Abs(light.transform.lossyScale.x), 1e-4f);
        }

        /// <summary>Fits a placed N4N0's light to how large Bind made it.</summary>
        internal static void FitLight(Transform n4n0)
        {
            var light = n4n0.Find(LightObject)?.GetComponent<UnityEngine.Light>();
            if (light == null) return;
            Undo.RecordObject(light, "Fit N4N0");
            float previous = light.range;
            FitLight(n4n0, light);
            if (previous != light.range && HasPlayer(n4n0))
            {
                var options = OptionsOf(n4n0);
                ApplyOptions(n4n0, options.textSync, options.walkBoost, options.replace, options.thumbnailBytes, true, HasDrone(n4n0), refit: true, DesignsOf(n4n0).Count);
            }
        }

        /// <summary>
        /// The light's parameters, its layer and the N4N0 › Light submenu: on, a brightness radial and the colours. One state
        /// per colour, its brightness a blend of a dim and a bright clip; each state sets everything the layer animates (the
        /// light's object, colour and intensity), off included, so any Write Defaults leave nothing behind.
        /// </summary>
        private static void LightController(AnimatorController controller, string folder, List<VRCExpressionParameters.Parameter> parameters, List<VRCExpressionsMenu.Control> controls, bool player, float manualRange, bool drone)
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
                if (player)
                {
                    // A shared controller can mix Write Defaults on and off. Explicitly
                    // set both ranges so a paused video cannot shorten the manual lamp.
                    PlaceLamp(dim, false, manualRange);
                    PlaceLamp(bright, false, manualRange);
                }
                tree.AddChildQuietly(dim, 0);
                tree.AddChildQuietly(bright, 1);
                var state = HeldPropRig.State(controller, machine, name, tree);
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

            // Stay there: the light's frame frozen in the world (each client where it sees the light then), following again
            // after; and N4N0's own with the drone, whose light is on N4N0 while it shows.
            controller.AddParameter(LightStay, AnimatorControllerParameterType.Bool);
            var stays = Layer(controller, "Light stay");
            AnimationClip Frozen(string name, bool on)
            {
                var clip = new AnimationClip { name = name };
                Curve(clip, LightPlace, typeof(VRCParentConstraint), "FreezeToWorld", on ? 1 : 0);
                if (drone) Curve(clip, StayFrame, typeof(VRCParentConstraint), "FreezeToWorld", on ? 1 : 0);
                return clip;
            }
            var following = HeldPropRig.State(controller, stays, "Following", Frozen("Light following", false));
            var staying = HeldPropRig.State(controller, stays, "Staying", Frozen("Light staying", true));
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
            var constant = new AnimationClip { name = "Player light" };
            Curve(constant, LightObject, typeof(GameObject), "m_IsActive", 1);
            Curve(constant, LightObject, typeof(UnityEngine.Light), "m_Color.a", 1);
            Curve(constant, LightObject, typeof(UnityEngine.Light), "m_Intensity", VideoIntensity);
            PlaceLamp(constant, true, VideoRange);
            channels.Add(new ChildMotion { directBlendParameter = One, motion = constant, timeScale = 1 });
            // Unity converts animated Light.color from sRGB to linear (c^2.2), which crushes
            // mid-level 100% video RGB in dim rooms. Pre-encode each channel to sRGB so physical
            // light output stays proportional to the smoothed RGB and preserves hue.
            float[] stops = { 0f, .05f, .15f, .35f, .65f, 1f };
            for (int i = 0; i < 3; i++)
            {
                char ch = "rgb"[i];
                var colourTree = new BlendTree
                {
                    name = "Player colour " + ch,
                    blendType = BlendTreeType.Simple1D,
                    blendParameter = Smoothed(i),
                    useAutomaticThresholds = false,
                };
                foreach (float t in stops)
                {
                    var stopClip = new AnimationClip { name = $"Player {ch} {Mathf.RoundToInt(t * 100)}" };
                    Curve(stopClip, LightObject, typeof(UnityEngine.Light), "m_Color." + ch, Mathf.LinearToGammaSpace(t));
                    colourTree.AddChildQuietly(stopClip, t);
                }
                channels.Add(new ChildMotion { directBlendParameter = One, timeScale = 1, motion = colourTree });

                var spillClip = new AnimationClip { name = "Player spill " + ch };
                Curve(spillClip, Spill, typeof(MeshRenderer), "material." + SpillChannels[i], 1);
                channels.Add(new ChildMotion { directBlendParameter = Smoothed(i), timeScale = 1, motion = spillClip });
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

        private static void PlaceLamp(AnimationClip clip, bool player, float range)
        {
            for (int i = 0; i < 3; i++)
                Curve(clip, LightObject, typeof(VRCParentConstraint), "Sources.source" + i + ".Weight",
                    player ? (i == 0 ? 0 : .5f) : (i == 0 ? 1 : 0));
            Curve(clip, Spill, typeof(MeshRenderer), "m_Enabled", player ? 1 : 0);
            foreach (var channel in SpillChannels) Curve(clip, Spill, typeof(MeshRenderer), "material." + channel, 0);
            Curve(clip, LightObject, typeof(UnityEngine.Light), "m_Range", range);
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
