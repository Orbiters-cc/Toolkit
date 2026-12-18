using System;
using System.Linq;
using UnityEditor;
using UnityEngine.UIElements;

namespace Orbiters.Toolkit.Editor.Vpm
{
    /// <summary>
    /// A <see cref="VpmDependencyPlan"/> shown before anything changes: each package to install or update with who needs
    /// it, those that already fit, the repositories that will be added, and what blocks the plan. Confirm applies it.
    /// </summary>
    public sealed class DependencyPlanView : VisualElement
    {
        private const string StyleSheetPath = "Packages/orbiters.toolkit/Editor/Vpm/dependency-prompt.uss";
        public VpmDependencyPlan Plan { get; }
        private readonly Button confirm, cancel;
        private VisualElement progress, fill;
        private Label progressText;

        public DependencyPlanView(VpmDependencyPlan plan, string title, Action<VpmDependencyPlan> confirmed, Action cancelled, string confirmLabel = null)
        {
            Plan = plan;
            var sheet = AssetDatabase.LoadAssetAtPath<StyleSheet>(StyleSheetPath);
            if (sheet) styleSheets.Add(sheet);
            AddToClassList("orbiters-plan");
            var heading = new Label(title); heading.AddToClassList("orbiters-plan__title"); Add(heading);
            foreach (var step in plan.Steps.OrderBy(s => s.Action == VpmStepAction.Keep ? 1 : 0))
            {
                var row = new VisualElement(); row.AddToClassList("orbiters-plan__row"); Add(row);
                var dot = new VisualElement(); dot.AddToClassList("orbiters-plan__dot"); dot.AddToClassList("orbiters-plan__dot--" + step.Action.ToString().ToLowerInvariant()); row.Add(dot);
                var texts = new VisualElement(); texts.AddToClassList("orbiters-plan__texts"); row.Add(texts);
                var name = new Label(VpmDependencyPlan.Describe(step)); name.AddToClassList("orbiters-plan__name"); texts.Add(name);
                string detail = step.Action == VpmStepAction.Keep ? null
                    : !string.IsNullOrEmpty(step.Reason) ? step.Reason : step.RequiredBy.Count > 0 ? "Needed by " + string.Join(", ", step.RequiredBy) : null;
                if (!string.IsNullOrEmpty(detail)) { var info = new Label(detail); info.AddToClassList("orbiters-plan__detail"); texts.Add(info); }
            }
            var repositories = plan.Repositories.Where(url => !VpmDependencies.RepositoryAdded(url)).ToList();
            if (repositories.Count > 0)
            {
                // They go into the user's Creator Companion settings, shared by every project: each is named in full.
                var note = new Label("Adds " + (repositories.Count == 1 ? "this VPM repository" : "these VPM repositories") + " to your Creator Companion (every project uses them): " +
                                     string.Join(", ", repositories.Select(Host)) + ".") { tooltip = string.Join("\n", repositories) };
                note.AddToClassList("orbiters-plan__note"); Add(note);
            }
            if (!plan.CanApply)
            {
                var blocked = new Label("Nothing is changed until these are solved."); blocked.AddToClassList("orbiters-plan__note"); blocked.AddToClassList("orbiters-plan__note--warning"); Add(blocked);
            }
            var actions = new VisualElement(); actions.AddToClassList("orbiters-plan__actions"); Add(actions);
            cancel = new Button { text = "Cancel" }; cancel.AddToClassList("orbiters-plan__cancel"); actions.Add(cancel);
            ButtonInteraction.RegisterImmediateClick(cancel, () => cancelled?.Invoke());
            int changes = plan.Changes.Count();
            confirm = new Button { text = confirmLabel ?? (changes == 0 ? "Continue" : changes == 1 ? "Install 1 package" : $"Install {changes} packages") };
            confirm.AddToClassList("orbiters-dependency__install"); confirm.AddToClassList("orbiters-plan__confirm");
            confirm.SetEnabled(plan.CanApply);
            actions.Add(confirm);
            ButtonInteraction.RegisterImmediateClick(confirm, () => { confirm.SetEnabled(false); confirmed?.Invoke(plan); });
        }

        /// <summary>
        /// The accepted plan being applied: its buttons give way to what is happening now ("Downloading Pawlygon VRC
        /// Facetracking…") over a bar filling to <paramref name="fraction"/>, so the editor never looks frozen.
        /// </summary>
        public void Working(string text, float fraction)
        {
            if (progress == null)
            {
                confirm.parent.style.display = DisplayStyle.None;
                progress = new VisualElement(); progress.AddToClassList("orbiters-plan__progress"); Add(progress);
                progressText = new Label(); progressText.AddToClassList("orbiters-plan__progress-text"); progress.Add(progressText);
                var bar = new VisualElement(); bar.AddToClassList("orbiters-plan__bar"); progress.Add(bar);
                fill = new VisualElement(); fill.AddToClassList("orbiters-plan__bar-fill"); bar.Add(fill);
            }
            progressText.text = text;
            fill.style.width = Length.Percent(UnityEngine.Mathf.Clamp01(fraction) * 100f);
        }

        // "vcc.vrcfury.com", "spokeek.github.io/goloco/index.json": the host alone does not tell repositories on a shared host apart.
        private static string Host(string url) => Uri.TryCreate(url, UriKind.Absolute, out var uri) ? uri.Host + uri.AbsolutePath.TrimEnd('/') : url;
    }
}
