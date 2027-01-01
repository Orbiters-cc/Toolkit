using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Orbiters.Toolkit.Editor.VRChat.Attachments;
using Orbiters.Toolkit.Storage;
using Orbiters.Toolkit.VRChat;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using VRC.Core;
using VRC.SDK3A.Editor;
using VRC.SDKBase.Editor;

namespace Orbiters.Toolkit.Editor.VRChat
{
    /// <summary>
    /// Applies the setup requests Orbiters - N4N0 leaves in this project (contracts' Docs/project-setup.md): "add N4N0 to
    /// avtr_… in Canine.unity". It asks once (<see cref="SetupRequestWindow"/>, a small window that blocks nothing: the
    /// request waits until it is answered, and lists every avatar of the project with the blueprint id asked for, to choose
    /// among), opens each chosen one's scene, has My Avatar install each gallery item (<see cref="Gallery"/>; My Avatar's
    /// installer may ask its own questions in its window and survives domain reloads), then saves the scene and opens the
    /// VRChat SDK's builder on the last one, and writes the result for the desktop. A request being worked on keeps its progress in &lt;id&gt;.state.json so a reload picks it up again.
    /// The folder is read every 2 s from an update timer, as an editor in the background never repaints.
    /// </summary>
    [InitializeOnLoad]
    public static partial class ProjectSetupRequests
    {
        /// <summary>What My Avatar does for a request's gallery items (it registers itself on load).</summary>
        public interface IGalleryItems
        {
            /// <summary>Starts installing the asset (null version: its latest release) on the avatar; returns a job id or throws with a reason a person reads.</summary>
            string Start(GameObject avatar, int assetId, string version);
            /// <summary>"running", "done" or "failed", what to tell (the failure, or "N4N0 1.0.14") and the version installed.</summary>
            (string state, string message, string version) Status(string jobId);
            /// <summary>Shows the job in My Avatar's window (its questions are answered there).</summary>
            void Show(string jobId);
        }

        /// <summary>Set by My Avatar; null when My Avatar is not in the project.</summary>
        public static IGalleryItems Gallery { get; set; }

        /// <summary>
        /// Asks the person whether to apply the request at a path (with its id): <see cref="SetupRequestWindow"/>, which
        /// answers through <see cref="Answer"/>; tests answer without one.
        /// </summary>
        internal static Action<string, string> Ask = SetupRequestWindow.Ask;

        internal const int Schema = 1;
        private const double Interval = 2;
        private static readonly TimeSpan KeepResults = TimeSpan.FromDays(7);

        internal static string Folder => TestFolder ?? Path.Combine(Path.GetDirectoryName(Path.GetFullPath(Application.dataPath)), "UserSettings", "Orbiters", "SetupRequests");

        static ProjectSetupRequests()
        {
            if (Application.isBatchMode) return;
            // After the load: package information is not there in a static constructor.
            EditorApplication.delayCall += () => SayLoaded(Path.GetDirectoryName(Folder));
            // Not while the editor compiles, imports, builds or plays.
            OrbitersEditorHost.Every("Project setup requests", Interval, Tick, HostWhen.Idle);
        }

