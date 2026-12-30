using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace Orbiters.Toolkit.Editor
{
    /// <summary>
    /// The card that asks the person, once on this computer, about a tool's warnings and errors going to Orbiters
    /// (<see cref="OrbitersIssueReporter"/>): a shield, "Error reports", what is sent once they press Got it, "What is sent? ·
    /// Turn off" and "Got it". Shown until the person answers it here or with the tool's switch
    /// (<see cref="OrbitersIssueReporter.NoticeNeeded"/>), and nothing is sent before: Got it sends what waited and what
    /// follows, Turn off drops it, What is sent opens the reporter's consent text in place. Each tool places it at the bottom of its page and gives it its margins; it hides itself when it is not needed.
    /// </summary>
    public sealed class DiagnosticsNotice : VisualElement
    {
        private const string StyleSheetPath = "Packages/orbiters.toolkit/Editor/UI/diagnostics-notice.uss";
        // The card fades and slides away before it leaves the page (orbiters-diagnostics-notice--leaving).
        private const long LeaveMilliseconds = 200;
        private static readonly Color Accent = new Color32(0, 218, 109, 255);

        private readonly OrbitersIssueReporter reporter;
        private readonly string whereToChange;
        private readonly string also;
        private VisualElement card;
        private bool leaving;

        /// <param name="reporter">The tool's reporter.</param>
        /// <param name="whereToChange">Where its switch is, after "You can change it any time ": "under Advanced Options".</param>
        /// <param name="also">What else the tool does only once Got it is pressed, as a sentence of its own; none when null.</param>
        public DiagnosticsNotice(OrbitersIssueReporter reporter, string whereToChange, string also = null)
        {
            this.reporter = reporter ?? throw new ArgumentNullException(nameof(reporter));
            this.whereToChange = whereToChange;
            this.also = also;
            UiStyles.Attach(this, StyleSheetPath);
            AddToClassList("orbiters-diagnostics");
            // Answered elsewhere (the switch, another window) while it showed: it follows.
            RegisterCallback<AttachToPanelEvent>(_ => { reporter.Changed -= Rebuild; reporter.Changed += Rebuild; Rebuild(); });
            RegisterCallback<DetachFromPanelEvent>(_ => reporter.Changed -= Rebuild);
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
            var title = new Label("Error reports");
            title.AddToClassList("orbiters-diagnostics-notice__title");
            body.Add(title);
            var text = new Label("Once you press Got it, " + reporter.ToolName + " sends its own warnings and errors to Orbiters so they get fixed. " +
                                 "Personal details are removed first." + (string.IsNullOrEmpty(also) ? string.Empty : " " + also));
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
