#if ORBITERS_TEST_FRAMEWORK
using UnityEditor;
using UnityEditor.TestTools.TestRunner.Api;
using UnityEngine;

namespace Orbiters.Toolkit.Editor
{
    /// <summary>
    /// The Test Runner's run started and finished callbacks (its public API) make issue reporting quiet for a whole test
    /// run (<see cref="IssueReporting.TestRunStarted"/>): a test that only logs Info, between the once-a-second polls,
    /// never leaves its lines in a later report's trail. Registered again at each script reload.
    /// </summary>
    [InitializeOnLoad]
    internal static class IssueTestRuns
    {
        static IssueTestRuns()
        {
            try
            {
                ScriptableObject.CreateInstance<TestRunnerApi>().RegisterCallbacks(new Callbacks());
            }
            catch (System.Exception)
            {
                // Without them, the poll in IssueReporting stands in.
            }
        }

        private sealed class Callbacks : ICallbacks
        {
            public void RunStarted(ITestAdaptor testsToRun) => IssueReporting.TestRunStarted();
            public void RunFinished(ITestResultAdaptor result) => IssueReporting.TestRunFinished();
            public void TestStarted(ITestAdaptor test) { }
            public void TestFinished(ITestResultAdaptor result) { }
        }
    }
}
#endif
