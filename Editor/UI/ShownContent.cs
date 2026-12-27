using System;
using UnityEngine.UIElements;

namespace Orbiters.Toolkit.Editor
{
    /// <summary>
    /// Content built when it is first on screen. Unity asks every Inspector tab for its custom inspectors at each selection,
    /// the tabs hidden behind others too: with many tabs one click builds the same inspector many times, and what a hidden
    /// copy listens to is never let go (it was never on screen, so it never leaves it either).
    /// </summary>
    public static class ShownContent
    {
        /// <summary>
        /// Runs <paramref name="build"/> once: now when <paramref name="element"/> is on screen, else when it first gets
        /// there (its hidden tab opened). Never when it never does.
        /// </summary>
        public static void WhenShown(this VisualElement element, Action build)
        {
            if (element == null) throw new ArgumentNullException(nameof(element));
            if (build == null) throw new ArgumentNullException(nameof(build));
            if (element.panel != null) { build(); return; }
            void Shown(AttachToPanelEvent _)
            {
                element.UnregisterCallback<AttachToPanelEvent>(Shown);
                build();
            }
            element.RegisterCallback<AttachToPanelEvent>(Shown);
        }
    }
}
