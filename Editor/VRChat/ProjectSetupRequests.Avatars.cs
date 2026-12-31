using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using VRC.Core;

namespace Orbiters.Toolkit.Editor.VRChat
{
    /// <summary>
    /// The avatars a request is for: every one of the project with its blueprint id. A copy of an avatar keeps that id (a
    /// second outfit beside it, the same avatar in another scene), so there can be several, and the person chooses among them.
    /// Those in open scenes are read from the scenes as they are; the other scenes from their files, without opening them.
    /// </summary>
    public static partial class ProjectSetupRequests
    {
        /// <summary>An avatar of the project: where it is, and which object it is there.</summary>
        internal sealed class AvatarPlace
        {
            public string Scene, Name;
            /// <summary>Its pipeline component in the scene's file (or the prefab instance holding it); null when the file doesn't say.</summary>
            public string Key;
            /// <summary>The prefab it is an unnamed instance of, until its name is read from it.</summary>
            internal string Prefab;
        }

        /// <summary>The avatars with this blueprint id in the open scenes, then in the project's other scenes (read off the main thread).</summary>
        internal static async Task<List<AvatarPlace>> FindAvatars(string blueprintId, string fallbackName)
        {
            var found = InOpenScenes(blueprintId).Select(pipeline => new AvatarPlace { Scene = pipeline.gameObject.scene.path, Name = pipeline.name, Key = KeyOf(pipeline) }).ToList();
            var open = Enumerable.Range(0, SceneManager.sceneCount).Select(SceneManager.GetSceneAt).Where(s => s.isLoaded).Select(s => s.path).ToList();
            var others = AssetDatabase.FindAssets("t:Scene", new[] { "Assets" }).Select(AssetDatabase.GUIDToAssetPath).Distinct().Where(p => !open.Contains(p)).OrderBy(p => p, StringComparer.OrdinalIgnoreCase)
                .Select(p => (path: p, file: Path.GetFullPath(p))).ToList();
            var elsewhere = await Task.Run(() => others.SelectMany(scene => InSceneFile(scene.file, scene.path, blueprintId)).ToList());
            foreach (var place in elsewhere.Where(p => p.Name == null))
                place.Name = place.Prefab != null && AssetDatabase.GUIDToAssetPath(place.Prefab) is string prefab && prefab.Length > 0 ? Path.GetFileNameWithoutExtension(prefab) : fallbackName;
            found.AddRange(elsewhere);
            return found;
        }

        /// <summary>The avatar, its scene opened when it is not (the person asked to save the open ones first, as Unity does); null when it is gone.</summary>
        private static GameObject OpenAvatar(AvatarPlace place, string blueprintId)
        {
            if (InItsScene(place, blueprintId) is GameObject avatar) return avatar;
            if (string.IsNullOrEmpty(place.Scene) || !File.Exists(place.Scene) || SceneManager.GetSceneByPath(place.Scene).isLoaded) return null;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) throw new SetupException("the open scene was not saved", stops: true);
            EditorSceneManager.OpenScene(place.Scene, OpenSceneMode.Single);
            return InItsScene(place, blueprintId);
        }

        // The avatar at its place, in the open scenes. (A scene that had no file yet may have one now.)
        private static GameObject InItsScene(AvatarPlace place, string blueprintId) =>
            InOpenScenes(blueprintId).Where(p => string.IsNullOrEmpty(place.Scene) || p.gameObject.scene.path == place.Scene).FirstOrDefault(p => place.Key == null || (place.Key.StartsWith(Unsaved, StringComparison.Ordinal) ? WhereNow(p) : KeyOf(p)) == place.Key)?.gameObject;

        // The object an item was started on, and the one it is since Unity started again: SessionState is this run's, as instance ids are.
        private const string StartedOn = "Orbiters.Toolkit.SetupRequest.Avatar.", FoundAs = "Orbiters.Toolkit.SetupRequest.Found.";

        // Once an item is done: the next one's avatar is another.
        private static void Forget(string id)
        {
            SessionState.EraseInt(StartedOn + id);
            SessionState.EraseInt(FoundAs + id);
        }

        /// <summary>
        /// The avatar an item is being added to, wherever its scene was saved since (its place follows: <paramref name="moved"/>);
        /// null when no open scene has it. Opens nothing.
        /// </summary>
        private static GameObject Followed(string id, AvatarPlace place, string blueprintId, Action moved)
        {
            foreach (string key in new[] { StartedOn, FoundAs })
            {
                var avatar = EditorUtility.InstanceIDToObject(SessionState.GetInt(key + id, 0)) as GameObject;
                if (avatar == null || !avatar.scene.isLoaded) continue;
                if (!string.IsNullOrEmpty(avatar.scene.path) && avatar.scene.path != place.Scene)
                {
                    place.Scene = avatar.scene.path;
                    if (avatar.TryGetComponent<PipelineManager>(out var pipeline)) place.Key = KeyOf(pipeline);
                    moved();
                }
                return avatar;
            }
            var found = InItsScene(place, blueprintId);
            if (found != null) SessionState.SetInt(FoundAs + id, found.GetInstanceID());
            return found;
        }

        private static IEnumerable<PipelineManager> InOpenScenes(string blueprintId) =>
            Enumerable.Range(0, SceneManager.sceneCount).Select(SceneManager.GetSceneAt).Where(s => s.isLoaded).SelectMany(s => s.GetRootGameObjects())
                .SelectMany(root => root.GetComponentsInChildren<PipelineManager>(true)).Where(p => p.blueprintId == blueprintId);

