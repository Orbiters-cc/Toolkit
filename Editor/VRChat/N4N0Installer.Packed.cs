using System.Collections.Generic;
using System.Linq;
using UnityEditor.Animations;
using UnityEngine;
using VRC.SDK3.Avatars.Components;
using VRC.SDK3.Avatars.ScriptableObjects;
using static Orbiters.Toolkit.Editor.VRChat.HeldPropRig;

namespace Orbiters.Toolkit.Editor.VRChat
{
    /// <summary>
    /// Small numbers sent on as few synced bits as they need (screen version <see cref="ScreenPackedLayout"/>). VRChat syncs
    /// every Int on 8 bits; <see cref="State"/> has 8 values and <see cref="LightColor"/> 8 colours, 3 bits each. The number
    /// stays an expression parameter of its own, local (Orbiters - N4N0 and the Action Menu set it as before, over OSC or a
    /// toggle), and its owner's animator copies it onto 3 synced bools (<see cref="PackedBit"/>), one parameter driver for
    /// all three, so they change in one update and reach everyone else together. Everyone else's animator puts the number
    /// back from them, so every layer reading it reads it as before, a frame later.
    /// </summary>
    public static partial class N4N0Installer
    {
        /// <summary>
        /// The first screen version whose avatar carries N4N0's smaller synced set: <see cref="State"/> and
        /// <see cref="LightColor"/> on 3 synced bits each, and the screen's place and size for everyone else through the
        /// text channel (<see cref="PlacePointers"/>) instead of five synced parameters.
        /// </summary>
        public const int ScreenPackedLayout = 18;

        /// <summary>How many bits a packed number takes: State's 8 states, the light's 8 colours.</summary>
        internal const int PackedBits = 3;

        /// <summary>
        /// The synced bool that carries bit <paramref name="bit"/> of <paramref name="name"/>. A sibling, never a child
        /// (<c>N4N0/StateBit0</c>, not <c>N4N0/State/Bit0</c>): VRChat's OSCQuery tree turns a parameter with children into a
        /// folder and drops the parameter itself.
        /// </summary>
        public static string PackedBit(string name, int bit) => name + "Bit" + bit;

        /// <summary>The synced bools of <paramref name="name"/>, lowest bit first.</summary>
        internal static IEnumerable<string> PackedBitsOf(string name) => Enumerable.Range(0, PackedBits).Select(b => PackedBit(name, b));

        /// <summary>
        /// <paramref name="name"/> (an Int the controller has) sent on <see cref="PackedBits"/> synced bools: two layers, the
        /// owner's (bits from the number; a value past the highest goes as 0, which every reader takes as the first) and
        /// everyone else's (the number from the bits).
        /// </summary>
        internal static void PackedLayers(AnimatorController controller, string name)
        {
            foreach (var bit in PackedBitsOf(name))
                if (!controller.parameters.Any(p => p.name == bit)) controller.AddParameter(bit, AnimatorControllerParameterType.Bool);
            if (!controller.parameters.Any(p => p.name == "IsLocal")) controller.AddParameter("IsLocal", AnimatorControllerParameterType.Bool);
            int values = 1 << PackedBits;

            var send = Layer(controller, name + " sent");
            var idle = HeldPropRig.State(controller, send, "Waiting", Empty(name + " waiting"));
            send.defaultState = idle;
            var owner = ("IsLocal", AnimatorConditionMode.If, 0f);
            for (int v = 0; v < values; v++)
            {
                var state = HeldPropRig.State(controller, send, v.ToString(), Empty(name + " sends " + v));
                DriveBits(state, name, v, localOnly: true);
                Jump(send, state, owner, (name, AnimatorConditionMode.Equals, v));
                if (v == 0)
                {
                    Jump(send, state, owner, (name, AnimatorConditionMode.Greater, values - 1));
                    Jump(send, state, owner, (name, AnimatorConditionMode.Less, 0));
                }
            }

            var take = Layer(controller, name + " taken");
            var waiting = HeldPropRig.State(controller, take, "Waiting", Empty(name + " waits"));
            take.defaultState = waiting;
            var others = ("IsLocal", AnimatorConditionMode.IfNot, 0f);
            for (int v = 0; v < values; v++)
            {
                var state = HeldPropRig.State(controller, take, v.ToString(), Empty(name + " takes " + v));
                var driver = state.AddStateMachineBehaviour<VRCAvatarParameterDriver>();
                // Everyone else's client: the number from the bits (a driver that must run where its owner is not).
                driver.localOnly = false;
                driver.parameters.Add(new VRC.SDKBase.VRC_AvatarParameterDriver.Parameter { name = name, value = v });
                var conditions = new List<(string, AnimatorConditionMode, float)> { others };
                for (int b = 0; b < PackedBits; b++)
                    conditions.Add((PackedBit(name, b), ((v >> b) & 1) == 1 ? AnimatorConditionMode.If : AnimatorConditionMode.IfNot, 0f));
                Jump(take, state, conditions.ToArray());
            }
        }

        /// <summary>The synced bools of a packed number, in place of the number's own synced Int.</summary>
        internal static IEnumerable<VRCExpressionParameters.Parameter> PackedParameters(string name) =>
            PackedBitsOf(name).Select(bit => Parameter(bit));

        private static void DriveBits(AnimatorState state, string name, int value, bool localOnly)
        {
            var driver = state.AddStateMachineBehaviour<VRCAvatarParameterDriver>();
            driver.localOnly = localOnly;
            for (int b = 0; b < PackedBits; b++)
                driver.parameters.Add(new VRC.SDKBase.VRC_AvatarParameterDriver.Parameter { name = PackedBit(name, b), value = (value >> b) & 1 });
        }

        // A state that animates nothing (its driver does the work).
        private static AnimationClip Empty(string name) => Hidden(new AnimationClip { name = name });
    }
}
