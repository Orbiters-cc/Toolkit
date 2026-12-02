using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Orbiters.Toolkit.Editor
{
    /// <summary>
    /// The card that tells the person, once on this computer, that a tool's warnings and errors are sent to Orbiters
    /// (<see cref="OrbitersIssueReporter"/>): a shield, "Error reports are on", one line, "What is sent? · Turn off" and
    /// "Got it". Shown until the person answers it here or with the tool's switch (<see cref="OrbitersIssueReporter.NoticeNeeded"/>);
    /// Got it keeps sending, Turn off stops it, What is sent opens the reporter's consent text in place. The reporter sends
    /// nothing before a card was really in view once (<see cref="OrbitersIssueReporter.NoticeShown"/>): laid out, inside the
    /// visible part of its scroll views and window, for half a second (<see cref="InView"/>), or answered. Each tool
    /// places it at the bottom of its page and gives it its margins; it hides itself when it is not needed.
    /// </summary>
    public sealed class DiagnosticsNotice : VisualElement
    {
        private const string StyleSheetPath = "Packages/orbiters.toolkit/Editor/UI/diagnostics-notice.uss";
        // The card fades and slides away before it leaves the page (orbiters-diagnostics-notice--leaving).
        private const long LeaveMilliseconds = 200;
        private static readonly Color Accent = new Color32(0, 218, 109, 255);

        private readonly OrbitersIssueReporter reporter;
        private readonly string whereToChange;
        private VisualElement card;
        private bool leaving;
        private IVisualElementScheduledItem watch;
        private double inViewSince = -1;
        // How long and how much of the card must be in view for the person to have been told.
        private const double SeenSeconds = 0.5;
        private const float SeenHeight = 24f;

        /// <param name="reporter">The tool's reporter.</param>
        /// <param name="whereToChange">Where its switch is, after "You can change it any time ": "under Advanced Options".</param>
        public DiagnosticsNotice(OrbitersIssueReporter reporter, string whereToChange)
        {
            this.reporter = reporter ?? throw new ArgumentNullException(nameof(reporter));
            this.whereToChange = whereToChange;
            UiStyles.Attach(this, StyleSheetPath);
            AddToClassList("orbiters-diagnostics");
            // Answered elsewhere (the switch, another window) while it showed: it follows.
            RegisterCallback<AttachToPanelEvent>(_ =>
            {
                reporter.Changed -= Rebuild; reporter.Changed += Rebuild; Rebuild();
                watch ??= schedule.Execute(Watch).Every(250);
                watch.Resume();
            });
            RegisterCallback<DetachFromPanelEvent>(_ => { reporter.Changed -= Rebuild; watch?.Pause(); inViewSince = -1; });
            Rebuild();
        }

        /// <summary>The person answered: true for Got it, false for Turn off (after the choice is saved).</summary>
        public event Action<bool> Answered;

        private void Rebuild()
        {
            if (leaving) return;
            bool needed = reporter.NoticeNeeded;
            style.display = needed ? DisplayStyle.Flex : DisplayStyle.None;
            if (!needed)
            {
                card?.RemoveFromHierarchy();
                card = null;
                return;
            }

            if (card != null) return;
            card = Build();
            Add(card);
        }

        private VisualElement Build()
        {
            var notice = new VisualElement();
            notice.AddToClassList("orbiters-diagnostics-notice");
            notice.Add(Icon());

            var body = new VisualElement();
            body.AddToClassList("orbiters-diagnostics-notice__body");
            var title = new Label("Error reports are on");
            title.AddToClassList("orbiters-diagnostics-notice__title");
            body.Add(title);
            var text = new Label(reporter.ToolName + " sends its own warnings and errors to Orbiters so they get fixed. Personal details are removed first.");
            text.AddToClassList("orbiters-diagnostics-notice__text");
            body.Add(text);

            string where = string.IsNullOrEmpty(whereToChange) ? string.Empty : " You can change it any time " + whereToChange + ".";
            var details = new Label(reporter.ConsentText + where);
            details.AddToClassList("orbiters-diagnostics-notice__details");
            details.style.display = DisplayStyle.None;

            var links = new VisualElement();
            links.AddToClassList("orbiters-diagnostics-notice__links");
            var whatIsSent = Link("What is sent?", null);
            ButtonInteraction.RegisterImmediateClick(whatIsSent, () =>
            {
                bool open = details.style.display == DisplayStyle.None;
                details.style.display = open ? DisplayStyle.Flex : DisplayStyle.None;
                whatIsSent.text = open ? "Hide details" : "What is sent?";
            });
            links.Add(whatIsSent);
            var dot = new Label("·");
            dot.AddToClassList("orbiters-diagnostics-notice__dot");
            links.Add(dot);
            links.Add(Link("Turn off", () => Answer(false, notice)));
            body.Add(links);
            body.Add(details);
            notice.Add(body);

            var gotIt = new Button { text = "Got it" };
            gotIt.AddToClassList("orbiters-diagnostics-notice__confirm");
            ButtonInteraction.RegisterImmediateClick(gotIt, () => Answer(true, notice));
            notice.Add(gotIt);

            return notice;
        }

        // Told once the card was really in view for a moment: laid out alone (a window never shown, or the card scrolled
        // out of sight below the page) does not count.
        private void Watch()
        {
            if (card == null || reporter.NoticeShown || card.panel == null)
            {
                inViewSince = -1;
                return;
            }

            if (!InView(card))
            {
                inViewSince = -1;
                return;
            }

            double now = UnityEditor.EditorApplication.timeSinceStartup;
            if (inViewSince < 0)
            {
                inViewSince = now;
            }
            else if (now - inViewSince >= SeenSeconds)
            {
                reporter.NoticeShown = true;
            }
        }

        /// <summary>Whether <paramref name="element"/> is shown and enough of it lies inside every scroll view around it and its panel.</summary>
        internal static bool InView(VisualElement element)
        {
            var clips = new List<Rect>();
            for (var e = element; e != null; e = e.hierarchy.parent)
            {
                var style = e.resolvedStyle;
                if (style.display == DisplayStyle.None || style.visibility == Visibility.Hidden || style.opacity <= 0.01f)
                {
                    return false;
                }

                if (e is ScrollView scroll && scroll.contentViewport != null)
                {
                    clips.Add(scroll.contentViewport.worldBound);
                }
            }

            if (element.panel?.visualTree != null)
            {
                clips.Add(element.panel.visualTree.worldBound);
            }

            return Seen(element.worldBound, clips);
        }

        /// <summary>
        /// Whether a card at <paramref name="card"/> shows enough inside all of <paramref name="clips"/> (its scroll views'
        /// viewports and its window): <see cref="SeenHeight"/> points of it, or all of a smaller one.
        /// </summary>
        internal static bool Seen(Rect card, IEnumerable<Rect> clips)
        {
            if (float.IsNaN(card.width) || float.IsNaN(card.height) || card.width <= 0f || card.height <= 0f)
            {
                return false;
            }

            float xMin = card.xMin, xMax = card.xMax, yMin = card.yMin, yMax = card.yMax;
            foreach (var clip in clips)
            {
                if (float.IsNaN(clip.width) || float.IsNaN(clip.height))
                {
                    return false;
                }

                xMin = Mathf.Max(xMin, clip.xMin); xMax = Mathf.Min(xMax, clip.xMax);
                yMin = Mathf.Max(yMin, clip.yMin); yMax = Mathf.Min(yMax, clip.yMax);
            }

            return xMax - xMin > 0f && yMax - yMin >= Mathf.Min(SeenHeight, card.height);
        }

        // The choice is saved at once; the card then leaves smoothly.
        private void Answer(bool share, VisualElement notice)
        {
            if (leaving) return;
            leaving = true;
            notice.SetEnabled(false);
            notice.AddToClassList("orbiters-diagnostics-notice--leaving");
            reporter.ShareIssueLogs = share;
            Answered?.Invoke(share);
            notice.schedule.Execute(() =>
            {
                leaving = false;
                Rebuild();
            }).StartingIn(LeaveMilliseconds);
        }

        private static Button Link(string label, Action onClick)
        {
            var button = new Button { text = label };
            button.AddToClassList("orbiters-diagnostics-notice__link");
            if (onClick != null) ButtonInteraction.RegisterImmediateClick(button, onClick);
            return button;
        }

        // A small shield with a check, in Orbiters' green, on a soft tile.
        private static VisualElement Icon()
        {
            var tile = new VisualElement();
            tile.AddToClassList("orbiters-diagnostics-notice__icon");
            var shield = new VisualElement();
            shield.AddToClassList("orbiters-diagnostics-notice__shield");
            shield.generateVisualContent += context =>
            {
                var rect = shield.contentRect;
                float w = rect.width, h = rect.height;
                if (w <= 0f || h <= 0f) return;
                var painter = context.painter2D;
                painter.lineWidth = 1.5f;
                painter.lineJoin = LineJoin.Round;
                painter.lineCap = LineCap.Round;
                painter.strokeColor = Accent;
                painter.fillColor = new Color(Accent.r, Accent.g, Accent.b, 0.16f);
                painter.BeginPath();
                painter.MoveTo(new Vector2(w * 0.5f, 1f));
                painter.LineTo(new Vector2(w - 1.5f, h * 0.2f));
                painter.LineTo(new Vector2(w - 1.5f, h * 0.48f));
                painter.BezierCurveTo(new Vector2(w - 1.5f, h * 0.76f), new Vector2(w * 0.74f, h * 0.92f), new Vector2(w * 0.5f, h - 1f));
                painter.BezierCurveTo(new Vector2(w * 0.26f, h * 0.92f), new Vector2(1.5f, h * 0.76f), new Vector2(1.5f, h * 0.48f));
                painter.LineTo(new Vector2(1.5f, h * 0.2f));
                painter.ClosePath();
                painter.Fill();
                painter.Stroke();
                painter.BeginPath();
                painter.MoveTo(new Vector2(w * 0.31f, h * 0.5f));
                painter.LineTo(new Vector2(w * 0.45f, h * 0.64f));
                painter.LineTo(new Vector2(w * 0.7f, h * 0.36f));
                painter.Stroke();
            };
            tile.Add(shield);
            return tile;
        }
    }
}
