using System.Text.Json;
using Orbiters.Toolkit.Editor.Vpm;
using Requirement = Orbiters.Toolkit.Editor.Vpm.VpmDependencyPlan.Requirement;

static VpmCandidate Package(JsonElement manifest) => new()
{
    Id = manifest.GetProperty("name").GetString(),
    Version = manifest.GetProperty("version").GetString(),
    Dependencies = manifest.TryGetProperty("vpmDependencies", out var deps)
        ? deps.Deserialize<Dictionary<string, string>>() : new()
};

try
{
    JsonElement catalog;
    var releases = new List<VpmCandidate>();
    var variants = new List<List<Requirement>>();
    if (args.Length == 1 && args[0] == "--stdin")
    {
        var request = JsonDocument.Parse(Console.OpenStandardInput()).RootElement;
        catalog = request.GetProperty("catalog");
        foreach (var manifest in request.GetProperty("packages").EnumerateArray()) releases.Add(Package(manifest));
        foreach (var variant in request.GetProperty("variants").EnumerateArray())
            variants.Add(variant.GetProperty("dependencies").EnumerateArray().Select(d =>
                new Requirement(d.GetProperty("id").GetString(), d.GetProperty("range").GetString(),
                    variant.GetProperty("label").GetString())).ToList());
    }
    else
    {
        if (args.Length != 2) throw new ArgumentException("Expected dev or production and a package.json path.");
        var host = args[0] switch
        {
            "production" => "https://api.orbiters.cc",
            "dev" => "http://127.0.0.1:4100",
            _ => throw new ArgumentException("Choose dev or production.")
        };
        using var http = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }) { Timeout = TimeSpan.FromSeconds(45) };
        catalog = JsonDocument.Parse(await http.GetStringAsync(host + "/avatar-assets/known-dependencies?refresh=orbiters")).RootElement;
        releases.Add(Package(JsonDocument.Parse(File.ReadAllText(args[1])).RootElement));
    }
    var available = new List<VpmCandidate>();
    foreach (var p in catalog.GetProperty("packages").EnumerateArray())
        foreach (var v in p.GetProperty("versions").EnumerateArray())
            available.Add(new VpmCandidate
            {
                Id = p.GetProperty("id").GetString(), Version = v.GetProperty("version").GetString(),
                Dependencies = v.GetProperty("dependencies").Deserialize<Dictionary<string, string>>() ?? new()
            });
    if (releases.Count + variants.Count == 0) throw new ArgumentException("No release to check.");
    foreach (var package in releases) VpmReleaseCheck.Validate(available, Array.Empty<Requirement>(), package);
    foreach (var dependencies in variants) VpmReleaseCheck.Validate(available, dependencies);
    Console.WriteLine("Compatible");
    return 0;
}
catch (Exception error)
{
    Console.Error.WriteLine(error.Message);
    return 1;
}