        // As in the scene's file: a prefab instance by its own id, whichever of its objects has the pipeline.
        private static string KeyOf(PipelineManager pipeline)
        {
            var id = GlobalObjectId.GetGlobalObjectIdSlow(pipeline);
            return id.targetPrefabId != 0 ? "prefab " + id.targetPrefabId : id.targetObjectId != 0 ? "object " + id.targetObjectId : WhereNow(pipeline);
        }

        // An avatar its scene was not saved with yet has no id there: known by its place in the open scene.
        private const string Unsaved = "unsaved ";

        private static string WhereNow(PipelineManager pipeline)
        {
            var steps = new List<string>();
            for (var t = pipeline.transform; t != null; t = t.parent) steps.Insert(0, t.GetSiblingIndex() + " " + t.name);
            return Unsaved + string.Join("/", steps);
        }

        private static readonly Regex Document = new Regex(@"^--- !u!(\d+) &(-?\d+)", RegexOptions.Compiled);
        private static readonly Regex FileId = new Regex(@"fileID: (-?\d+)", RegexOptions.Compiled);
        private static readonly Regex Guid = new Regex(@"guid: ([0-9a-f]{32})", RegexOptions.Compiled);

        /// <summary>
        /// The avatars with this blueprint id in a scene's file: their pipeline component's own, or a prefab instance that sets it.
        /// A scene Unity saved as binary only says that it holds the avatar.
        /// </summary>
        internal static List<AvatarPlace> InSceneFile(string file, string scenePath, string blueprintId)
        {
            var found = new List<AvatarPlace>();
            try
            {
                if (!Mentions(file, blueprintId)) return found;
                var names = new Dictionary<string, string>(); var owners = new Dictionary<string, string>();
                var instances = new Dictionary<string, (string name, string prefab)>();
                var components = new List<(string id, string on)>(); var set = new List<string>();
                string type = null, id = null, on = null, path = null;
                bool text = false;
                foreach (string line in File.ReadLines(file))
                {
                    if (!text)
                    {
                        if (!line.StartsWith("%YAML", StringComparison.Ordinal)) return new List<AvatarPlace> { new AvatarPlace { Scene = scenePath } };
                        text = true;
                    }
                    if (line.StartsWith("--- ", StringComparison.Ordinal))
                    {
                        var match = Document.Match(line);
                        (type, id) = (match.Groups[1].Value, match.Groups[2].Value);
                        on = path = null;
                        continue;
                    }
                    string trimmed = line.TrimStart(' ', '-');
                    if (type == "1")
                    {
                        if (trimmed.StartsWith("m_Name: ", StringComparison.Ordinal)) names[id] = Text(trimmed.Substring(8));
                        else if (trimmed.StartsWith("m_PrefabInstance: ", StringComparison.Ordinal)) owners[id] = FileId.Match(trimmed).Groups[1].Value;
                    }
                    else if (type == "114")
                    {
                        if (trimmed.StartsWith("m_GameObject: ", StringComparison.Ordinal)) on = FileId.Match(trimmed).Groups[1].Value;
                        else if (trimmed.StartsWith("blueprintId: ", StringComparison.Ordinal) && Text(trimmed.Substring(13)) == blueprintId) components.Add((id, on));
                    }
                    else if (type == "1001")
                    {
                        if (!instances.TryGetValue(id, out var instance)) instances[id] = instance = (null, null);
                        if (trimmed.StartsWith("propertyPath: ", StringComparison.Ordinal)) path = trimmed.Substring(14);
                        else if (trimmed.StartsWith("value: ", StringComparison.Ordinal))
                        {
                            string value = Text(trimmed.Substring(7));
                            // The instance's own name comes first among those it changes.
                            if (path == "m_Name" && instance.name == null) instances[id] = (value, instance.prefab);
                            else if (path == "blueprintId" && value == blueprintId) set.Add(id);
                        }
                        else if (trimmed.StartsWith("m_SourcePrefab: ", StringComparison.Ordinal)) instances[id] = (instance.name, Guid.Match(trimmed).Groups[1].Value);
                    }
                }
                foreach (var (component, holder) in components)
                {
                    string name = null; (string name, string prefab) instance = default;
                    if (holder != null && !names.TryGetValue(holder, out name) && owners.TryGetValue(holder, out var owner)) instances.TryGetValue(owner, out instance);
                    found.Add(new AvatarPlace { Scene = scenePath, Name = name ?? instance.name, Prefab = instance.prefab, Key = "object " + component });
                }
                found.AddRange(set.Distinct().Select(i => new AvatarPlace { Scene = scenePath, Name = instances[i].name, Prefab = instances[i].prefab, Key = "prefab " + i }));
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return found;
        }

        // A value as Unity writes it: plain, or quoted when it has to be.
        private static string Text(string value)
        {
            value = value.Trim();
            if (value.Length > 1 && value[0] == '\'' && value[value.Length - 1] == '\'') return value.Substring(1, value.Length - 2).Replace("''", "'");
            if (value.Length < 2 || value[0] != '"' || value[value.Length - 1] != '"') return value;
            try { return Regex.Unescape(value.Substring(1, value.Length - 2)); }
            catch (ArgumentException) { return value.Trim('"'); }
        }

        // Read in pieces: scenes with baked meshes take hundreds of megabytes.
        private static bool Mentions(string file, string text)
        {
            byte[] sought = Encoding.ASCII.GetBytes(text), piece = new byte[1 << 20];
            using (var stream = File.OpenRead(file))
            {
                int kept = 0, read;
                while ((read = stream.Read(piece, kept, piece.Length - kept)) > 0)
                {
                    int length = kept + read;
                    if (new ReadOnlySpan<byte>(piece, 0, length).IndexOf(sought) >= 0) return true;
                    kept = Math.Min(length, sought.Length - 1);
                    Buffer.BlockCopy(piece, length - kept, piece, 0, kept);
                }
            }
            return false;
        }
    }
}
