using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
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

        // The root of an editor panel without a window on the desktop.
        private static VisualElement Panel(ScriptableObject owner)
        {
            var type = typeof(VisualElement).Assembly.GetType("UnityEngine.UIElements.Panel");
            var panel = (IPanel)type.GetMethod("CreateEditorPanel", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic).Invoke(null, new object[] { owner });
            return panel.visualTree;
        }
    }
}
