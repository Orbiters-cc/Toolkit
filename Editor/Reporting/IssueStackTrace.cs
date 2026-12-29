using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace Orbiters.Toolkit.Editor
{
    /// <summary>
    /// Reads the stack traces log handlers get, frame by frame: Unity's own lines ("Ns.Type:Method () (at file:12)"),
    /// "Full" stack traces (native frames and "0x… (Mono JIT Code) [file:12] Ns.Type:Method ()") and System.Diagnostics'
    /// ("at Ns.Type.Method () in file:line 12"). Says which code a log belongs to and whether a test logged it.
    /// </summary>
    internal static class IssueStackTrace
    {
        // Unity's logging itself, above the code that logged.
        private static readonly string[] LoggingFrames =
        {
            "UnityEngine.Debug", "UnityEngine.Logger", "UnityEngine.DebugLogHandler", "UnityEngine.StackTraceUtility",
            "UnityEngine.Application:CallLogCallback", "UnityEngine.Application.CallLogCallback", "System.Diagnostics.StackTrace",
            "System.Environment"
        };

        // A log made on purpose: Debug.Log and its kin, an assertion, or a stack trace text an Orbiters tool made itself.
        private static readonly string[] ExplicitLoggingFrames =
        {
            "UnityEngine.Debug", "UnityEngine.Logger", "UnityEngine.DebugLogHandler", "(wrapper managed-to-native) UnityEngine.DebugLogHandler",
            "UnityEngine.Assertions", "System.Diagnostics.StackTrace", "System.Environment"
        };

        // Above every log's first frame: where Unity took the stack trace, and the callback that handed it over.
        private static readonly string[] CaptureFrames =
        {
            "UnityEngine.StackTraceUtility", "UnityEngine.Application:CallLogCallback", "UnityEngine.Application.CallLogCallback"
        };

        // The .NET and Unity frameworks: an exception thrown in them belongs to the code that called them.
        private static readonly string[] FrameworkFrames =
        {
            "System.", "Mono.", "Microsoft.", "UnityEngine.", "UnityEditor.", "UnityEngineInternal.", "UnityEditorInternal.", "Unity.",
            "Newtonsoft.", "(wrapper"
        };

        // Orbiters Toolkit works for the tool that called it: what it logs or throws belongs to that tool.
        private const string SharedNamespace = "Orbiters.Toolkit.";

        private static readonly string[] TestFrameworks =
        {
            "NUnit.", "UnityEngine.TestTools", "UnityEngine.TestRunner", "UnityEditor.TestTools", "UnityEditor.TestRunner"
        };

        /// <summary>The frames of <paramref name="stack"/>, as "Ns.Type:Method (…) …" or "Ns.Type.Method (…) …"; native frames are left out.</summary>
        internal static IEnumerable<string> Frames(string stack)
        {
            if (string.IsNullOrEmpty(stack))
            {
                yield break;
            }

            foreach (string line in stack.Split('\n'))
            {
                string frame = Frame(line);
                if (!string.IsNullOrEmpty(frame))
                {
                    yield return frame;
                }
            }
        }

        /// <summary>One line of a stack trace as a frame, or null for a native frame, a note or an empty line.</summary>
        internal static string Frame(string line)
        {
            string frame = (line ?? string.Empty).Trim();
            if (frame.StartsWith("0x", StringComparison.Ordinal))
            {
                // Full stack traces: "0x00007FF6A1B2C3D4 (Unity) StackWalker::GetCurrentCallstack" is native;
                // "0x000001A2B3C4D5E6 (Mono JIT Code) [Debug.bindings.cs:120] UnityEngine.Debug:LogWarning (object)" is managed.
                int open = frame.IndexOf(" (", StringComparison.Ordinal);
                int close = open < 0 ? -1 : frame.IndexOf(") ", open, StringComparison.Ordinal);
                if (close < 0 || frame.IndexOf("Mono JIT Code", open, close - open, StringComparison.Ordinal) < 0)
                {
                    return null;
                }

                frame = frame.Substring(close + 2).TrimStart();
                if (frame.StartsWith("[", StringComparison.Ordinal))
                {
                    int end = frame.IndexOf("] ", StringComparison.Ordinal);
                    frame = end < 0 ? string.Empty : frame.Substring(end + 2).TrimStart();
                }
            }

            if (frame.StartsWith("at ", StringComparison.Ordinal))
            {
                frame = frame.Substring(3).TrimStart();
            }

            // "Rethrow as …", "--- End of stack trace from previous location ---": not frames.
            if (frame.Length == 0 || frame.StartsWith("---", StringComparison.Ordinal) || frame.StartsWith("Rethrow as ", StringComparison.Ordinal))
            {
                return null;
            }

            return frame;
        }

        /// <summary>
        /// The frame a log belongs to: the code that called Debug.Log, or for an exception the first frame from where it
        /// was thrown that is not the .NET or Unity framework (an exception thrown in a Linq call belongs to its caller).
        /// Orbiters Toolkit's frames are passed over: the Toolkit works for the tool that called it. Null when none.
        /// </summary>
        internal static string Culprit(string stack, bool exception)
        {
            foreach (string frame in Frames(stack))
            {
                if (IsLogging(frame) || frame.StartsWith(SharedNamespace, StringComparison.Ordinal) || exception && IsFramework(frame))
                {
                    continue;
                }

                return frame;
            }

            return null;
        }

        /// <summary>
        /// Whether a log is Unity's own message, made inside a Unity call rather than logged by code: its stack trace has no
        /// Debug.Log (or Logger, assertion) frame, only the code that called Unity ("BlendTree … uses parameter … which does
        /// not exist" while a controller is read, "Compressed TextureFormat … requires a texture size that is a multiple
        /// of 4", "ImportFBX Warnings"). It describes the person's assets, not a fault of the code that called. Never an
        /// exception: one thrown in Unity belongs to its caller.
        /// </summary>
        internal static bool FromUnity(string stack, bool exception)
        {
            if (exception)
            {
                return false;
            }

            foreach (string frame in Frames(stack))
            {
                if (StartsWithAny(frame, CaptureFrames))
                {
                    continue;
                }

                return !StartsWithAny(frame, ExplicitLoggingFrames);
            }

            return false;
        }

        /// <summary>
        /// Whether Unity's own error is about the content of the person's asset rather than how the tool called Unity: an
        /// animator controller naming a parameter it lacks ("BlendTree … uses parameter … which does not exist", another
        /// tool's face tracking template) or a transition whose condition does not suit its parameter's type ("Controller
        /// '…': Transition '…' … which is not compatible with condition type"). Unity's other errors inside a tool's call ("Compressed TextureFormat … requires a
        /// texture size that is a multiple of 4") mean the call was wrong and stay the tool's reports. A shader of anyone
        /// else's that does not compile is the person's asset too: importing any shader makes Unity repeat the errors of those
        /// already broken in the project.
        /// </summary>
        internal static bool AboutTheAsset(string message)
        {
            string text = message ?? string.Empty;
            const string shaderError = "Shader error in '";
            if (text.StartsWith(shaderError, StringComparison.Ordinal))
            {
                foreach (string own in OwnShaders)
                {
                    if (string.CompareOrdinal(text, shaderError.Length, own, 0, own.Length) == 0) return false;
                }

                return true;
            }

            if (text.StartsWith("BlendTree \"", StringComparison.Ordinal) && text.IndexOf("which does not exist", StringComparison.Ordinal) >= 0)
            {
                return true;
            }

            // "Controller 'FX': Transition '…' in state '…' uses parameter '…' which is not compatible with condition type."
            // and "… which does not exist in controller.": the controller's own transitions, checked as Unity reads it.
            return text.StartsWith("Controller '", StringComparison.Ordinal) && text.IndexOf("': Transition '", StringComparison.Ordinal) >= 0 &&
                   text.IndexOf("' uses parameter '", StringComparison.Ordinal) >= 0;
        }

        // What the names of Orbiters' own shaders begin with.
        private static readonly string[] OwnShaders = { "Orbiters/", "Hidden/Orbiters/", "MCB/", "Hidden/MCB/" };

        // "Shader error in 'Name': undeclared identifier 'x' at line 12 (on d3d11)", or with a file: "at Assets/….cginc(12) (on gles3)".
        private static readonly Regex ShaderError = new Regex(@"^Shader error in '", RegexOptions.CultureInvariant);
        private static readonly Regex ShaderLine = new Regex(@"(?: at line |\()(\d{1,6})\)?(?= \(on |\s*$)", RegexOptions.CultureInvariant);
        private static readonly Regex ShaderApi = new Regex(@"\(on ([A-Za-z0-9_]{1,16})\)", RegexOptions.CultureInvariant);

        /// <summary>
        /// What kind of thing Unity's own message is about, in words of ours alone: a shader that did not compile (with its
        /// line and graphics API), a file it could not reach, an asset's .meta file, an import. Null for any other. Never a
        /// word of the message itself, which names the person's assets and folders.
        /// </summary>
        internal static string Kind(string message)
        {
            string text = message ?? string.Empty;
            int end = text.IndexOf('\n');
            if (end >= 0) text = text.Substring(0, end);
            text = text.TrimEnd();
            if (ShaderError.IsMatch(text))
            {
                var line = ShaderLine.Match(text);
                var api = ShaderApi.Match(text);
                return "a shader error" + (Has(text, "open include file") ? ", an include file not found" : string.Empty) +
                       (line.Success ? ", line " + line.Groups[1].Value : string.Empty) + (api.Success ? ", " + api.Groups[1].Value : string.Empty);
            }

            if (Has(text, "shader compiler") || Has(text, "UnityShaderCompiler")) return "Unity's shader compiler";
            if (Has(text, "access to the path") || Has(text, "access is denied") || Has(text, "permission denied") || Has(text, "being used by another process") ||
                Has(text, "sharing violation") || Has(text, "read-only") || Has(text, "read only") || Has(text, "disk is full") || Has(text, "not enough space") ||
                Has(text, "cannot find the path") || Has(text, "opening file")) return "a file it could not reach";
            if (Has(text, ".meta") || Has(text, "GUID")) return "a .meta file";
            return Has(text, "import") ? "an import" : null;
        }

        private static bool Has(string text, string words) => text.IndexOf(words, StringComparison.OrdinalIgnoreCase) >= 0;

        private static bool StartsWithAny(string frame, string[] prefixes)
        {
            foreach (string prefix in prefixes)
            {
                if (frame.StartsWith(prefix, StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Whether any frame of <paramref name="stack"/> is a test or a test framework.</summary>
        internal static bool HasTestFrame(string stack)
        {
            foreach (string frame in Frames(stack))
            {
                if (IsTest(frame))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Whether a frame is a test framework's, or of a type in a "Tests" namespace or named "…Tests" (every Orbiters
        /// test fixture, MCB's in the global namespace too).
        /// </summary>
        internal static bool IsTest(string frame)
        {
            foreach (string prefix in TestFrameworks)
            {
                if (frame.StartsWith(prefix, StringComparison.Ordinal))
                {
                    return true;
                }
            }

            string type = TypeOf(frame);
            int start = 0;
            for (int i = 0; i <= type.Length; i++)
            {
                if (i < type.Length && type[i] != '.' && type[i] != '/' && type[i] != '+')
                {
                    continue;
                }

                int length = i - start;
                if (length >= 4 && string.CompareOrdinal(type, start, "Test", 0, 4) == 0 && (length == 4 || length == 5 && type[start + 4] == 's') ||
                    length > 5 && string.CompareOrdinal(type, i - 5, "Tests", 0, 5) == 0)
                {
                    return true;
                }

                start = i + 1;
            }

            return false;
        }

        // "Ns.Type/Nested:Method (args) (at …)" → "Ns.Type/Nested"; "Ns.Type+Nested.Method (args) in …" → "Ns.Type+Nested".
        private static string TypeOf(string frame)
        {
            int paren = frame.IndexOf('(');
            string head = paren > 0 ? frame.Substring(0, paren).TrimEnd() : frame;
            int colon = head.IndexOf(':');
            if (colon > 0)
            {
                return head.Substring(0, colon);
            }

            // Generic arguments ("Method[T]") hold dots of their own.
            int bracket = head.IndexOf('[');
            if (bracket > 0)
            {
                head = head.Substring(0, bracket);
            }

            int dot = head.LastIndexOf('.');
            return dot > 0 ? head.Substring(0, dot) : head;
        }

        private static bool IsLogging(string frame)
        {
            foreach (string prefix in LoggingFrames)
            {
                if (frame.StartsWith(prefix, StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return frame.StartsWith("(wrapper managed-to-native) UnityEngine.DebugLogHandler", StringComparison.Ordinal);
        }

        private static bool IsFramework(string frame)
        {
            foreach (string prefix in FrameworkFrames)
            {
                if (frame.StartsWith(prefix, StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
