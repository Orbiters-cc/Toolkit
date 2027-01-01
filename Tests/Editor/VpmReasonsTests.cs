using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading;
using NUnit.Framework;
using Orbiters.Toolkit.Editor.Vpm;
using UnityEngine;
using UnityEngine.TestTools;

namespace Orbiters.Toolkit.Editor.Tests
{
    /// <summary>A failed install says VPM's reason, which its library only writes to the Console.</summary>
    public sealed class VpmReasonsTests
    {
        [Test] public void AFailureSaysWhatVpmWroteWhileItRan()
        {
            LogAssert.Expect(LogType.Error, new Regex("Failed to add package some.tool"));
            var log = Type.GetType("VRC.PackageManagement.VRCLibLogger, vpm-core-lib", true).GetMethod("LogError", new[] { typeof(string) });
            bool done = VpmReasons.Try(() => { log.Invoke(null, new object[] { "Failed to add package some.tool: Access is denied." }); return false; }, out string reason);
            Assert.That(done, Is.False);
            Assert.That(reason, Is.EqualTo(": Failed to add package some.tool: Access is denied."));
        }

        // Applying a plan runs its steps on workers, where Unity may refuse to start listening to the Console ("SetLogCallbackDefined
        // can only be called from the main thread"; not in every run, so this looks at who listens).
        [Test] public void AStepOnAWorkerStartsNoListenerAndSaysWhatVpmWrote()
        {
            LogAssert.Expect(LogType.Error, new Regex("Failed to add package some.tool"));
            var log = Type.GetType("VRC.PackageManagement.VRCLibLogger, vpm-core-lib", true).GetMethod("LogError", new[] { typeof(string) });
            var listeners = typeof(Application).GetField("s_LogCallbackHandlerThreaded", BindingFlags.NonPublic | BindingFlags.Static);
            Assert.That(listeners, Is.Not.Null);
            object before = listeners.GetValue(null), during = null;
            string reason = null;
            bool done = true;
            Exception failure = null;
            var worker = new Thread(() =>
            {
                try
                {
                    done = VpmReasons.Try(() =>
                    {
                        during = listeners.GetValue(null);
                        log.Invoke(null, new object[] { "Failed to add package some.tool: Access is denied." });
                        return false;
                    }, out reason);
                }
                catch (Exception ex) { failure = ex; }
            });
            worker.Start();
            worker.Join();
            Assert.That(failure, Is.Null);
            Assert.That(during, Is.SameAs(before));
            Assert.That(done, Is.False);
            Assert.That(reason, Is.EqualTo(": Failed to add package some.tool: Access is denied."));
        }

        [UnityTest] public IEnumerator APlanAppliedInTheBackgroundReachesVpm()
        {
            // VPM never removes the SDK's base: the plan stops there, and neither the project nor VPM's settings change.
            LogAssert.ignoreFailingMessages = true;
            var plan = new VpmDependencyPlan();
            plan.Steps.Add(new VpmPlanStep { Id = "com.vrchat.base", DisplayName = "VRChat SDK", From = "3", Action = VpmStepAction.Remove });
            var applying = VpmPlanInstaller.ApplyAsync(plan, null, reload: false);
            double until = UnityEditor.EditorApplication.timeSinceStartup + 120;
            while (!applying.IsCompleted && UnityEditor.EditorApplication.timeSinceStartup < until) yield return null;
            LogAssert.ignoreFailingMessages = false;
            Assert.That(applying.IsCompleted, Is.True);
            Assert.That(applying.Result.Success, Is.False);
            Assert.That(applying.Result.Errors.Single(), Is.EqualTo("VPM could not remove VRChat SDK 3."));
        }

        [Test] public void ASuccessOrAFailureWithoutAReasonOnlyEndsTheSentence()
        {
            Assert.That(VpmReasons.Try(() => true, out string reason), Is.True);
            Assert.That(reason, Is.EqualTo("."));
            Assert.That(VpmReasons.Try(() => false, out reason), Is.False);
            Assert.That(reason, Is.EqualTo("."));
        }

        [Test] public void TheReasonIsShortOnOneLineAndSaidOnce()
        {
            Assert.That(VpmReasons.Sentence(new[] { "[ERR] No space\n left.", "No space left", "Second", "Third" }), Is.EqualTo(": No space left; Second."));
            Assert.That(VpmReasons.Sentence(new[] { new string('a', 900) }).Length, Is.LessThan(310));
        }

        [Test] public void OnlyVpmsOwnEntriesCount()
        {
            Assert.That(VpmReasons.IsVpm("Serilog.Core.Logger:Write\nVRC.PackageManagement.VRCLibLogger:LogError (string)"), Is.True);
            Assert.That(VpmReasons.IsVpm("SomeOtherTool:Update ()"), Is.False);
        }
    }
}
