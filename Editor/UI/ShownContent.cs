using System;
using System.Collections.Generic;
using System.Diagnostics;
using UnityEditor;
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

        /// <summary>
        /// Fills <paramref name="element"/> a few milliseconds per editor frame, in the order of <paramref name="steps"/>: what
        /// is below the first screen of a long page does not hold up the click that opens it. Until it is full the element keeps
        /// the height it had last time under <paramref name="heightKey"/>, so that nothing below moves and a scrolled page stays
        /// where it was. Gone from the screen before the end, the rest is never built.
        /// </summary>
        public static StepwiseContent FillInSteps(this VisualElement element, IEnumerable<Action> steps, string heightKey) =>
            new StepwiseContent(element ?? throw new ArgumentNullException(nameof(element)), steps ?? throw new ArgumentNullException(nameof(steps)), heightKey);
    }

    /// <summary>The filling of an element over several frames (<see cref="ShownContent.FillInSteps"/>).</summary>
    public sealed class StepwiseContent
    {
        private const double MillisecondsPerFrame = 8;
        private readonly VisualElement element;
        private readonly Queue<Action> left;
        private readonly string heightKey;
        private readonly IVisualElementScheduledItem work;
        private bool running;

        public bool Done => left.Count == 0;

        internal StepwiseContent(VisualElement element, IEnumerable<Action> steps, string heightKey)
        {
            this.element = element;
            this.heightKey = "Orbiters.StepwiseContent." + heightKey;
            left = new Queue<Action>(steps);
            float height = SessionState.GetFloat(this.heightKey, 0f);
            if (height > 0f) element.style.minHeight = height;
            element.RegisterCallback<GeometryChangedEvent>(e =>
            {
                if (Done && e.newRect.height > 0f) SessionState.SetFloat(this.heightKey, e.newRect.height);
            });
            work = element.schedule.Execute(() => Run(MillisecondsPerFrame)).Every(0);
        }

        /// <summary>Builds what is left now: something in it is asked for.</summary>
        public void Finish() => Run(double.PositiveInfinity);

        private void Run(double milliseconds)
        {
            // A step asking for the whole page while it is being built.
            if (running) return;
            running = true;
            var clock = Stopwatch.StartNew();
            try
            {
                while (left.Count > 0)
                {
                    // One card that fails does not take those after it with it.
                    try { left.Dequeue()(); }
                    catch (Exception ex) { UnityEngine.Debug.LogException(ex); }
                    if (clock.Elapsed.TotalMilliseconds >= milliseconds) break;
                }
            }
            finally { running = false; }
            if (left.Count > 0) return;
            work.Pause();
            element.style.minHeight = StyleKeyword.Null;
        }
    }
}
