using System.Runtime.CompilerServices;

// The editor's photoshoot (its panel, its remote for Orbiters - N4N0) and Orbiters - N4N0's studio player use the
// photoshoot engine's internals, which live here so a player can run them.
[assembly: InternalsVisibleTo("Orbiters.Toolkit.Editor")]
[assembly: InternalsVisibleTo("Orbiters.Toolkit.Editor.VRChat")]
[assembly: InternalsVisibleTo("Orbiters.Toolkit.Editor.Tests")]
[assembly: InternalsVisibleTo("Orbiters.Studio")]
[assembly: InternalsVisibleTo("Orbiters.Studio.Tests")]
