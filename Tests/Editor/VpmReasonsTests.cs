using System;
using System.Text.RegularExpressions;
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
