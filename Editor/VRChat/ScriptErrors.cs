using System;
using UnityEditor;
using UnityEditor.Animations;
using VRC.SDK3.Avatars.Components;

namespace Orbiters.Toolkit.Editor.VRChat
{
    /// <summary>
    /// The project's scripts do not compile, so Unity adds no behaviour to an animator state and what was asked cannot be
    /// built. The message says what to do; nothing was changed. The person's project to fix, not a fault of ours to report.
    /// </summary>
    public sealed class ScriptErrorsException : InvalidOperationException
    {
        public ScriptErrorsException() : base("The project has script errors. Fix the red errors in Unity's Console first, then try again.") { }
    }

    /// <summary>
    /// While a project has script errors, <see cref="AnimatorState.AddStateMachineBehaviour{T}"/> adds nothing and returns
    /// null. What builds a controller asks <see cref="Check"/> before it deletes or writes anything, and adds its parameter
    /// drivers through <see cref="Driver"/>.
    /// </summary>
    internal static class ScriptErrors
    {
        // Set by tests: a project with real script errors runs none.
        internal static Func<bool> Present = () => EditorUtility.scriptCompilationFailed;

        /// <summary>Stops with <see cref="ScriptErrorsException"/> when the project's scripts do not compile.</summary>
        internal static void Check()
        {
            if (Present()) throw new ScriptErrorsException();
        }

        /// <summary>A parameter driver on <paramref name="state"/>, never null.</summary>
        internal static VRCAvatarParameterDriver Driver(AnimatorState state)
        {
            var driver = state.AddStateMachineBehaviour<VRCAvatarParameterDriver>();
            if (driver != null) return driver;
            if (Present()) throw new ScriptErrorsException();
            throw new InvalidOperationException("Unity could not add a parameter driver to the animator state " + state.name + ". Restart Unity, then try again.");
        }
    }
}
