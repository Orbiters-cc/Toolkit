using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace Orbiters.Toolkit.Editor.Tests
{
    public sealed class ShownContentTests
    {
        private EditorWindow window;

        [TearDown]
        public void TearDown() { if (window) Object.DestroyImmediate(window); }

        [Test]
        public void ContentNeverOnScreenIsNeverBuilt()
        {
            int built = 0;
            var element = new VisualElement();
            element.WhenShown(() => built++);
            new VisualElement().Add(element);
            Assert.AreEqual(0, built, "under a parent that is on no screen either");
        }

        [Test]
        public void ContentIsBuiltOnceWhenFirstOnScreen()
        {
            int built = 0;
            var element = new VisualElement();
            element.WhenShown(() => { built++; element.Add(new Label("content")); });
            window = ScriptableObject.CreateInstance<EditorWindow>();
            // An editor panel stands for the screen: nothing opens on the desktop.
            var panel = Panel(window);
            panel.Add(element);
            Assert.AreEqual(1, built);
            Assert.IsNotNull(element.Q<Label>().panel, "what it built is on screen with it");
            element.RemoveFromHierarchy();
            panel.Add(element);
            Assert.AreEqual(1, built, "shown again: kept as it was");
            var late = new VisualElement();
            panel.Add(late);
            late.WhenShown(() => built++);
            Assert.AreEqual(2, built, "already on screen: built at once");
        }

        [Test]
        public void ALongPageIsBuiltInOrderAndKeepsItsHeightMeanwhile()
        {
            string key = "test " + System.Guid.NewGuid().ToString("N");
            SessionState.SetFloat("Orbiters.StepwiseContent." + key, 900f);
            try
            {
                var page = new VisualElement();
                StepwiseContent filling = null;
                filling = page.FillInSteps(new System.Action[]
                {
                    () => page.Add(new Label("a")),
                    () => throw new System.InvalidOperationException("a card that fails"),
                    // A card asking for the whole page while it is built itself.
                    () => { filling.Finish(); page.Add(new Label("b")); },
                    () => page.Add(new Label("c")),
                }, key);
                Assert.AreEqual(0, page.childCount, "nothing holds up the click");
                Assert.AreEqual(900f, page.style.minHeight.value.value, "as high as last time");
                LogAssert.Expect(LogType.Exception, new System.Text.RegularExpressions.Regex("a card that fails"));
                filling.Finish();
                CollectionAssert.AreEqual(new[] { "a", "b", "c" }, page.Query<Label>().ToList().ConvertAll(l => l.text));
                Assert.IsTrue(filling.Done);
                Assert.AreEqual(StyleKeyword.Null, page.style.minHeight.keyword, "its own height again");
            }
            finally { SessionState.EraseFloat("Orbiters.StepwiseContent." + key); }
        }

        // The root of an editor panel without a window on the desktop.
        private static VisualElement Panel(ScriptableObject owner)
        {
            var type = typeof(VisualElement).Assembly.GetType("UnityEngine.UIElements.Panel");
            var panel = (IPanel)type.GetMethod("CreateEditorPanel", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic).Invoke(null, new object[] { owner });
            return panel.visualTree;
        }
    }
}
