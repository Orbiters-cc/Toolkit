using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Orbiters.Toolkit.Editor.Tests
{
    /// <summary>The shared issue reporter: what it masks, which tool a log belongs to, how much it keeps and sends, and what a send carries.</summary>
    public sealed class IssueReportingTests
    {
        private const string CurrentToken = "orbit-11111111-22222222-33333333-01-02-2026";
        private const string OtherToken = "orbit-aaaaaaaa-bbbbbbbb-cccccccc-05-06-2026";
        private const string AvatarId = "avtr_12345678-1234-1234-1234-123456789abc";

        private static IssueRedactor Redactor() => new IssueRedactor(new IssueRedactor.Identity
        {
            UserFolder = @"C:\Users\Jane Doe",
            UserName = "Jane Doe",
            ComputerName = "JANE-PC",
            ProjectFolder = @"C:\Users\Jane Doe\Projects\Fox Avatar",
            UnityFolder = @"C:\Program Files\Unity\Hub\Editor\2022.3.22f1\Editor",
            ApiHost = "api.orbiters.cc",
            Secrets = new[] { CurrentToken },
            Names = new[] { "foxmember" }
        });

        private static string Mask(string text) => Redactor().Redact(text, 4000);

        // ---- Masking ------------------------------------------------------------------------------------------------

        [TestCase("Cookie: session=one; second=two", "two")]
        [TestCase("token=secret-value", "secret-value")]
        [TestCase("Authorization: Bearer abc.def-123", "abc.def-123")]
        [TestCase("Retrying with Bearer abcdefgh12345", "abcdefgh12345")]
        [TestCase("{\"password\":\"private value\"}", "private value")]
        [TestCase("Request https://example.test/model?token=private", "example.test")]
        [TestCase("C:\\Users\\Creator\\Private Project\\Assets\\avatar.fbx", "Creator")]
        [TestCase("C:\\Users\\Creator\\Private Project\\Assets\\avatar.fbx", "Private Project")]
        [TestCase("Could not open C:\\Users\\Jane Doe\\Downloads\\Fox.unitypackage: denied", "Doe")]
        [TestCase("Could not open C:\\Users\\John Smith\\Desktop\\Fox.unitypackage: denied", "Smith")]
        [TestCase("/home/creator/private/avatar.fbx", "creator")]
        [TestCase("/Users/some person/Projects/avatar.fbx", "person")]
        [TestCase("Could not read /Users/Jane Doe/Library/Logs/Unity/Editor.log", "Doe")]
        [TestCase("Assets/Private Avatar/body.fbx", "Private Avatar")]
        [TestCase("creator@example.test", "creator@example.test")]
        [TestCase("https://example.test/u?mail=creator%40example.test", "creator")]
        [TestCase("Sent to creator%40example.test", "creator")]
        [TestCase("The signed-in token " + CurrentToken + " was refused", "11111111")]
        [TestCase("Another account's token " + OtherToken + " was refused", "aaaaaaaa")]
        [TestCase("VRChat cookie authcookie_0123abcd-4567-89ef-0123-456789abcdef", "0123abcd")]
        [TestCase("ghp_abcdefghijklmnopqrstuvwxyz0123456789 leaked", "ghp_abcdefghijklmnopqrstuvwxyz")]
        [TestCase("key sk-abcdefghijklmnopqrstuvwxyz0123456789ABCD", "abcdefghijklmnopqrstuvwxyz0123456789")]
        [TestCase("License ABCDEF12-34567890-ABCDEF12-34567890 rejected", "34567890")]
        [TestCase("license_key: abcd efgh", "abcd efgh")]
        [TestCase("The avatar " + AvatarId + " is not yours", "12345678-1234")]
        [TestCase("Owner usr_12345678-1234-1234-1234-123456789abc", "12345678-1234")]
        [TestCase("Signed in as foxmember", "foxmember")]
        [TestCase("Jane Doe on JANE-PC", "Jane")]
        [TestCase("Jane Doe on JANE-PC", "JANE-PC")]
        [TestCase("{\"displayName\":\"Somebody Else\"}", "Somebody Else")]
        public void SensitiveTextIsMasked(string text, string secret) => StringAssert.DoesNotContain(secret, Mask(text));

        [Test]
        public void AnotherAccountsNameAndAvatarAreMasked()
        {
            // My Avatar's blueprint check, word for word.
            string message = "[My Avatar] Build & Publish stopped before the build: the blueprint ID " + AvatarId + " of Fox belongs to " +
                             "\u201CEnzo's Fox\u201D published by Some Other Person. VRChat would refuse the upload. Clear the ID to upload it as a new avatar.";
            string masked = Mask(message);
            StringAssert.DoesNotContain("Some Other Person", masked);
            StringAssert.DoesNotContain("Enzo's Fox", masked);
            StringAssert.DoesNotContain("12345678-1234", masked);
            StringAssert.Contains("VRChat would refuse the upload.", masked, "The reason stays.");
            StringAssert.Contains("published by another VRChat account", Mask("It was published by another VRChat account."));
        }

        [Test]
        public void PathsKeepTheirFileLineAndReason()
        {
            Assert.AreEqual("Orbiters.MyAvatar.Editor.X:Y () (at Packages/orbiters.myavatar/Editor/X.cs:12)",
                Mask("Orbiters.MyAvatar.Editor.X:Y () (at Packages/orbiters.myavatar/Editor/X.cs:12)"), "Packages' paths are the tools' own.");
            Assert.AreEqual("Thing:Do () (at Assets/[path]/Thing.cs:3)", Mask("Thing:Do () (at Assets/Creator Tools/Scripts/Thing.cs:3)"));
            Assert.AreEqual("Assets/[path]/body.fbx could not be imported: bad header", Mask("Assets/Private Avatar/body.fbx could not be imported: bad header"));
            Assert.AreEqual("Assets/[path] could not be made: access denied", Mask("Assets/MCB/generated/Temp could not be made: access denied"));
            Assert.AreEqual(@"at MCBLogger.Report () in %PROJECT%\Packages\orbiters.mcb\Runtime\MCBLogger.cs:line 13",
                Mask(@"at MCBLogger.Report () in C:\Users\Jane Doe\Projects\Fox Avatar\Packages\orbiters.mcb\Runtime\MCBLogger.cs:line 13"));
            Assert.AreEqual(@"%PROJECT%\Assets\[path]\Body.fbx", Mask(@"C:\Users\Jane Doe\Projects\Fox Avatar\Assets\Fox\Body.fbx"));
            Assert.AreEqual("POST https://api.orbiters.cc/bugs failed", Mask("POST https://api.orbiters.cc/bugs?t=abc failed"), "Orbiters' API keeps its route.");
            Assert.AreEqual("See https://orbiters.cc/[path].", Mask("See https://orbiters.cc/u/somebody."));
        }

        [Test]
        public void TokensAreMaskedBeforeTheTextIsCut()
        {
            string text = new string('x', 3990) + " " + OtherToken + " and more";
            string masked = Redactor().Redact(text, 4000);
            Assert.LessOrEqual(masked.Length, 4000);
            StringAssert.DoesNotContain("orbit-a", masked);
            StringAssert.DoesNotContain("aaaa", masked);

            // What is kept of a long log until it is masked ends at a space: never half a token.
            string kept = OrbitersIssueReporter.Keep(new string('x', IssueReportQueue.MessageKeep - 20) + " " + OtherToken + " tail", IssueReportQueue.MessageKeep);
            Assert.AreEqual(IssueReportQueue.MessageKeep - 20, kept.Length);
            StringAssert.DoesNotContain("orbit", kept);

            // Without spaces (minified JSON), at a character no token holds; inside one long run, before the run.
            string jwt = "eyJhbGciOiJIUzI1NiJ9." + new string('a', 300) + "." + new string('b', 300);
            string json = "{\"body\":\"" + new string('x', IssueReportQueue.MessageKeep - 200) + "\",\"token\":\"" + jwt + "\"}";
            kept = OrbitersIssueReporter.Keep(json, IssueReportQueue.MessageKeep);
            StringAssert.EndsWith("\"token\":", kept);
            StringAssert.DoesNotContain("eyJ", kept);
            Assert.AreEqual("Data: ", OrbitersIssueReporter.Keep("Data: " + new string('Q', IssueReportQueue.MessageKeep), IssueReportQueue.MessageKeep));
        }

        // ---- Whose log it is ----------------------------------------------------------------------------------------

        private static OrbitersIssueReporter Tool(string name, string space) => new OrbitersIssueReporter(new IssueReporterOptions
        {
            ToolName = name,
            SettingsKey = "OrbitersIssueReportingTests_" + Guid.NewGuid().ToString("N"),
            Namespaces = new[] { space + "." },
            TestNamespaces = new[] { space + ".Editor.Tests" }
        });

        // What a fit measured is shown to the person and joins the trail; it is no fault to report (107 of ReFit's reports).
        [Test]
        public void AToolsOutcomesOnlyJoinItsTrail()
        {
            string key = "OrbitersIssueReportingTests_" + Guid.NewGuid().ToString("N");
            keys.Add(key);
            var reporter = new OrbitersIssueReporter(new IssueReporterOptions
            {
                ToolName = "Test Tool", SettingsKey = key, Namespaces = new[] { "Orbiters.TestTool." },
                IsOutcome = (message, type) => message == "boom" ? throw new InvalidOperationException() : message.StartsWith("measured:", StringComparison.Ordinal)
            }) { IsQuiet = _ => false, TestsSeen = _ => { } };
            reporter.Refresh();
            var now = DateTime.UtcNow;
            Assert.False(reporter.Accept("measured: 12 mm", ToolStack, LogType.Warning, now), "An outcome is no report.");
            Assert.False(reporter.IsOwnLog("measured: 12 mm", ToolStack, LogType.Warning));
            Assert.AreEqual(1, reporter.Trail.Count, "It says what happened before a report.");
            Assert.True(reporter.Accept("measured: this threw", ToolStack, LogType.Exception, now), "An exception always is one.");
            Assert.True(reporter.Accept("Something failed", ToolStack, LogType.Warning, now));
            Assert.True(reporter.Accept("boom", ToolStack, LogType.Warning, now), "A tool's rule that throws hides nothing.");
        }

        // Names only the tool recognises are gone from the report and from the trail; its notes are still told apart by the words it wrote.
        [Test]
        public void AToolCleansItsMessagesBeforeTheyAreKept()
        {
            string key = "OrbitersIssueReportingTests_" + Guid.NewGuid().ToString("N");
            keys.Add(key);
            var reporter = new OrbitersIssueReporter(new IssueReporterOptions
            {
                ToolName = "Test Tool", SettingsKey = key, Namespaces = new[] { "Orbiters.TestTool." },
                IsOutcome = (message, type) => message.StartsWith("Mira measured", StringComparison.Ordinal),
                Clean = message => message.Contains("boom") ? throw new InvalidOperationException() : message.Replace("Mira", "[name]")
            }) { IsQuiet = _ => false, TestsSeen = _ => { } };
            reporter.Refresh();
            var now = DateTime.UtcNow;
            Assert.False(reporter.Accept("Mira measured 12 mm", ToolStack, LogType.Warning, now));
            Assert.True(reporter.Accept("Mira failed", ToolStack, LogType.Warning, now));
            Assert.True(reporter.Queue.TryTake(now.AddMinutes(5), out var report));
            Assert.AreEqual("[name] failed", report.Message);
            Assert.False(report.Trail.Exists(entry => entry.Text.Contains("Mira")));
            Assert.True(reporter.Accept("Mira boom", ToolStack, LogType.Warning, now));
            Assert.True(reporter.Queue.TryTake(now.AddMinutes(10), out report));
            StringAssert.DoesNotContain("Mira", report.Message, "A rule that throws never lets the text through.");
        }

        // A computer set to send from Info while that was offered (every success of the tool was a report) sends from Warning.
        [Test]
        public void InfoIsNeverSentOnItsOwn()
        {
            string key = "OrbitersIssueReportingTests_" + Guid.NewGuid().ToString("N");
            EditorPrefs.SetInt(key + "_MinIssueSeverity", 1);
            var reporter = Reporter(new List<Sent>(), key: key);
            keys.Add(key);
            var now = DateTime.UtcNow;
            Assert.AreEqual(2, reporter.MinSeverityLevel);
            Assert.False(reporter.Accept("Downloaded", ToolStack, LogType.Log, now));
            Assert.AreEqual(1, reporter.Trail.Count, "It still goes along with a report.");
            Assert.True(reporter.Accept("A warning", ToolStack, LogType.Warning, now));
            reporter.MinSeverityLevel = 1;
            Assert.AreEqual(2, reporter.MinSeverityLevel);
            CollectionAssert.AreEqual(new[] { "Warning", "Error", "Exception" }, OrbitersIssueReporter.SendLevelNames);
            reporter.SendLevel = 2;
            Assert.AreEqual(4, reporter.MinSeverityLevel);
            Assert.AreEqual(2, reporter.SendLevel);
        }

        [Test]
        public void EachLogBelongsToOneToolAtMost()
        {
            var myAvatar = Tool("My Avatar", "Orbiters.MyAvatar");
            var refit = Tool("ReFit", "Orbiters.ReFit");
            var all = new[] { myAvatar, refit };
            const string refitThrows =
                "System.Linq.Enumerable.First[TSource] (System.Collections.Generic.IEnumerable`1[T] source)\n" +
                "Orbiters.ReFit.Editor.ReFitEngine.Run () (at Packages/orbiters.refit/Editor/ReFitEngine.cs:40)\n" +
                "Orbiters.MyAvatar.Editor.Clothing.Fit () (at Packages/orbiters.myavatar/Editor/Clothing.cs:12)";
            const string vrcfuryThrows =
                "VF.Builder.VFGameObject.Find () (at Packages/com.vrcfury.vrcfury/Editor/VF/Builder.cs:3)\n" +
                "Orbiters.MyAvatar.Editor.BuildHook.OnPreprocessAvatar () (at Packages/orbiters.myavatar/Editor/BuildHook.cs:9)";
            const string toolkitLogs =
                "UnityEngine.Debug:LogWarning (object)\n" +
                "Orbiters.Toolkit.Editor.MeshAssets:Save (UnityEngine.Mesh) (at Packages/orbiters.toolkit/Editor/Meshes/MeshAssets.cs:40)\n" +
                "Orbiters.MyAvatar.Editor.Painter:Apply () (at Packages/orbiters.myavatar/Editor/Painter.cs:7)";
            const string unityLogs =
                "UnityEngine.Debug:LogWarning (object)\n" +
                "UnityEngine.Mesh:set_vertices (UnityEngine.Vector3[])\n" +
                "Orbiters.MyAvatar.Editor.Painter:Apply () (at Packages/orbiters.myavatar/Editor/Painter.cs:7)";
            Assert.AreSame(refit, IssueReporting.OwnerOf(all, refitThrows, LogType.Exception), "Thrown in ReFit: ReFit's, not My Avatar's too.");
            Assert.IsNull(IssueReporting.OwnerOf(all, vrcfuryThrows, LogType.Exception), "Thrown in VRCFury: another package's.");
            Assert.AreSame(myAvatar, IssueReporting.OwnerOf(all, toolkitLogs, LogType.Warning), "The Toolkit works for its caller.");
            Assert.IsNull(IssueReporting.OwnerOf(all, unityLogs, LogType.Warning), "Unity's own message.");
        }

        // Unity's own messages about the person's assets, made inside a Unity call a tool made (an animator's validation
        // while its clips are read, the texture compressor, the FBX importer): their stack trace has no Debug.Log frame,
        // only the tool's code. They were sent as the tool's errors; they go to its trail only.
        [Test]
        public void UnitysOwnMessagesDuringAToolsCallAreNotItsReports()
        {
            var myAvatar = Tool("My Avatar", "Orbiters.MyAvatar");
            const string animatorValidation =
                "UnityEngine.StackTraceUtility:ExtractStackTrace ()\n" +
                "Orbiters.MyAvatar.Editor.Optimization.OptimizationEstimate:Kept (UnityEngine.GameObject,bool) (at ./Packages/orbiters.myavatar/Editor/Optimization/OptimizationEstimate.cs:729)\n" +
                "UnityEditor.EditorApplication:Internal_CallUpdateFunctions ()\n";
            const string fullNative =
                "0x00007FF6A1B2C3D4 (Unity) StackWalker::GetCurrentCallstack\n" +
                "0x00007FF6A1B2C3D5 (Unity) AnimatorController::ValidateBlendTree\n" +
                "0x000001A2B3C4D5E6 (Mono JIT Code) (wrapper managed-to-native) UnityEngine.RuntimeAnimatorController:get_animationClips ()\n" +
                "0x000001A2B3C4D5E7 (Mono JIT Code) [OptimizationEstimate.cs:729] Orbiters.MyAvatar.Editor.Optimization.OptimizationEstimate:Kept ()\n";
            const string logged =
                "UnityEngine.Debug:LogWarning (object)\n" +
                "Orbiters.MyAvatar.Editor.Optimization.UploadTextures:Creatable () (at ./Packages/orbiters.myavatar/Editor/Optimization/UploadTextures.cs:235)\n";
            const string throws = "  at Orbiters.MyAvatar.Editor.Painter.Apply () [0x00000] in <abcdef>:0";

            const string blendTree = "BlendTree \"FT Local Root\" in state \"FT Local Root (DO NOT EDIT)\" in Controller \"FX - Face Tracking - UE Blendshapes\" uses parameter \"OSCm/Smooth/FT/v2/JawOpen\" which does not exist.";
            const string compressor = "Compressed TextureFormat RGB Compressed DXT1|BC1 requires a texture size that is a multiple of 4";
            Assert.True(IssueStackTrace.FromUnity(animatorValidation, false));
            Assert.True(IssueStackTrace.FromUnity(fullNative, false));
            Assert.False(myAvatar.IsOwnLog(blendTree, animatorValidation, LogType.Error), "Unity's message about the person's controller.");
            Assert.False(myAvatar.IsOwnLog(blendTree, fullNative, LogType.Error));
            Assert.False(myAvatar.IsOwnLog("ImportFBX Warnings: …", animatorValidation, LogType.Warning), "Unity's warnings during a call: trail only.");
            // Unity's error about how the tool called it (the size My Avatar asked the compressor for) is the tool's bug.
            // The same controller read also checks each transition's conditions (production reports, My Avatar 0.11.1 and 0.11.3).
            const string condition = "Controller 'FX': Transition 'AnyState -> Hat On' in state 'AnyState' uses parameter 'Hat' which is not compatible with condition type.";
            const string missing = "Controller 'FX': Transition 'Idle -> Wave' in state 'Idle' uses parameter 'Wave' which does not exist in controller.";
            Assert.False(myAvatar.IsOwnLog(condition, animatorValidation, LogType.Error), "Unity's check of the person's transition conditions.");
            Assert.False(myAvatar.IsOwnLog(missing, fullNative, LogType.Error), "Unity's check of the person's transition parameters.");
            Assert.True(myAvatar.IsOwnLog(condition, logged, LogType.Error), "The same words logged by the tool itself stay its report.");
            Assert.True(myAvatar.IsOwnLog(compressor, animatorValidation, LogType.Error), "Unity's error about the call stays the tool's report.");
            // Importing a shader of the tool's, Unity repeats the errors of the shaders already broken in the project (My Avatar 0.11.17).
            Assert.False(myAvatar.IsOwnLog("Shader error in 'Hidden/Locked/.poiyomi/Skin': syntax error at line 3 (on d3d11)", animatorValidation, LogType.Error), "Someone else's shader.");
            Assert.True(myAvatar.IsOwnLog("Shader error in 'Orbiters/N4N0 Video Spill': syntax error at line 3 (on d3d11)", animatorValidation, LogType.Error), "Orbiters' own.");
            Assert.True(myAvatar.IsOwnLog("Shader error in 'Hidden/Orbiters/CaptureKit': syntax error at line 3", animatorValidation, LogType.Error), "Orbiters' own, hidden.");
            Assert.True(myAvatar.IsOwnLog(animatorValidation, LogType.Error), "Without the message, Unity's error stays a report.");
            Assert.AreSame(myAvatar, IssueReporting.OwnerOf(new[] { myAvatar }, animatorValidation, LogType.Error), "Still the tool's trail.");

            Assert.False(IssueStackTrace.FromUnity(logged, false));
            Assert.True(myAvatar.IsOwnLog(logged, LogType.Warning), "A log the tool made is its own.");
            Assert.False(IssueStackTrace.FromUnity(throws, true));
            Assert.True(myAvatar.IsOwnLog(throws, LogType.Exception), "An exception is its thrower's.");
            Assert.False(IssueStackTrace.FromUnity("UnityEngine.Debug:LogAssertion (object)\nOrbiters.MyAvatar.Sample:Run ()", false));
            Assert.False(IssueStackTrace.FromUnity(string.Empty, false));
        }

        [Test]
        public void TestsLogsAreNoOnes()
        {
            var myAvatar = Tool("My Avatar", "Orbiters.MyAvatar");
            const string own = "UnityEngine.Debug:LogWarning (object)\nOrbiters.MyAvatar.Sample:Run () (at Packages/sample.cs:12)\nUnityEditor.EditorApplication:Internal_CallUpdateFunctions ()";
            Assert.True(myAvatar.IsOwnLog(own, LogType.Warning));
            Assert.False(myAvatar.IsOwnLog(own + "\nOrbiters.MyAvatar.Editor.Tests.OptimizationTests:AFailingEstimate ()", LogType.Warning),
                "A deliberate failure: a test called the code that logged.");
            Assert.False(myAvatar.IsOwnLog("UnityEngine.Debug:Log (object)\nOrbiters.MyAvatar.Editor.Tests.Sample:Case ()", LogType.Log));
            Assert.True(IssueStackTrace.HasTestFrame("MCBLogger:LogError (string)\nIssueReportingRegressionTests:Case ()"), "MCB's tests have no namespace.");
            Assert.True(IssueStackTrace.HasTestFrame("Orbiters.ReFit.Editor.Fit:Run ()\nNUnit.Framework.Internal.Reflect:InvokeMethod ()"));
            Assert.False(IssueStackTrace.HasTestFrame("Orbiters.MyAvatar.Editor.AttestationService:Run ()\nOrbiters.ReFit.Editor.TestModels:Load ()"));
        }

        [Test]
        public void FullAndSystemStackTracesAreRead()
        {
            var myAvatar = Tool("My Avatar", "Orbiters.MyAvatar");
            const string full =
                "0x00007FF6A1B2C3D4 (Unity) StackWalker::GetCurrentCallstack\n" +
                "0x00007FF6A1B2C3D5 (Unity) DebugStringToFile\n" +
                "0x000001A2B3C4D5E6 (Mono JIT Code) [Debug.bindings.cs:120] UnityEngine.Debug:LogWarning (object)\n" +
                "0x000001A2B3C4D5E7 (Mono JIT Code) [Painter.cs:12] Orbiters.MyAvatar.Editor.Painter:Apply ()\n" +
                "0x00007FFA12345678 (mono-2.0-bdwgc) mono_jit_runtime_invoke";
            Assert.True(myAvatar.IsOwnLog(full, LogType.Warning), "\"Full\" stack traces start with native frames.");
            Assert.True(myAvatar.IsOwnLog("  at Orbiters.MyAvatar.Editor.Painter.Apply () [0x00000] in <abcdef>:0\n  at UnityEditor.EditorApplication.Internal_CallUpdateFunctions () [0x00000] in <abcdef>:0",
                LogType.Exception));
            Assert.False(myAvatar.IsOwnLog(string.Empty, LogType.Error));
        }

        // ---- What is kept -------------------------------------------------------------------------------------------

        private static IssueReport Report(string message, LogType type = LogType.Warning) =>
            new IssueReport { Message = message, Type = type, Severity = type == LogType.Warning ? "WARN" : "ERROR" };

        [Test]
        public void BurstHasBoundedMemoryAndRate()
        {
            var queue = new IssueReportQueue();
            var now = new DateTime(2026, 1, 1);
            for (int i = 0; i < 10000; i++)
            {
                queue.Enqueue(Report("warning " + i + " in mesh " + (char)('a' + i % 26) + (char)('a' + i / 26 % 26) + (char)('a' + i / 676 % 26)), now);
            }

            Assert.AreEqual(IssueReportQueue.QueueLimit, queue.PendingCount);
            Assert.LessOrEqual(queue.SignatureCount, IssueReportQueue.SignatureLimit);
            Assert.True(queue.TryTake(now, out _));
            Assert.False(queue.TryTake(now.AddSeconds(9), out _));
            Assert.True(queue.TryTake(now.AddSeconds(10), out _));
            queue.Clear();
            Assert.AreEqual(0, queue.PendingCount);
            Assert.AreEqual(0, queue.SignatureCount);
        }

        [Test]
        public void AVaryingWarningIsOneProblemForAnHour()
        {
            var queue = new IssueReportQueue();
            var now = new DateTime(2026, 1, 1);
            Assert.True(queue.Enqueue(Report("Mesh 12 has 300 vertices more than \u201CBody\u201D"), now));
            Assert.False(queue.Enqueue(Report("Mesh 13 has 301 vertices more than \u201CShirt\u201D"), now.AddMinutes(5)));
            Assert.True(queue.Enqueue(Report("A different problem"), now.AddMinutes(5)));
            Assert.True(queue.Enqueue(Report("Mesh 14 has 302 vertices more than \u201CHat\u201D"), now.AddMinutes(61)));
        }

        [Test]
        public void TheWarningAfterAnExceptionIsFoldedIntoIt()
        {
            var queue = new IssueReportQueue();
            var now = new DateTime(2026, 1, 1);
            Assert.True(queue.Enqueue(Report("InvalidOperationException: The menu could not be planned.", LogType.Exception), now));
            Assert.False(queue.Enqueue(Report("[My Avatar] Menu: the upload keeps the menu as it is (The menu could not be planned.)."), now.AddSeconds(1)));
            Assert.True(queue.Enqueue(Report("[My Avatar] Something else went wrong"), now.AddSeconds(1)));
            Assert.AreEqual(2, queue.PendingCount);
        }

        // ---- The reporter -------------------------------------------------------------------------------------------

        private readonly List<string> keys = new List<string>();

        [TearDown]
        public void ForgetTestSettings()
        {
            foreach (string key in keys)
            {
                EditorPrefs.DeleteKey(key + "_ShareIssueLogs");
                EditorPrefs.DeleteKey(key + "_MinIssueSeverity");
                SessionState.EraseInt("Orbiters.IssueReports." + key + ".Sent");
                SessionState.EraseInt("Orbiters.IssueReports." + key + ".Events");
                SessionState.EraseString("Orbiters.IssueReports." + key + ".Signatures");
                SessionState.EraseString("Orbiters.IssueReports." + key + ".Trail");
            }

            keys.Clear();
        }

        private sealed class Sent
        {
            public string Url;
            public string Token;
            public IssuePayload Payload;
        }

        private OrbitersIssueReporter Reporter(List<Sent> sent, Func<Task> answer = null, Action<OrbitersIssueReporter, bool> feed = null, bool share = true,
            string key = null)
        {
            if (key == null)
            {
                key = "OrbitersIssueReportingTests_" + Guid.NewGuid().ToString("N");
                keys.Add(key);
            }
            var reporter = new OrbitersIssueReporter(new IssueReporterOptions
            {
                ToolName = "Test Tool",
                SettingsKey = key,
                PackageName = "orbiters.testtool",
                Namespaces = new[] { "Orbiters.TestTool." },
                Feed = feed,
                Endpoint = () => "http://127.0.0.1:1/bugs"
            })
            {
                Redactor = Redactor,
                Token = () => CurrentToken,
                IsQuiet = _ => false,
                TestsSeen = _ => { },
                Transport = (url, token, payload, cancel) =>
                {
                    sent?.Add(new Sent { Url = url, Token = token, Payload = payload });
                    return answer != null ? answer() : Task.CompletedTask;
                }
            };
            if (share)
            {
                reporter.ShareIssueLogs = true;
            }

            return reporter;
        }

        // A stack trace of the tool's own code, no test's: what the reporter gets from a tool outside tests.
        private const string ToolStack = "Orbiters.TestTool.Gallery:Finish () (at Packages/orbiters.testtool/Gallery.cs:9)";

        [Test]
        public void ReportingIsOnByDefaultButNothingLeavesBeforeAnAnswer()
        {
            var sent = new List<Sent>();
            var reporter = Reporter(sent, share: false);
            reporter.Refresh();
            Assert.True(reporter.ShareIssueLogs, "On until the person turns it off.");
            Assert.False(reporter.HasChoice, "Nobody chose yet.");
            Assert.True(reporter.NoticeNeeded);
            Assert.AreEqual(2, reporter.MinSeverityLevel, "Warnings and worse on their own by default.");
            var now = DateTime.UtcNow;
            Assert.True(reporter.Accept("A warning", "Orbiters.TestTool.X:Y ()", LogType.Warning, now));
            reporter.Pump(now);
            Assert.AreEqual(0, sent.Count, "Nothing leaves before the person answered.");
            Assert.AreEqual(1, reporter.Queue.PendingCount, "It waits for the answer.");
            reporter.NoticeShown = true;
            reporter.Pump(now);
            Assert.AreEqual(0, sent.Count, "A notice that was only seen is no answer.");
            Assert.True(reporter.NoticeNeeded, "The notice stays until it is answered.");
            reporter.ShareIssueLogs = true;
            reporter.Pump(now);
            Assert.AreEqual(1, sent.Count, "What waited goes with the answer.");
        }

        [Test]
        public void TurningItOffDropsWhatWaitedForTheAnswer()
        {
            var sent = new List<Sent>();
            var reporter = Reporter(sent, share: false);
            reporter.Refresh();
            var now = DateTime.UtcNow;
            Assert.True(reporter.Accept("A warning", "Orbiters.TestTool.X:Y ()", LogType.Warning, now));
            reporter.ShareIssueLogs = false;
            Assert.AreEqual(0, reporter.Queue.PendingCount, "Dropped with the answer.");
            reporter.Pump(now);
            reporter.ShareIssueLogs = true;
            reporter.Pump(now);
            Assert.AreEqual(0, sent.Count, "Turned on later, it is still gone.");
        }

        [Test]
        public void ThePersonsChoiceAloneLetsReportsGo()
        {
            var sent = new List<Sent>();
            var reporter = Reporter(sent, share: false);
            reporter.ShareIssueLogs = true;
            Assert.True(reporter.HasChoice);
            Assert.False(reporter.NoticeNeeded, "Answered with the switch.");
            var now = DateTime.UtcNow;
            Assert.True(reporter.Accept("A warning", "Orbiters.TestTool.X:Y ()", LogType.Warning, now));
            reporter.Pump(now);
            Assert.AreEqual(1, sent.Count, "The switch is an answer too.");
        }

        [Test]
        public void TheNoticeShowsUntilItIsAnswered()
        {
            var reporter = Reporter(null, share: false);
            var notice = new DiagnosticsNotice(reporter, "in the settings");
            Assert.AreEqual(DisplayStyle.Flex, notice.style.display.value);
            StringAssert.StartsWith("Once you press Got it, Test Tool sends", notice.Q<Label>(className: "orbiters-diagnostics-notice__text").text);
            StringAssert.EndsWith("removed first. It also counts.",
                new DiagnosticsNotice(reporter, null, "It also counts.").Q<Label>(className: "orbiters-diagnostics-notice__text").text);
            StringAssert.Contains("You can change it any time in the settings.", notice.Q<Label>(className: "orbiters-diagnostics-notice__details").text);
            reporter.ShareIssueLogs = false;
            Assert.AreEqual(DisplayStyle.None, new DiagnosticsNotice(reporter, null).style.display.value, "Answered: no card.");
        }

        [Test]
        public void ASendCarriesTheMaskedReport()
        {
            var sent = new List<Sent>();
            var reporter = Reporter(sent);
            var now = DateTime.UtcNow;
            string message = "Upload of " + AvatarId + " failed with " + CurrentToken + " and " + OtherToken + " reading /Users/Jane Doe/Fox/a.fbx";
            Assert.True(reporter.Accept(message, "UnityEngine.Debug:LogWarning (object)\nOrbiters.TestTool.Upload:Run () (at Packages/orbiters.testtool/Upload.cs:5)", LogType.Warning, now));
            reporter.Pump(now);
            Assert.AreEqual(1, sent.Count);
            var payload = sent[0].Payload;
            Assert.AreEqual("http://127.0.0.1:1/bugs", sent[0].Url);
            Assert.AreEqual(CurrentToken, sent[0].Token, "Reports are linked to the signed-in account, as the opt-in says.");
            Assert.AreEqual("Test Tool", payload.tool);
            Assert.AreEqual("WARN", payload.severity);
            Assert.AreEqual("Warning", payload.errorType);
            StringAssert.StartsWith("Unity ", payload.userAgent);
            Assert.AreEqual(Application.unityVersion, payload.browserInfo.unityVersion);
            foreach (string secret in new[] { "11111111", "aaaaaaaa", "12345678-1234", "Jane", "Fox/" })
            {
                StringAssert.DoesNotContain(secret, payload.message);
            }

            StringAssert.Contains("Packages/orbiters.testtool/Upload.cs:5", payload.stackTrace);
        }

        [Test]
        public void ExceptionsAreErrorsNotCrashes()
        {
            var sent = new List<Sent>();
            var reporter = Reporter(sent);
            var now = DateTime.UtcNow;
            Assert.True(reporter.Accept("NullReferenceException: x", "Orbiters.TestTool.X.Y ()", LogType.Exception, now));
            reporter.Pump(now);
            Assert.AreEqual("ERROR", sent[0].Payload.severity);
            Assert.AreEqual("Exception", sent[0].Payload.errorType);
            reporter.MinSeverityLevel = 4;
            Assert.False(reporter.Accept("An error", "Orbiters.TestTool.X:Y ()", LogType.Error, now), "Below the level sent.");
        }

        [Test]
        public void AnUnreachableServerPausesSending()
        {
            var sent = new List<Sent>();
            var reporter = Reporter(sent, () => Task.FromException(new HttpRequestException("offline")));
            var now = DateTime.UtcNow;
            Assert.True(reporter.Accept("First problem", "Orbiters.TestTool.X:Y ()", LogType.Warning, now));
            Assert.True(reporter.Accept("Second problem", "Orbiters.TestTool.X:Y ()", LogType.Warning, now));
            reporter.Pump(now);
            reporter.Pump(now.AddSeconds(30));
            Assert.AreEqual(1, sent.Count, "The second waits for the pause to end.");
        }

        [Test]
        public void AtMostSixtyReportsASession()
        {
            var sent = new List<Sent>();
            var reporter = Reporter(sent);
            SessionState.SetInt("Orbiters.IssueReports." + keys[keys.Count - 1] + ".Sent", OrbitersIssueReporter.SessionLimit);
            var now = DateTime.UtcNow;
            Assert.True(reporter.Accept("A problem", "Orbiters.TestTool.X:Y ()", LogType.Warning, now));
            reporter.Pump(now);
            Assert.AreEqual(0, sent.Count);
            Assert.AreEqual(0, reporter.Queue.PendingCount);
        }

        // Unity's own messages made inside a tool's call are Unity's log, which the notice says is never sent: an animator's
        // validation names the person's controller, states and parameters in plain double quotes, which masking keeps. Routed
        // as the Console hands them over, they reach neither the trail sent with the next report or event nor a report.
        [Test]
        public void UnitysOwnWordsNeverLeaveWithATrailOrAReport()
        {
            var sent = new List<Sent>();
            var reporter = Reporter(sent);
            var all = new[] { reporter };
            var now = DateTime.UtcNow;
            const string insideCall =
                "UnityEngine.StackTraceUtility:ExtractStackTrace ()\n" +
                "Orbiters.TestTool.Optimization.Estimate:Kept (UnityEngine.GameObject,bool) (at ./Packages/orbiters.testtool/Estimate.cs:729)\n" +
                "UnityEditor.EditorApplication:Internal_CallUpdateFunctions ()\n";
            const string blendTree = "BlendTree \"Secret Root\" in state \"Secret State (DO NOT EDIT)\" in Controller \"FX - Private Face\" uses parameter \"OSCm/Private/JawOpen\" which does not exist.";
            const string import = "ImportFBX Warnings: Mesh 'Private Tail' has 3 bones \"Hidden Bone\"";
            const string compressor = "Compressed TextureFormat RGB Compressed DXT1|BC1 requires a texture size that is a multiple of 4 (\"Private Skin\")";
            string[] privateWords = { "Secret Root", "Secret State", "Private Face", "OSCm/Private", "Private Tail", "Hidden Bone", "Private Skin", "multiple of 4" };

            IssueReporting.Route(all, blendTree, insideCall, LogType.Error, now);
            IssueReporting.Route(all, import, insideCall, LogType.Warning, now.AddSeconds(1));
            Assert.AreEqual(0, reporter.Queue.PendingCount, "Unity's words about the person's assets are never a report of their own.");
            Assert.AreEqual(2, reporter.Trail.Count, "That Unity spoke stays in the tool's trail.");

            // The tool's own event and its own error after them, then Unity's error about the call itself.
            Assert.True(reporter.Event("Estimate: done in 1.2 s", now.AddSeconds(2), ToolStack));
            Assert.True(reporter.Accept("The estimate could not be made", ToolStack, LogType.Error, now.AddSeconds(3)));
            IssueReporting.Route(all, compressor, insideCall, LogType.Error, now.AddSeconds(4));
            for (int i = 0; i < 6; i++) reporter.Pump(now.AddSeconds(20 * (i + 1)));
            Assert.AreEqual(3, sent.Count, "The tool's error, its event and Unity's error about the call are each sent.");

            foreach (var report in sent)
            {
                var payload = report.Payload;
                var texts = new List<string> { payload.message, payload.stackTrace };
                texts.AddRange(payload.browserInfo.trail.ConvertAll(e => e.text));
                foreach (string text in texts)
                foreach (string word in privateWords)
                    StringAssert.DoesNotContain(word, text ?? string.Empty, "Unity's words left with a report: " + payload.message);
            }

            var withTrail = sent.Find(r => r.Payload.message.Contains("could not be made")).Payload.browserInfo.trail;
            Assert.True(withTrail.Exists(e => e.text.StartsWith("Unity's own error during Orbiters.TestTool.Optimization.Estimate:Kept", StringComparison.Ordinal)),
                "What stands for it says that Unity spoke, and in which of the tool's methods.");
            var unitysError = sent.Find(r => r.Payload.message.StartsWith("Unity's own error", StringComparison.Ordinal));
            Assert.NotNull(unitysError, "Unity's error about the call is still the tool's report, without Unity's words.");
            StringAssert.Contains("Orbiters.TestTool.Optimization.Estimate:Kept", unitysError.Payload.stackTrace, "with the tool's stack trace");
        }

        // Production report (My Avatar 0.11.17): "Unity's own error during … (its text is not sent)" for a shader copied into the
        // project said nothing to look for. Its kind goes with it, in words of the Toolkit's alone.
        [Test]
        public void UnitysErrorSaysItsKindNotItsWords()
        {
            string Said(string message) => Reporter(new List<Sent>()).UnitysOwn(message,
                "UnityEngine.StackTraceUtility:ExtractStackTrace ()\nOrbiters.TestTool.Props:Copy (string) (at ./Packages/orbiters.testtool/Props.cs:12)", LogType.Error);
            const string start = "Unity's own error during Orbiters.TestTool.Props:Copy (";
            foreach (var (message, kind) in new[]
            {
                ("Shader error in 'Private/Fur': undeclared identifier 'secret' at line 12 (on d3d11)\n\nCompiling Vertex program", "a shader error, line 12, d3d11; "),
                ("Shader error in 'Private/Fur': syntax error at Assets/Jane/Secret.cginc(7) (on gles3)", "a shader error, line 7, gles3; "),
                ("Shader error in 'Private/Fur': Couldn't open include file 'Secret.cginc'. at line 9", "a shader error, an include file not found, line 9; "),
                ("Shader error in 'Private/Fur': Parse error: secret", "a shader error; "),
                ("Access to the path 'C:/Users/Jane/Secret.shader' is denied.", "a file it could not reach; "),
                ("The .meta file Assets/Jane/Secret.shader.meta does not have a valid GUID", "a .meta file; "),
                ("Asset import failed, 'Assets/Jane/Secret.shader'", "an import; "),
                ("Something about Jane's Secret", ""),
                (null, ""),
            })
                Assert.AreEqual(start + kind + "its text is not sent)", Said(message), message);
        }

        // ---- Trail and events -------------------------------------------------------------------------------------------

        [Test]
        public void TheTrailOfEveryLevelGoesWithTheNextReport()
        {
            var sent = new List<Sent>();
            var reporter = Reporter(sent);
            var now = DateTime.UtcNow;
            Assert.False(reporter.Accept("Opening the package from /Users/Jane Doe/Downloads/fox.unitypackage", ToolStack, LogType.Log, now), "Info is below the level sent.");
            Assert.True(reporter.Accept("Mesh 12 is gone", ToolStack, LogType.Warning, now));
            reporter.Pump(now);
            Assert.False(reporter.Accept("Mesh 13 is gone", ToolStack, LogType.Warning, now.AddSeconds(1)), "Folded as a repeat…");
            reporter.Note("Placed 3 objects", LogType.Log, now.AddSeconds(2));
            reporter.Note("Placed 3 objects", LogType.Log, now.AddSeconds(3));
            Assert.True(reporter.Accept("The menu could not be planned " + CurrentToken + " " + new string('x', 500), ToolStack, LogType.Error, now.AddSeconds(4)));
            reporter.Pump(now.AddSeconds(20));
            Assert.AreEqual(2, sent.Count);

            var first = sent[0].Payload.browserInfo;
            Assert.AreEqual("log", first.kind);
            Assert.AreEqual(1, first.trail.Count, "Only what came before it.");
            Assert.AreEqual("INFO", first.trail[0].level);
            StringAssert.DoesNotContain("Jane", first.trail[0].text, "Masked like the message.");
            StringAssert.EndsWith("Z", first.trail[0].at);
            Assert.True(DateTime.TryParse(first.trail[0].at, null, System.Globalization.DateTimeStyles.RoundtripKind, out _));

            var second = sent[1].Payload.browserInfo.trail;
            CollectionAssert.AreEqual(new[] { "INFO", "WARN", "WARN", "INFO" }, second.ConvertAll(e => e.level), "Oldest first, the folded repeat included.");
            StringAssert.Contains("Mesh 13", second[2].text);
            StringAssert.Contains("(\u00D72)", second[3].text, "The same line in a row is counted.");
            Assert.False(second.Exists(e => e.text.Contains("menu")), "Its own line is the message, not the trail.");
        }

        [Test]
        public void TheTrailIsBoundedMaskedAndKeptAcrossScriptReloads()
        {
            var sent = new List<Sent>();
            var reporter = Reporter(sent);
            string key = keys[keys.Count - 1];
            var now = DateTime.UtcNow;
            for (int i = 0; i < 100; i++) reporter.Note("Step " + i + " " + new string('y', 400), LogType.Log, now);
            Assert.AreEqual(IssueTrail.Capacity, reporter.Trail.Count);
            reporter.Note("Signed in with " + CurrentToken, LogType.Log, now);
            reporter.Stop();
            var after = Reporter(sent, key: key);
            Assert.AreEqual(IssueTrail.Capacity, after.Trail.Count, "A script reload keeps it.");
            Assert.True(after.Accept("A problem", ToolStack, LogType.Warning, now));
            after.Pump(now);
            var trail = sent[0].Payload.browserInfo.trail;
            Assert.AreEqual(IssueTrail.SentLimit, trail.Count);
            Assert.True(trail.TrueForAll(e => e.text.Length <= IssueTrail.TextLimit));
            StringAssert.Contains("Signed in with", trail[trail.Count - 1].text, "The latest last.");
            StringAssert.DoesNotContain("11111111", trail[trail.Count - 1].text);
        }

        [Test]
        public void EachReportSaysWhereItComesFrom()
        {
            var sent = new List<Sent>();
            var reporter = Reporter(sent);
            var now = DateTime.UtcNow;
            Assert.True(reporter.Accept("A problem", ToolStack, LogType.Warning, now));
            reporter.Pump(now);
            var info = sent[0].Payload.browserInfo;
            Assert.AreEqual(Application.unityVersion, info.unityVersion);
            Assert.AreEqual(SystemInfo.operatingSystem, info.os);
            Assert.AreEqual(IssueContext.Session, info.session, "One id per editor run, the same for every report.");
            Assert.False(string.IsNullOrEmpty(info.session));
            Assert.IsNull(info.toolVersion, "Not an installed package.");
            Assert.False(string.IsNullOrEmpty(IssueContext.VersionOf("orbiters.toolkit")), "An installed tool's version.");
            Assert.IsNotNull(info.packages);
            Assert.LessOrEqual(info.packages.Count, IssueContext.PackageLimit);
            foreach (string id in info.packages.Keys) Assert.True(IssueContext.Named(id), id);
            Assert.True(IssueContext.Named("orbiters.myavatar") && IssueContext.Named("com.vrchat.avatars") && IssueContext.Named("com.vrcfury.vrcfury") &&
                        IssueContext.Named("com.poiyomi.toon") && !IssueContext.Named("com.unity.ugui"));
        }

        [Test]
        public void AnEventIsSentWhateverTheLevel()
        {
            var sent = new List<Sent>();
            var reporter = Reporter(sent);
            reporter.MinSeverityLevel = 4;
            var now = DateTime.UtcNow;
            Assert.False(reporter.Accept("Downloading", ToolStack, LogType.Log, now));
            Assert.True(reporter.Event("Gallery install done: item 12, 3 placed; 4.2 s", now, ToolStack));
            Assert.True(reporter.Event("Gallery install done: item 13, 2 placed; 3.1 s", now, ToolStack), "Events are not folded as one problem.");
            reporter.Pump(now);
            Assert.AreEqual(1, sent.Count);
            var payload = sent[0].Payload;
            Assert.AreEqual("INFO", payload.severity);
            Assert.AreEqual("Event", payload.errorType);
            Assert.AreEqual("event", payload.browserInfo.kind);
            Assert.AreEqual(string.Empty, payload.stackTrace);
            StringAssert.StartsWith("Gallery install done: item 12", payload.message);
            Assert.AreEqual(1, payload.browserInfo.trail.Count, "The trail before it.");
        }

        [Test]
        public void EventsAndShownMessagesFromTestsAreNeverQueued()
        {
            bool seen = false;
            var reporter = Reporter(null);
            reporter.TestsSeen = _ => seen = true;
            Assert.False(reporter.Event("Fit done", DateTime.UtcNow, ToolStack + "\nOrbiters.TestTool.Editor.Tests.FitTests:Case ()"));
            reporter.Event("Fit done");
            reporter.Shown("The export stopped", LogType.Error);
            Assert.True(seen);
            Assert.AreEqual(0, reporter.Queue.PendingCount);
            Assert.AreEqual(0, reporter.Trail.Count);
        }

        [Test]
        public void NothingIsKeptWhileSharingIsOff()
        {
            var reporter = Reporter(null);
            reporter.ShareIssueLogs = false;
            var now = DateTime.UtcNow;
            reporter.Note("A step", LogType.Log, now);
            Assert.False(reporter.Event("Fit done", now, ToolStack));
            Assert.False(reporter.Accept("A problem", ToolStack, LogType.Error, now));
            Assert.AreEqual(0, reporter.Trail.Count);
            Assert.AreEqual(0, reporter.Queue.PendingCount);
        }

        [Test]
        public void EventsNeverTakeTheBudgetOfWarningsAndErrors()
        {
            var sent = new List<Sent>();
            var reporter = Reporter(sent);
            string key = keys[keys.Count - 1];
            var now = DateTime.UtcNow;
            for (int i = 0; i < IssueReportQueue.EventQueueLimit + 5; i++) reporter.Event("Step " + i, now, ToolStack);
            Assert.AreEqual(IssueReportQueue.EventQueueLimit, reporter.Queue.PendingEvents, "Events wait in a bounded lane of their own.");
            Assert.True(reporter.Accept("An error", ToolStack, LogType.Error, now));
            reporter.Pump(now);
            Assert.AreEqual("An error", sent[0].Payload.message, "A log goes before the events that waited.");

            SessionState.SetInt("Orbiters.IssueReports." + key + ".Events", OrbitersIssueReporter.EventLimit);
            reporter.Pump(now.AddSeconds(10));
            Assert.AreEqual(1, sent.Count, "No event once their budget is spent.");
            Assert.AreEqual(0, reporter.Queue.PendingEvents);
            Assert.True(reporter.Accept("Another error", ToolStack, LogType.Error, now.AddSeconds(10)));
            reporter.Pump(now.AddSeconds(20));
            Assert.AreEqual(2, sent.Count, "Warnings and errors keep their own budget.");

            SessionState.SetInt("Orbiters.IssueReports." + key + ".Events", 0);
            SessionState.SetInt("Orbiters.IssueReports." + key + ".Sent", OrbitersIssueReporter.SessionLimit);
            Assert.True(reporter.Event("Fit done", now.AddSeconds(20), ToolStack));
            reporter.Pump(now.AddSeconds(30));
            Assert.AreEqual(3, sent.Count, "Spent warnings leave events their budget.");
            Assert.AreEqual("event", sent[2].Payload.browserInfo.kind);
        }

        [Test]
        public void WhatWasReportedIsRememberedAcrossScriptReloads()
        {
            var before = Reporter(null);
            string key = keys[keys.Count - 1];
            var now = DateTime.UtcNow;
            Assert.True(before.Accept("Mesh 12 is gone", "Orbiters.TestTool.X:Y ()", LogType.Warning, now));
            before.Pump(now);
            before.Stop();
            var after = Reporter(null, key: key);
            Assert.False(after.Accept("Mesh 13 is gone", "Orbiters.TestTool.X:Y ()", LogType.Warning, now.AddMinutes(1)), "The same problem within the hour.");
            Assert.True(after.Accept("Mesh 14 is gone", "Orbiters.TestTool.X:Y ()", LogType.Warning, now.AddMinutes(61)), "An hour later it goes again.");
        }

        // A warning still waiting when scripts reload was never reported: it is not taken for one after the reload.
        [Test]
        public void AWarningLeftWaitingByAScriptReloadIsReportedAfterIt()
        {
            var before = Reporter(null);
            string key = keys[keys.Count - 1];
            var now = DateTime.UtcNow;
            Assert.True(before.Accept("Mesh 12 is gone", ToolStack, LogType.Warning, now));
            Assert.True(before.Accept("Other problem", ToolStack, LogType.Warning, now));
            before.Pump(now);
            before.Stop();
            var after = Reporter(null, key: key);
            Assert.False(after.Accept("Mesh 13 is gone", ToolStack, LogType.Warning, now.AddMinutes(1)), "The one that went is remembered.");
            Assert.True(after.Accept("Other problem", ToolStack, LogType.Warning, now.AddMinutes(1)), "The one that waited was never reported.");
        }

        // ---- Review 2026-12-02 ------------------------------------------------------------------------------------------

        [Test]
        public void TurningSharingOffStopsTheReportOnItsWay()
        {
            CancellationToken seen = default;
            var pending = new TaskCompletionSource<bool>();
            var reporter = Reporter(null);
            reporter.Transport = (url, token, payload, cancel) => { seen = cancel; return pending.Task; };
            var now = DateTime.UtcNow;
            Assert.True(reporter.Accept("A problem", ToolStack, LogType.Warning, now));
            reporter.Pump(now);
            Assert.True(seen.CanBeCanceled);
            Assert.False(seen.IsCancellationRequested);
            reporter.ShareIssueLogs = false;
            Assert.True(seen.IsCancellationRequested, "Turn off cancels the request in flight.");
            pending.TrySetCanceled();
        }

        [Test]
        public void SharingTurnedOffWhileAReportIsMaskedKeepsItHome()
        {
            var sent = new List<Sent>();
            var reporter = Reporter(sent);
            string key = keys[keys.Count - 1];
            // Turned off in another editor while this one masks the report.
            reporter.Redactor = () => { EditorPrefs.SetBool(key + "_ShareIssueLogs", false); return Redactor(); };
            var now = DateTime.UtcNow;
            Assert.True(reporter.Accept("A problem", ToolStack, LogType.Warning, now));
            reporter.Pump(now);
            Assert.AreEqual(0, sent.Count, "Checked again right before the request.");
        }

        [Test]
        public void AReportKeepsTheTrailOfWhenItCameEvenIfManyLinesFollow()
        {
            var sent = new List<Sent>();
            var reporter = Reporter(sent);
            var now = DateTime.UtcNow;
            reporter.Note("Opened the drop", LogType.Log, now);
            Assert.True(reporter.Accept("A problem", ToolStack, LogType.Warning, now));
            for (int i = 0; i < IssueTrail.Capacity + 10; i++) reporter.Note("Later line " + i, LogType.Log, now);
            reporter.Pump(now);
            var trail = sent[0].Payload.browserInfo.trail;
            Assert.AreEqual(1, trail.Count);
            StringAssert.Contains("Opened the drop", trail[0].text, "Taken when the report came, not when it went.");
        }

        [Test]
        public void ShownIsForFailuresAndTakesNoStackTraceForWhatIsNotQueued()
        {
            bool stackTaken = false;
            var reporter = Reporter(null);
            // Called from this test, a stack trace taken would be seen as a test's.
            reporter.TestsSeen = _ => stackTaken = true;
            reporter.Shown("Saved 3 materials", LogType.Log);
            Assert.False(stackTaken);
            Assert.AreEqual(0, reporter.Trail.Count, "A success is not a shown record.");

            reporter.MinSeverityLevel = 3;
            reporter.Shown("Could not apply the textures");
            Assert.False(stackTaken, "Below the level sent: only the trail.");
            Assert.AreEqual(1, reporter.Trail.Count);

            reporter.MinSeverityLevel = 2;
            Assert.True(reporter.Accept(OrbitersIssueReporter.ShownPrefix + "The export stopped", ToolStack, LogType.Warning, DateTime.UtcNow));
            reporter.Shown("The export stopped");
            Assert.False(stackTaken, "A repeat within the hour: only the trail.");

            for (int i = 0; i < IssueReportQueue.EventQueueLimit; i++) reporter.Event("Step " + i, DateTime.UtcNow, ToolStack);
            reporter.Event("One more step");
            Assert.False(stackTaken, "An event that would not be queued takes no stack trace.");
        }

        [Test]
        public void NamesAreTakenOutOfShownTextsAsWholeWords()
        {
            string text = OrbitersIssueReporter.WithoutNames("Mira Commission Jacket could not be added to Foxy: Jacket's armature is missing (Jacketed).",
                "Mira Commission Jacket", "Foxy", "Jacket", null, "x");
            Assert.AreEqual("[name] could not be added to [name]: [name]'s armature is missing (Jacketed).", text);
        }

        [Test]
        public void TrailLinesLoseFileNamesAndQuotedNames()
        {
            string line = Redactor().RedactTrail("[MCB] Exported version 1.2's model Body.fbx to C:\\Users\\Jane Doe\\Exports\\Mira Body V5.fbx (2 MB); avatar 'Fox Avatar' applied.", 300);
            StringAssert.DoesNotContain("Body", line);
            StringAssert.DoesNotContain("Mira", line);
            StringAssert.DoesNotContain("Fox Avatar", line);
            StringAssert.Contains("[file].fbx", line);
            StringAssert.Contains("'[name]'", line);
            StringAssert.Contains("Exported version", line);
        }

        [Test]
        public void OnlyKnownPackagesAndCleanVersionsAreNamed()
        {
            Assert.True(IssueContext.Named("orbiters.myavatar") && IssueContext.Named("com.vrchat.avatars") && IssueContext.Named("com.vrcfury.vrcfury"));
            Assert.False(IssueContext.Named("orbiters.janes-secret-outfit"), "A member's own embedded package is never named.");
            Assert.False(IssueContext.Named("com.vrchat.janes-fork"));
            Assert.True(IssueContext.Named("com.unity.burst"), "It compiles the tools' loops, and may fail to.");
            Assert.AreEqual("1.2.3-beta.1+build.5", IssueContext.CleanVersion("1.2.3-beta.1+build.5"));
            Assert.AreEqual("1.0jane", IssueContext.CleanVersion("1.0 <jane>"));
            Assert.AreEqual(IssueContext.VersionLimit, IssueContext.CleanVersion(new string('9', 200)).Length);
            Assert.IsNull(IssueContext.CleanVersion(" <> "));
        }

        // The Test Runner's callbacks keep reporting quiet for the whole run, whatever the time and the polls.
        [Test]
        public void ReportingIsQuietForTheWholeTestRun()
        {
            Assert.True(IssueReporting.TestRunning, "Told by the Test Runner that this run started.");
            Assert.True(IssueReporting.Quiet(DateTime.MaxValue.AddDays(-1)));
        }

        [Test]
        public void SharingTurnedOffInAnotherEditorStopsSending()
        {
            var sent = new List<Sent>();
            var reporter = Reporter(sent);
            var now = DateTime.UtcNow;
            Assert.True(reporter.Accept("A problem", "Orbiters.TestTool.X:Y ()", LogType.Warning, now));
            EditorPrefs.SetBool(keys[keys.Count - 1] + "_ShareIssueLogs", false);
            reporter.Pump(now);
            Assert.AreEqual(0, sent.Count);
            Assert.False(reporter.Sharing);
        }

        [Test]
        public void TestsLogsAreNeverQueued()
        {
            bool seen = false;
            var reporter = Reporter(null);
            reporter.TestsSeen = _ => seen = true;
            Assert.False(reporter.Accept("Fixture failure", "Orbiters.TestTool.X:Y ()\nOrbiters.TestTool.Editor.Tests.SomeTests:Case ()", LogType.Exception, DateTime.UtcNow));
            Assert.True(seen, "Reporting pauses for every tool.");
            Assert.AreEqual(0, reporter.Queue.PendingCount);
        }

        [Test]
        public void ALoggerFeedIsConnectedOnlyWhileSharing()
        {
            var calls = new List<bool>();
            var reporter = Reporter(null, feed: (_, on) => calls.Add(on), share: false);
            reporter.ShareIssueLogs = true;
            reporter.ShareIssueLogs = true;
            reporter.ShareIssueLogs = false;
            CollectionAssert.AreEqual(new[] { true, false }, calls);
        }

        [Test]
        public void SharingIsOnUntilThePersonTurnsItOff()
        {
            var reporter = Reporter(null, share: false);
            reporter.Refresh();
            Assert.False(reporter.HasChoice, "Nobody chose yet.");
            Assert.True(reporter.ShareIssueLogs, "On until the person turns it off.");
            Assert.True(reporter.Accept("A warning", "Orbiters.TestTool.X:Y ()", LogType.Warning, DateTime.UtcNow));
            int changes = 0;
            reporter.Changed += () => changes++;
            reporter.ShareIssueLogs = false;
            Assert.Greater(changes, 0, "The notice and the switches follow.");
            Assert.True(reporter.HasChoice);
            Assert.False(reporter.NoticeNeeded);
            Assert.False(reporter.ShareIssueLogs, "The person's choice is kept.");
            Assert.False(reporter.Accept("Another warning", "Orbiters.TestTool.X:Z ()", LogType.Warning, DateTime.UtcNow));
            Assert.AreEqual(0, reporter.Queue.PendingCount, "What waited goes with the choice.");
        }

        [Test]
        public void TheSwitchSaysWhatIsSent()
        {
            string text = Reporter(null, share: false).ConsentText;
            StringAssert.Contains("Test Tool", text);
            StringAssert.Contains("stack traces", text);
            StringAssert.Contains("also those it shows you in its window", text);
            StringAssert.Contains("latest log lines", text);
            StringAssert.Contains("never file, item or avatar names", text);
            StringAssert.Contains("random id", text);
            StringAssert.Contains("every Unity project on this computer", text);
            StringAssert.Contains("Orbiters account", text);
            StringAssert.Contains("On until you turn it off", text);
            StringAssert.DoesNotContain("Off by default", text);
        }
    }
}
