using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

namespace Orbiters.Toolkit.Editor.Tests
{
    public sealed class SettingsWindowTests
    {
        [Test]
        public void TheServerSwitchSaysItIsForDevelopmentOnly()
        {
            var window = ScriptableObject.CreateInstance<OrbitersSettingsWindow>();
            try
            {
                window.CreateGUI();
                var warning = window.rootVisualElement.Q("development-warning");
                Assert.IsNotNull(warning);
                Assert.IsNotNull(warning.parent.Q<SegmentedControl>(), "It stands beside the switch.");
                Assert.IsTrue(warning.Query<Label>().ToList().Exists(label => label.text == OrbitersEnvironment.DevelopmentWarning));
            }
            finally { Object.DestroyImmediate(window); }
        }
    }
}
