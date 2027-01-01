using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Orbiters.Toolkit.Editor.VRChat
{
    /// <summary>
    /// Orbiters - N4N0's setup request, asked in a small window that blocks nothing: Unity and its other windows keep
    /// working (in the background too, and for tools driving the editor), and the request waits in its folder until it is
    /// answered. It says what is added to which avatar, in which scene, and what happens after; Add, or Not now (closing
    /// the window is Not now). An avatar found several times in the project (a copy keeps its blueprint id) is listed each
    /// time, all ticked: the items go on those that stay ticked. A script reload ends it without an answer and the request is asked again in a new window
    /// (<see cref="RetireAfterReload"/>): on 2026-12-02 a question opened just before the reload a package change caused, came
    /// back as an invalid window nobody could see, and kept every later ask away (an Update &amp; upload of Orbiters - N4N0 waited
    /// for good).
    /// When Unity's tools use another Orbiters server than the request, the window says so and its button switches them
    /// first: an open Unity never sees the switch another program makes (its preferences are read once).
    /// </summary>
    internal sealed class SetupRequestWindow : EditorWindow
    {
        private const string ThemePath = "Packages/orbiters.toolkit/Runtime/EditorServices/theme.uss";
        private const string StylePath = "Packages/orbiters.toolkit/Editor/VRChat/setup-request.uss";
        private static readonly Vector2 Size = new Vector2(440f, 318f);
        private const float SwitchHeight = 58f;
        // A line of the list of avatars, how many show before it scrolls, and what its heading takes.
        private const float AvatarHeight = 48f, HeadingHeight = 40f;
        private const int AvatarsShown = 5;

        /// <summary>The request a window is created for (a window's capture, made without one, shows it too).</summary>
        internal static string Current;

        [SerializeField] private string requestPath;
        [SerializeField] private string id;
        [SerializeField] private bool answered;

        /// <summary>Opens the window for the request at <paramref name="path"/>, unless one already asks it.</summary>
        internal static void Ask(string path, string requestId)
        {
            if (Resources.FindObjectsOfTypeAll<SetupRequestWindow>().Any(w => w.id == requestId)) return;
            Current = path;
            var window = CreateInstance<SetupRequestWindow>();
            window.requestPath = path;
            window.id = requestId;
            window.titleContent = new GUIContent("Orbiters - N4N0");
            var size = SizeFor(Read(path), 1);
            window.minSize = window.maxSize = size;
            var main = EditorGUIUtility.GetMainWindowPosition();
            window.position = new Rect(main.center - size * 0.5f, size);
            window.ShowUtility();
            // In front, where the person looks: it is what Orbiters - N4N0 waits for.
            window.Focus();
        }

        private static Vector2 SizeFor(JObject request, int avatars) => Size + new Vector2(0f, (ProjectSetupRequests.SwitchFor(request) != null ? SwitchHeight : 0f) +
            (avatars > 1 ? HeadingHeight + Mathf.Min(avatars, AvatarsShown) * AvatarHeight - AvatarHeight : 0f));

        /// <summary>
        /// After every script reload: the question windows left from before it are closed without answering (the request stays
        /// in its folder, so <see cref="ProjectSetupRequests"/> asks it again in a new window at its next idle tick). A utility
        /// window does not come back whole through a reload (Unity cannot even save it in a layout), yet it still counts for
        /// <see cref="Ask"/>; closing it as Not now would decline what the person never saw.
        /// </summary>
        [InitializeOnLoadMethod]
        private static void RetireAfterReload()
        {
            if (Application.isBatchMode) return;
            EditorApplication.delayCall += () =>
            {
                foreach (var window in Resources.FindObjectsOfTypeAll<SetupRequestWindow>())
                {
                    if (window != null) window.CloseUnanswered();
                }
            };
        }

        // Not an answer: a request still in its folder is asked again.
        private void CloseUnanswered()
        {
            answered = true;
            try { Close(); }
            catch (Exception) { DestroyImmediate(this); }
        }

        /// <summary>
        /// Closes the questions Orbiters - N4N0 took back (Cancel there, or Ask again, whose new question would otherwise stand over the
        /// old one): their request's file is gone, and an answer to them does nothing.
        /// </summary>
        internal static void CloseGone()
        {
            foreach (var window in Resources.FindObjectsOfTypeAll<SetupRequestWindow>())
                if (window != null && !window.answered && !string.IsNullOrEmpty(window.requestPath) && !File.Exists(window.requestPath)) window.CloseUnanswered();
        }

        public void CreateGUI()
        {
            if (string.IsNullOrEmpty(requestPath)) requestPath = Current;
            JObject request = Read(requestPath);
            if (string.IsNullOrEmpty(id)) id = (string)request?["id"] ?? Path.GetFileNameWithoutExtension(requestPath ?? "");

            var root = rootVisualElement;
            foreach (var sheet in new[] { ThemePath, StylePath }.Select(AssetDatabase.LoadAssetAtPath<StyleSheet>))
                if (sheet) root.styleSheets.Add(sheet);
            root.AddToClassList("orbiters-setup");
            if (request == null)
            {
                var gone = new Label("This request was answered or withdrawn."); gone.AddToClassList("orbiters-setup__line"); root.Add(gone);
                return;
            }

            var items = ((JArray)request["items"] ?? new JArray()).OfType<JObject>().ToList();
            string what = items.Count == 0 ? "an item" : string.Join(" and ", items.Select(i => (string)i["name"] ?? "an item"));
            string avatar = (string)request["avatar"]?["name"] ?? (string)request["avatar"]?["id"] ?? "your avatar";

            var header = new VisualElement(); header.AddToClassList("orbiters-setup__header"); root.Add(header);
            var tile = new VisualElement(); tile.AddToClassList("orbiters-setup__tile"); header.Add(tile);
            tile.Add(Orbiters.Toolkit.Editor.N4N0Logo.Image(new Color(0f, 0.855f, 0.427f)));
            var texts = new VisualElement(); texts.AddToClassList("orbiters-setup__texts"); header.Add(texts);
            var eyebrow = new Label("ORBITERS - N4N0 ASKS"); eyebrow.AddToClassList("orbiters-setup__eyebrow"); texts.Add(eyebrow);
            var title = new Label($"Add {what} to {avatar}?") { name = "setup-title" }; title.AddToClassList("orbiters-setup__title"); texts.Add(title);

            // What is added, and where.
            var card = new VisualElement(); card.AddToClassList("orbiters-setup__card"); root.Add(card);
            foreach (var item in items)
                Row(card, IconGlyph.Download, (string)item["name"] ?? "Item", (string)item["version"] ?? "latest", "From the Orbiters gallery, installed by My Avatar");
            var where = new VisualElement(); card.Add(where);
            Row(where, IconGlyph.Person, avatar, null, "Looking for it in the project's scenes…", divided: true);
            var then = ((JArray)request["then"] ?? new JArray()).Select(t => (string)t).ToList();
            var afterwards = new Label { name = "setup-after" }; afterwards.AddToClassList("orbiters-setup__line"); root.Add(afterwards);
            void After(bool several)
            {
                string after = string.Join(" and ", then.Select(t => t == "save-scene" ? several ? "each scene is saved" : "the scene is saved" :
                    t == "open-build-panel" ? several ? "the VRChat SDK opens with the last one, ready to upload" : "the VRChat SDK opens, ready to upload" : null).Where(t => t != null));
                afterwards.text = "Then " + after + ".";
                afterwards.style.display = after.Length > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            }
            After(false);

            // Unity's tools on the other server: said before the press, and the press switches them.
            bool? switchTo = ProjectSetupRequests.SwitchFor(request);
            if (switchTo != null)
            {
                var notice = new VisualElement { name = "setup-switch" }; notice.AddToClassList("orbiters-setup__switch"); root.Add(notice);
                var head = new Label(switchTo.Value ? "Unity's Orbiters tools use production" : "Unity's Orbiters tools use the development server");
                head.AddToClassList("orbiters-setup__switch-title"); notice.Add(head);
                var body = new Label($"Orbiters - N4N0 uses {(switchTo.Value ? "the development server" : "production")}. Adding this switches them to it in all your Unity projects; you may have to sign in again.");
                body.AddToClassList("orbiters-setup__detail"); notice.Add(body);
            }

            var push = new VisualElement(); push.style.flexGrow = 1; root.Add(push);
            var actions = new VisualElement(); actions.AddToClassList("orbiters-setup__actions"); root.Add(actions);
            string server = (string)request["server"];
            if (!string.IsNullOrEmpty(server) && (server.Contains("127.0.0.1") || server.Contains("localhost")))
            {
                var dev = new Label("Development server"); dev.AddToClassList("orbiters-setup__chip"); actions.Add(dev);
            }
            var spacer = new VisualElement(); spacer.style.flexGrow = 1; actions.Add(spacer);
            var later = Button("Not now", "Nothing changes; Orbiters - N4N0 hears that you said not now.", () => Answer(false));
            later.AddToClassList("orbiters-setup__later"); actions.Add(later);
            var add = Button(switchTo != null ? "Switch and add" : "Add " + what, "Install it with My Avatar, with Undo.", () => Add(switchTo));
            add.name = "setup-add";
            add.AddToClassList("mcb-button--primary"); add.AddToClassList("orbiters-setup__add"); actions.Add(add);

            _ = ShowAvatars();

            // Every avatar of the project with the request's id: one as a line of the card, several as a list to choose from.
            async Task ShowAvatars()
            {
                add.SetEnabled(false);
                try { avatars = await FindAvatars((string)request["avatar"]?["id"] ?? "", avatar); }
                catch (Exception e) { Debug.LogException(e); avatars = new List<ProjectSetupRequests.AvatarPlace>(); }
                if (this == null || answered) return;
                kept = avatars.ToList();
                where.Clear();
                if (avatars.Count == 0)
                {
                    Row(where, IconGlyph.Person, avatar, null, "Not in this project's scenes any more", divided: true);
                    return;
                }
                add.SetEnabled(true);
                if (avatars.Count == 1)
                {
                    title.text = $"Add {what} to {avatars[0].Name}?";
                    Row(where, IconGlyph.Person, avatars[0].Name, null, In(avatars[0]), divided: true);
                    return;
                }
                where.AddToClassList("orbiters-setup__row--divided");
                var heading = new Label($"This avatar is in your project {avatars.Count} times. {what} will be installed on the selected ones.") { name = "setup-heading" };
                heading.AddToClassList("orbiters-setup__heading"); where.Add(heading);
                var list = new ScrollView(ScrollViewMode.Vertical); list.AddToClassList("orbiters-setup__avatars"); list.AddToClassList("orbiters-slim-scroll"); list.style.maxHeight = AvatarsShown * AvatarHeight; where.Add(list);
                foreach (var place in avatars)
                {
                    var line = new VisualElement(); line.AddToClassList("orbiters-setup__avatar"); list.Add(line);
                    void Keep(bool on)
                    {
                        kept = avatars.Where(a => a == place ? on : kept.Contains(a)).ToList();
                        line.EnableInClassList("orbiters-setup__avatar--off", !on);
                        Count();
                    }
                    var box = new CheckBox(true, Keep); line.Add(box);
                    var both = new VisualElement { pickingMode = PickingMode.Ignore }; both.AddToClassList("orbiters-setup__row-texts"); line.Add(both);
                    var name = new Label(place.Name) { pickingMode = PickingMode.Ignore }; name.AddToClassList("orbiters-setup__name"); both.Add(name);
                    var scene = new Label(In(place)) { pickingMode = PickingMode.Ignore }; scene.AddToClassList("orbiters-setup__detail"); both.Add(scene);
                    line.RegisterCallback<PointerDownEvent>(evt =>
                    {
                        if (evt.button != 0) return;
                        box.SetValueWithoutNotify(!box.Value);
                        Keep(box.Value);
                    });
                }
                Count();
                minSize = maxSize = SizeFor(request, avatars.Count);

                void Count()
                {
                    title.text = kept.Count == 1 ? $"Add {what} to {kept[0].Name}?" : $"Add {what} to {kept.Count} avatars?";
                    if (kept.Count == 0) title.text = $"Add {what} to which avatars?";
                    add.text = (switchTo != null ? "Switch and add" : "Add") + (kept.Count == 1 ? " to 1 avatar" : $" to {kept.Count} avatars");
                    if (kept.Count == 0) add.text = "Select an avatar";
                    add.SetEnabled(kept.Count > 0);
                    After(kept.Count > 1);
                }
            }

            // Rises in once laid out.
            root.AddToClassList("orbiters-setup--entering");
            root.schedule.Execute(() => root.RemoveFromClassList("orbiters-setup--entering")).StartingIn(30);
        }

        private List<ProjectSetupRequests.AvatarPlace> avatars, kept;

        /// <summary>The avatars listed; tests list their own.</summary>
        internal static Func<string, string, Task<List<ProjectSetupRequests.AvatarPlace>>> FindAvatars = ProjectSetupRequests.FindAvatars;

        /// <summary>The avatars still ticked.</summary>
        internal IReadOnlyList<ProjectSetupRequests.AvatarPlace> Kept => kept;

        private static string In(ProjectSetupRequests.AvatarPlace place) => string.IsNullOrEmpty(place.Scene) ? "In the open scene" : "In " + Path.GetFileName(place.Scene);

        private static JObject Read(string path)
        {
            try { return string.IsNullOrEmpty(path) ? null : JObject.Parse(File.ReadAllText(path)); }
            catch (Exception e) when (e is IOException || e is JsonException || e is UnauthorizedAccessException) { return null; }
        }

        private static void Row(VisualElement parent, IconGlyph glyph, string name, string chip, string detail, bool divided = false)
        {
            var row = new VisualElement(); row.AddToClassList("orbiters-setup__row");
            row.EnableInClassList("orbiters-setup__row--divided", divided || parent.childCount > 0);
            parent.Add(row);
            var badge = new VisualElement(); badge.AddToClassList("orbiters-setup__icon"); row.Add(badge);
            badge.Add(new VectorIcon(glyph));
            var texts = new VisualElement(); texts.AddToClassList("orbiters-setup__row-texts"); row.Add(texts);
            var head = new VisualElement(); head.AddToClassList("orbiters-setup__row-head"); texts.Add(head);
            var label = new Label(name); label.AddToClassList("orbiters-setup__name"); head.Add(label);
            if (chip != null)
            {
                var version = new Label(chip); version.AddToClassList("orbiters-setup__version"); head.Add(version);
            }
            var line = new Label(detail); line.AddToClassList("orbiters-setup__detail"); texts.Add(line);
        }

        private static Button Button(string text, string tip, Action action)
        {
            var button = new Button { text = text, tooltip = tip };
            button.AddToClassList("mcb-button");
            ButtonInteraction.RegisterImmediateClick(button, action);
            button.RegisterCallback<PointerDownEvent>(_ => button.AddToClassList("pressed"), TrickleDown.TrickleDown);
            button.RegisterCallback<PointerUpEvent>(_ => button.RemoveFromClassList("pressed"), TrickleDown.TrickleDown);
            button.RegisterCallback<PointerLeaveEvent>(_ => button.RemoveFromClassList("pressed"));
            return button;
        }

        /// <summary>Sets the server Unity's tools use (true: development); tests set nothing.</summary>
        internal static Action<bool> SwitchServer = development => OrbitersEnvironment.IsDevelopment = development;

        /// <summary>The primary button: switches Unity's tools to the request's server when they use the other, then adds.</summary>
        internal void Add(bool? switchTo)
        {
            if (!answered && switchTo != null) SwitchServer(switchTo.Value);
            Answer(true);
        }

        private void Answer(bool add)
        {
            if (answered) return;
            answered = true;
            ProjectSetupRequests.Answer(requestPath, id, add, kept);
            Close();
        }

        // Closed without an answer: Not now.
        private void OnDestroy()
        {
            if (!answered && !string.IsNullOrEmpty(id) && !string.IsNullOrEmpty(requestPath)) ProjectSetupRequests.Answer(requestPath, id, false);
        }
    }
}
