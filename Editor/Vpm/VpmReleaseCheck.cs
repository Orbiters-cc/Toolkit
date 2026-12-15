using System;
using System.Collections.Generic;
using System.Linq;
using Requirement = Orbiters.Toolkit.Editor.Vpm.VpmDependencyPlan.Requirement;

namespace Orbiters.Toolkit.Editor.Vpm
{
    // A publish has no local project, local copies, or fallback repositories. All current tools must
    // be installable together. The candidate replaces only its own current version.
    public static class VpmReleaseCheck
    {
        private sealed class Feed : IVpmCatalog
        {
            private readonly Dictionary<string, List<VpmCandidate>> versions;
            internal Feed(IEnumerable<VpmCandidate> available)
            {
                versions = available.GroupBy(p => p.Id, StringComparer.OrdinalIgnoreCase)
                    .ToDictionary(g => g.Key, g => g.OrderByDescending(p => new SemanticVersioning.Version(p.Version, true)).ToList(),
                        StringComparer.OrdinalIgnoreCase);
            }

            public IEnumerable<VpmCandidate> Versions(string id) =>
                versions.TryGetValue(id, out var found) ? found : Enumerable.Empty<VpmCandidate>();
            public string DisplayName(string id) => Versions(id).FirstOrDefault()?.DisplayName ?? id;
            public string Installed(string id) => null;
            public IEnumerable<string> InstalledPackages() => Enumerable.Empty<string>();
            public bool Developed(string id) => false;
            public IReadOnlyDictionary<string, string> InstalledDependencies(string id) => null;
            internal IEnumerable<VpmCandidate> Current => versions.Values.Select(group => group.FirstOrDefault(
                p => !p.Version.Contains("-")) ?? group.First());
        }

        public static void Validate(IEnumerable<VpmCandidate> available, IEnumerable<Requirement> dependencies,
            VpmCandidate candidate = null)
        {
            var feed = new Feed(available);
            var roots = dependencies.ToList();
            // The two retired packages were absorbed into Mixer and Toolkit. They are still downloadable
            // for old projects but cannot be installed alongside their replacements.
            foreach (var package in feed.Current.Where(p => p.Id.StartsWith("orbiters.", StringComparison.OrdinalIgnoreCase)
                         && p.Id != "orbiters.unitgit" && p.Id != "orbiters.xraygizmos" && p.Id != candidate?.Id))
                roots.Add(new Requirement(package.Id, package.Version, "Current " + package.Id));
            if (candidate != null)
            {
                roots.Add(new Requirement(candidate.Id, candidate.Version, "Release " + candidate.Id));
                feed = new Feed(available.Where(p => p.Id != candidate.Id).Append(candidate));
            }
            if (!feed.Versions("orbiters.toolkit").Any() && !roots.Any(r => r.Id == "orbiters.toolkit"))
                throw new InvalidOperationException("The selected feed has no orbiters.toolkit. Refresh the Orbiters listing before publishing.");
            var plan = VpmDependencyPlan.Resolve(roots, feed, VpmPlanScope.Sdk);
            if (!plan.CanApply)
            {
                var blocker = plan.Blocker;
                throw new InvalidOperationException($"Cannot publish. The selected feed has no compatible {blocker.Id} for " +
                    string.Join(", ", blocker.RequiredBy) + ". " + blocker.Reason);
            }
        }
    }
}