        /// <summary>
        /// Says which Toolkit this editor has loaded (<c>toolkit.json</c>): a version installed while Unity is open is not the one
        /// that answers a request until its scripts are loaded. Beside the requests' folder, not in it: an older Toolkit takes any
        /// JSON in there for a request.
        /// </summary>
        internal static void SayLoaded(string folder)
        {
            try
            {
                var package = UnityEditor.PackageManager.PackageInfo.FindForAssembly(typeof(ProjectSetupRequests).Assembly);
                if (package == null) return;
                using (var process = System.Diagnostics.Process.GetCurrentProcess())
                {
                    Directory.CreateDirectory(folder);
                    SafePaths.ReplaceFile(Path.Combine(folder, LoadedFile), new JObject
                    {
                        ["schema"] = Schema, ["version"] = package.version, ["pid"] = process.Id,
                        ["startedUtc"] = process.StartTime.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture),
                    }.ToString(Formatting.Indented));
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        /// <summary>Where a test puts its own requests: the project's may hold a real one, waiting for its answer.</summary>
        internal static string TestFolder;

        internal const string LoadedFile = "toolkit.json";

        private sealed class State
        {
            public List<AvatarPlace> avatars = new List<AvatarPlace>();
            /// <summary>The avatar worked on, and the last one done (−1: none yet).</summary>
            public int at, last = -1;
            /// <summary>Why an avatar did not get the items.</summary>
            public SortedDictionary<int, string> failed = new SortedDictionary<int, string>();
            public int item;
            public string job;
            public List<JObject> installed = new List<JObject>();
            /// <summary>The version of the item that was on the avatar before My Avatar was asked; null: none of the gallery's.</summary>
            public string had;
            /// <summary>How many of the items each avatar had already, so that nothing was added there.</summary>
            public SortedDictionary<int, int> already = new SortedDictionary<int, int>();
        }

        internal static void Tick()
        {
            SetupRequestWindow.CloseGone();
            string folder = Folder;
            if (!Directory.Exists(folder)) return;
            try
            {
                foreach (string path in Directory.GetFiles(folder, "*.json").OrderBy(File.GetLastWriteTimeUtc))
                {
                    string name = Path.GetFileName(path);
                    if (name.EndsWith(".result.json", StringComparison.OrdinalIgnoreCase))
                    {
                        if (DateTime.UtcNow - File.GetLastWriteTimeUtc(path) > KeepResults) File.Delete(path);
                        continue;
                    }
                    if (name.EndsWith(".state.json", StringComparison.OrdinalIgnoreCase)) continue;
                    Handle(path);
                    return;
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        private static void Handle(string path)
        {
            JObject request;
            try { request = JObject.Parse(File.ReadAllText(path)); }
            catch (JsonException) { return; }
            catch (IOException) { return; }
            string id = (string)request["id"] ?? Path.GetFileNameWithoutExtension(path);
            if ((int?)request["schema"] != Schema) return;
            string statePath = Path.Combine(Folder, id + ".state.json");
            var state = File.Exists(statePath) ? JsonConvert.DeserializeObject<State>(File.ReadAllText(statePath)) : null;
            try
            {
                // Not answered yet: asked (once a window), the request waits; Answer starts it or declines it.
                if (state == null)
                {
                    Ask(path, id);
                    return;
                }
                Continue(path, statePath, id, request, state);
            }
            catch (Exception ex)
            {
                Finish(path, statePath, id, "failed", ex is SetupException ? ex.Message : "Unity could not apply the request: " + ex.Message, state?.installed, (ex as SetupException)?.Reason);
                if (!(ex is SetupException)) Debug.LogException(ex);
            }
        }

        /// <summary>
        /// The person's answer to the request at <paramref name="path"/>: Add starts it at the next tick (its state file) on
        /// the <paramref name="avatars"/> they kept, Not now writes the result "declined". A request no longer waiting (answered, withdrawn, not in the folder) is left alone.
        /// </summary>
        internal static void Answer(string path, string id, bool add, IEnumerable<AvatarPlace> avatars = null)
        {
            if (string.IsNullOrEmpty(path) || string.IsNullOrEmpty(id) || !File.Exists(path)) return;
            if (!string.Equals(Path.GetDirectoryName(Path.GetFullPath(path)), Path.GetFullPath(Folder), StringComparison.OrdinalIgnoreCase)) return;
            string statePath = Path.Combine(Folder, id + ".state.json");
            if (File.Exists(statePath)) return;
            try
            {
                if (add) Save(statePath, new State { avatars = (avatars ?? Enumerable.Empty<AvatarPlace>()).ToList() });
                else Finish(path, statePath, id, "declined", "Not added: you chose Not now in Unity.", null);
            }
            catch (IOException e) { Debug.LogWarning("Orbiters Toolkit could not answer Orbiters - N4N0's request: " + e.Message); }
            catch (UnauthorizedAccessException e) { Debug.LogWarning("Orbiters Toolkit could not answer Orbiters - N4N0's request: " + e.Message); }
            // Answered: its work starts at the next idle frame, not at the next poll.
            OrbitersEditorHost.Once("Project setup requests", Tick, 0, HostWhen.Idle);
        }

        private static void Continue(string path, string statePath, string id, JObject request, State state)
        {
            var items = ((JArray)request["items"] ?? new JArray()).Cast<JObject>().ToList();
            // The items' asset ids are that server's: a development id installed from production is another item.
            if (ForOtherServer(request))
                throw new SetupException(OrbitersEnvironment.IsDevelopment
                    ? "Orbiters - N4N0 uses the production server but Unity's Orbiters tools use the development one: switch them to production (Orbiters settings) and ask again."
                    : "Orbiters - N4N0 uses the development server but Unity's Orbiters tools use production: switch them to development (Orbiters settings) and ask again.", OtherServer);
            string avatarId = (string)request["avatar"]?["id"];
            if (string.IsNullOrEmpty(avatarId)) throw new SetupException("The request names no avatar.");
            if (state.avatars.Count == 0) throw new SetupException($"{(string)request["avatar"]?["name"] ?? avatarId} is not in this project any more.");
            if (items.FirstOrDefault(i => (string)i["kind"] != "gallery") is JObject unknown) throw new SetupException($"Unity does not know how to add \"{(string)unknown["kind"]}\": update Orbiters Toolkit.");
            if (items.Count > 0 && Gallery == null) throw new SetupException("My Avatar is not installed in this project: add it from Orbiters - N4N0 first.");
            var then = ((JArray)request["then"] ?? new JArray()).Select(t => (string)t).ToList();

            // One avatar after the other, each saved before the next one's scene opens; one that fails leaves the others theirs.
            while (state.at < state.avatars.Count)
            {
                var place = state.avatars[state.at];
                bool stops = false;
                try
                {
                    // While My Avatar works on it, the avatar is the one it was started on: its scene is never opened over the
                    // one the person is in (they may have saved it under another name).
                    var avatar = state.job != null ? Followed(id, place, avatarId, () => Save(statePath, state)) : OpenAvatar(place, avatarId);
                    if (avatar == null && state.job == null) throw new SetupException("it is not in this project any more");
                    if (!Install(ref avatar, place, avatarId, id, items, statePath, state)) return;
                    // Not saved (Save As cancelled): the next avatar's scene would close this one and lose it.
                    if (then.Contains("save-scene") && !EditorSceneManager.SaveScene(avatar.scene))
                        throw new SetupException("its scene was not saved, so what was added is only in the open scene: save it to keep it", stops: true);
                    state.last = state.at;
                }
                catch (Exception ex) when (state.avatars.Count > 1)
                {
                    state.failed[state.at] = ex.Message.TrimEnd('.');
                    stops = (ex as SetupException)?.Stops == true;
                    if (!(ex is SetupException)) Debug.LogException(ex);
                }
                Forget(id);
                state.at = stops ? state.avatars.Count : state.at + 1;
                state.item = 0;
                state.job = null;
                Save(statePath, state);
            }

            if (state.last >= 0 && then.Contains("open-build-panel") && OpenAvatar(state.avatars[state.last], avatarId) is GameObject ready) OpenBuilder(ready);
            string names = string.Join(", ", items.Select((item, i) => (((string)item["name"] ?? "Item") + (i < state.installed.Count ? " " + (string)state.installed[i]["version"] : "")).Trim()));
            var added = Enumerable.Range(0, state.avatars.Count).Where(i => i <= state.last && !state.failed.ContainsKey(i)).ToList();
            // Said as it is where there was nothing to add.
            var there = added.Where(i => state.already.TryGetValue(i, out int had) && had == items.Count).ToList();
            string On(IEnumerable<int> avatars) => string.Join(", ", avatars.Select(i => Called(state.avatars, i)));
            string message = added.Count > there.Count ? $"{names} added to {On(added.Except(there))}." : "";
            if (there.Count > 0) message += $" {string.Join(", ", items.Select(item => (string)item["name"] ?? "Item"))} {(items.Count > 1 ? "are" : "is")} on {On(there)} already.";
            foreach (var failure in state.failed) message += $" Not added to {Called(state.avatars, failure.Key)}: {failure.Value}.";
            var each = new JArray(state.avatars.Select((avatar, i) =>
            {
                var said = new JObject { ["name"] = avatar.Name, ["scene"] = avatar.Scene, ["status"] = added.Contains(i) ? "done" : "failed" };
                if (state.failed.TryGetValue(i, out var why)) said["message"] = why;
                return said;
            }));
            Finish(path, statePath, id, state.failed.Count == 0 && added.Count > 0 ? "done" : "failed", message.Trim(), state.installed, avatars: each);
        }

        // The request's items on one avatar (null: not in an open scene now); false while My Avatar works on one.
        private static bool Install(ref GameObject avatar, AvatarPlace place, string avatarId, string id, List<JObject> items, string statePath, State state)
        {
            while (state.item < items.Count)
            {
                var item = items[state.item];
                if (state.job == null)
                {
                    state.had = OnIt(avatar, (int)item["assetId"]).Select(a => a.gallery.version).FirstOrDefault();
                    state.job = Gallery.Start(avatar, (int)item["assetId"], (string)item["version"]);
                    Forget(id);
                    SessionState.SetInt(StartedOn + id, avatar.GetInstanceID());
                    Save(statePath, state);
                    Gallery.Show(state.job);
                    return false;
                }
                var (status, message, version) = Gallery.Status(state.job);
                if (status == "running") return false;
                if (status != "done") throw new SetupException(message ?? "My Avatar could not add " + ((string)item["name"] ?? "the item") + ".");
                // Only saved and called done when the avatar has the item now: it may have been undone since, or the scene opened again
                // without saving it. ("" was put on by hand, without a receipt: My Avatar has just found it on the open avatar.)
                bool byHand = avatar != null && version == "";
                if (avatar == null) avatar = OpenAvatar(place, avatarId);
                if (avatar == null) throw new SetupException("it is not in this project any more");
                int asset = (int)item["assetId"];
                if (!byHand && !OnIt(avatar, asset).Any(a => string.IsNullOrEmpty(version) || N4N0Installer.CompareVersions(a.gallery.version, version) >= 0))
                    throw new SetupException($"{(string)item["name"] ?? "The item"} is not on the avatar in {avatar.scene.name}: it was undone, or that scene was closed without saving it or saved under another name. Ask again.");
                // (The version there is, when the first avatar had it by hand, which says none.)
                var listed = state.installed.FirstOrDefault(i => (int)i["assetId"] == asset);
                if (listed == null) state.installed.Add(new JObject { ["assetId"] = asset, ["version"] = version });
                else if (string.IsNullOrEmpty((string)listed["version"])) listed["version"] = version;
                if (version != null && (version == "" || version == state.had)) state.already[state.at] = (state.already.TryGetValue(state.at, out int had) ? had : 0) + 1;
                state.job = null;
                state.item++;
                Save(statePath, state);
            }
            return true;
        }

        private static IEnumerable<OrbitersAttachment> OnIt(GameObject avatar, int asset) =>
            AttachmentInstaller.Installed(avatar.transform).Where(a => a && a.gallery != null && a.gallery.assetId == asset);

        // Its name, with its scene when another avatar has the same.
        internal static string Called(IReadOnlyList<AvatarPlace> avatars, int index) =>
            avatars[index].Name + (avatars.Count(a => a.Name == avatars[index].Name) > 1 && !string.IsNullOrEmpty(avatars[index].Scene) ? " (" + Path.GetFileNameWithoutExtension(avatars[index].Scene) + ")" : "");

        /// <summary>The result's <c>reason</c> when the request's server is not the one Unity's Orbiters tools use.</summary>
        internal const string OtherServer = "other-server";

        /// <summary>Whether the request is for another Orbiters server than the one Unity's tools use now.</summary>
        internal static bool ForOtherServer(JObject request)
        {
            string server = (string)request?["server"];
            return !string.IsNullOrEmpty(server) && !SameServer(server, OrbitersEnvironment.ApiUrl());
        }

        /// <summary>
        /// The environment Unity's tools must switch to for this request (true: development); null when they already use its
        /// server, or when it names a server they have no switch for.
        /// </summary>
        internal static bool? SwitchFor(JObject request)
        {
            if (!ForOtherServer(request)) return null;
            bool other = !OrbitersEnvironment.IsDevelopment;
            return SameServer((string)request["server"], OrbitersEnvironment.ApiUrl("", other)) ? other : (bool?)null;
        }

        private static bool SameServer(string a, string b) => string.Equals(a.TrimEnd('/'), b.TrimEnd('/'), StringComparison.OrdinalIgnoreCase);

        private static void OpenBuilder(GameObject avatar)
        {
            Selection.activeGameObject = avatar;
            EditorApplication.ExecuteMenuItem("VRChat SDK/Show Control Panel");
            // The builder exists once the panel has drawn: select the avatar on a later tick (at most ~10 s of ticks).
            int tries = 0;
            void Select()
            {
                if (avatar == null || ++tries > 600) { EditorApplication.update -= Select; return; }
                if (!VRCSdkControlPanel.TryGetBuilder<IVRCSdkAvatarBuilderApi>(out var builder)) return;
                EditorApplication.update -= Select;
                try { VrcSdkAvatarBuilder.Select(builder, avatar); }
                catch (Exception ex) { Debug.LogWarning("Orbiters Toolkit could not select the avatar in the VRChat SDK panel: " + ex.Message); }
            }
            EditorApplication.update += Select;
        }

        private static void Save(string statePath, State state) => SafePaths.ReplaceFile(statePath, JsonConvert.SerializeObject(state));

        private static void Finish(string path, string statePath, string id, string status, string message, List<JObject> installed, string reason = null, JArray avatars = null)
        {
            var result = new JObject
            {
                ["schema"] = Schema, ["id"] = id, ["status"] = status, ["message"] = message,
                ["finishedUtc"] = DateTime.UtcNow.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture),
                ["installed"] = new JArray(installed ?? new List<JObject>()),
            };
            if (avatars != null) result["avatars"] = avatars;
            if (reason != null) result["reason"] = reason;
            if (reason == OtherServer) result["unityServer"] = OrbitersEnvironment.ApiUrl();
            SafePaths.ReplaceFile(Path.Combine(Folder, id + ".result.json"), result.ToString(Formatting.Indented));
            File.Delete(path);
            if (File.Exists(statePath)) File.Delete(statePath);
            Forget(id);
        }

        private sealed class SetupException : Exception
        {
            /// <summary>What the desktop acts on, where it can (<see cref="OtherServer"/>).</summary>
            public string Reason { get; }
            /// <summary>The person said no: the avatars left are not asked for.</summary>
            public bool Stops { get; }
            public SetupException(string message, string reason = null, bool stops = false) : base(message) { Reason = reason; Stops = stops; }
        }
    }
}
