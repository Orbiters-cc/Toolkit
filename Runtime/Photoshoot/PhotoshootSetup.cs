using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Orbiters.Toolkit.Storage;
#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;

namespace Orbiters.Toolkit.Editor.Photoshoot
{
    /// <summary>
    /// Everything arranged in a photoshoot (pose, light, background, expression, effects, framing, the line of text and
    /// the ref sheet's own framing), as a small JSON file a host keeps in the project (<see cref="PhotoshootSetupStore"/>), so
    /// the photoshoot opens on it again months later, after a package update, a Library deletion or a project copy.
    /// Built-in poses and backgrounds are named by their asset path and GUID; the user's own (kept outside the project, in
    /// <see cref="PhotoshootLibrary"/>) by their file name, with a copy beside the setup so another computer gets them too.
    /// </summary>
    [Serializable]
    public sealed class PhotoshootSetup
    {
        public const int CurrentFormat = 1;
        public const string ColorBackground = "color";

        [Serializable]
        public sealed class EffectSetting
        {
            public string effect;
            public bool on;
            public float amount = PhotoshootEffectSettings.DefaultAmount;
        }

        public int format = CurrentFormat;
        /// <summary>What the photoshoot is of, so the right setup is found again: its name (for people reading the file),
        /// VRChat's blueprint id once it has one, and Unity's id of the object in its scene.</summary>
        public string subject = "";
        public string blueprintId = "";
        public string objectId = "";
        public string saved = "";

        /// <summary>Empty for the default pose; else the pose's asset path (built-in) with its GUID, or its file name in the
        /// user's library (<see cref="poseInLibrary"/>).</summary>
        public string pose = "";
        public string poseGuid = "";
        public bool poseInLibrary;
        /// <summary><see cref="ColorBackground"/> for the plain colour; else as <see cref="pose"/>.</summary>
        public string background = ColorBackground;
        public string backgroundGuid = "";
        public bool backgroundInLibrary;
        public Color backgroundColor = PhotoshootService.DefaultBackgroundColor;
        public string light = "";
        public float ambient = 1f;
        public List<string> expression = new List<string>();
        public List<EffectSetting> effects = new List<EffectSetting>();
        public int comicColors = PhotoshootEffectSettings.DefaultComicColors;
        public bool comicDots;
        public float comicDotSize = PhotoshootEffectSettings.DefaultComicDotSize;
        public float inkThreshold = PhotoshootEffectSettings.DefaultInkThreshold;
        public float inkGrain = PhotoshootEffectSettings.DefaultInkGrain;
        public int inkColors;
        public float pencilOutline = PhotoshootEffectSettings.DefaultPencilOutline;
        public float pencilDarkness = PhotoshootEffectSettings.DefaultPencilDarkness;
        public int pencilColors;
        public string focus = nameof(PhotoshootFocus.Eyes);
        public Vector2 focusPoint = new Vector2(0.5f, 0.5f);
        public float focusDistance = PhotoshootEffectSettings.DefaultFocusDistance;
        public string lens = nameof(PhotoshootLens.Round);
        public float foregroundBlur = 1f;
        public float backgroundBlur = 1f;
        public float bokeh = PhotoshootEffectSettings.DefaultAmount;

        /// <summary>Empty once the framing was adjusted by hand; else the preset it came from.</summary>
        public string framing = "";
        public float zoom = PhotoshootState.DefaultZoom;
        public Vector2 placement;
        public float turn;
        public float tilt;
        public string pivot = nameof(PhotoshootService.TurnPivot.Hips);
        public bool lookAtCamera;
        public float lookWithEyes = .5f;
        public PhotoshootText text = new PhotoshootText();

        public Color refSheetBackground = PhotoshootRefSheet.DefaultBackground;
        public bool refSheetSideFacesRight;
        public float refSheetZoom = 1f;
        public float refSheetLift;

        /// <summary>Copies of the user's own pose and background, beside the setup (file names), when one is chosen.</summary>
        public string poseCopy = "";
        public string backgroundCopy = "";

        // Where the user's own pose or background was read from, for the store to copy it beside the setup.
        [NonSerialized] internal string PoseSource, BackgroundSource;

        /// <summary>The arrangement <paramref name="state"/> shows now.</summary>
        public static PhotoshootSetup From(PhotoshootState state, GameObject avatarRoot)
        {
            if (state == null) throw new ArgumentNullException(nameof(state));
            if (avatarRoot) state.EnsureCatalog(avatarRoot);
            var setup = new PhotoshootSetup();
            var catalog = state.Catalog;
            if (catalog != null && catalog.bodyPoses.Count > 0)
            {
                var option = catalog.bodyPoses[Mathf.Clamp(state.BodyPoseIndex, 0, catalog.bodyPoses.Count - 1)];
                if (option.clip != null && !string.IsNullOrEmpty(option.assetPath))
                {
                    setup.poseInLibrary = option.custom;
                    setup.pose = option.custom ? Path.GetFileName(option.assetPath) : option.assetPath;
                    setup.poseGuid = option.custom ? "" : PhotoshootAssets.PathToGuid(option.assetPath);
                    if (option.custom) setup.PoseSource = option.assetPath;
                }
            }
            if (catalog != null && catalog.backgrounds.Count > 0)
            {
                var option = catalog.backgrounds[Mathf.Clamp(state.BackgroundIndex, 0, catalog.backgrounds.Count - 1)];
                if (!option.solidColor && !string.IsNullOrEmpty(option.assetPath))
                {
                    setup.backgroundInLibrary = option.custom;
                    setup.background = option.custom ? Path.GetFileName(option.assetPath) : option.assetPath;
                    setup.backgroundGuid = option.custom ? "" : PhotoshootAssets.PathToGuid(option.assetPath);
                    if (option.custom) setup.BackgroundSource = option.assetPath;
                }
            }
            setup.backgroundColor = state.BackgroundColor;
            if (catalog != null && catalog.lightPresets.Count > 0)
                setup.light = catalog.lightPresets[Mathf.Clamp(state.LightPresetIndex, 0, catalog.lightPresets.Count - 1)].displayName ?? "";
            setup.ambient = state.AmbientIntensity;
            setup.expression = state.SelectedFaceBlendshapes.OrderBy(name => name, StringComparer.OrdinalIgnoreCase).ToList();
            setup.effects = PhotoshootEffectSettings.All.Select(effect => new EffectSetting
            {
                effect = effect.ToString(), on = state.Effects.IsOn(effect), amount = state.Effects.Amount(effect)
            }).ToList();
            setup.comicColors = state.Effects.ComicColors;
            setup.comicDots = state.Effects.ComicDots;
            setup.comicDotSize = state.Effects.ComicDotSize;
            setup.inkThreshold = state.Effects.InkThreshold;
            setup.inkGrain = state.Effects.InkGrain;
            setup.inkColors = state.Effects.InkColors;
            setup.pencilOutline = state.Effects.PencilOutline;
            setup.pencilDarkness = state.Effects.PencilDarkness;
            setup.pencilColors = state.Effects.PencilColors;
            setup.focus = state.Effects.Focus.ToString();
            setup.focusPoint = state.Effects.FocusPoint;
            setup.focusDistance = state.Effects.FocusDistance;
            setup.lens = state.Effects.Lens.ToString();
            setup.foregroundBlur = state.Effects.ForegroundBlur;
            setup.backgroundBlur = state.Effects.BackgroundBlur;
            setup.bokeh = state.Effects.Bokeh;
            setup.framing = state.FramingPreset.HasValue ? state.FramingPreset.Value.ToString() : "";
            setup.zoom = state.Zoom;
            setup.placement = state.Placement;
            setup.turn = state.RotationDegrees;
            setup.tilt = state.TiltDegrees;
            setup.pivot = state.Pivot.ToString();
            setup.lookAtCamera = state.LookAtCamera;
            setup.lookWithEyes = state.LookWithEyes;
            setup.text = (state.Text ?? new PhotoshootText()).Clone();
            setup.refSheetBackground = state.RefSheetBackground;
            setup.refSheetSideFacesRight = state.RefSheetSideFacesRight;
            setup.refSheetZoom = state.RefSheetZoom;
            setup.refSheetLift = state.RefSheetLift;
            return setup;
        }

        /// <summary>
        /// Puts the arrangement back in <paramref name="state"/> (from its defaults). The user's own pose or background
        /// missing on this computer is taken back into their library from the copy in <paramref name="copiesFolder"/>.
        /// Returns what could not be put back, in words, or null.
        /// </summary>
        public string ApplyTo(PhotoshootState state, GameObject avatarRoot, string copiesFolder = null)
        {
            if (state == null) throw new ArgumentNullException(nameof(state));
            bool refSheet = state.RefSheetOpen;
            state.Reset(false);
            state.RefSheetOpen = refSheet;
            var missing = new List<string>();
            if (avatarRoot) state.EnsureCatalog(avatarRoot);
            var catalog = state.Catalog;
            if (catalog != null)
            {
                if (!string.IsNullOrEmpty(pose))
                {
                    int index = Find(catalog.bodyPoses, o => o.assetPath, o => o.custom, pose, poseGuid, poseInLibrary);
                    if (index < 0 && poseInLibrary && TryRestore(copiesFolder, poseCopy, file => PhotoshootPoses.Restore(file, Path.GetFileNameWithoutExtension(pose)), out string restored))
                    {
                        state.ReloadPoses(restored);
                        index = Chosen(state.Catalog.bodyPoses, state.BodyPoseIndex, o => o.assetPath, restored);
                    }
                    if (index >= 0) state.BodyPoseIndex = index;
                    else missing.Add("the pose " + Path.GetFileNameWithoutExtension(pose));
                }
                if (!string.IsNullOrEmpty(background) && background != ColorBackground)
                {
                    int index = Find(catalog.backgrounds, o => o.assetPath, o => o.custom, background, backgroundGuid, backgroundInLibrary);
                    if (index < 0 && backgroundInLibrary && TryRestore(copiesFolder, backgroundCopy, file => PhotoshootBackgrounds.Restore(file, Path.GetFileNameWithoutExtension(background)), out string restored))
                    {
                        state.ReloadBackgrounds(restored);
                        index = Chosen(state.Catalog.backgrounds, state.BackgroundIndex, o => o.assetPath, restored);
                    }
                    if (index >= 0) state.BackgroundIndex = index;
                    else missing.Add("the background " + Path.GetFileNameWithoutExtension(background));
                }
                if (!string.IsNullOrEmpty(light))
                {
                    int index = catalog.lightPresets.FindIndex(o => string.Equals(o.displayName, light, StringComparison.OrdinalIgnoreCase));
                    if (index >= 0) state.LightPresetIndex = index;
                    else missing.Add("the light " + light);
                }
                var faces = new HashSet<string>(catalog.faceBlendshapes.Select(o => o.name), StringComparer.OrdinalIgnoreCase);
                foreach (string name in expression ?? new List<string>())
                {
                    if (faces.Contains(name)) state.SelectedFaceBlendshapes.Add(name);
                    else missing.Add("the expression " + name);
                }
            }
            state.BackgroundColor = backgroundColor;
            state.AmbientIntensity = ambient;
            foreach (var setting in effects ?? new List<EffectSetting>())
            {
                if (!Enum.TryParse(setting.effect, out PhotoshootEffect effect)) continue;
                state.Effects.SetOn(effect, setting.on);
                state.Effects.SetAmount(effect, setting.amount);
            }
            state.Effects.ComicColors = comicColors;
            state.Effects.ComicDots = comicDots;
            state.Effects.ComicDotSize = comicDotSize;
            state.Effects.InkThreshold = inkThreshold;
            state.Effects.InkGrain = inkGrain;
            state.Effects.InkColors = inkColors;
            state.Effects.PencilOutline = pencilOutline;
            state.Effects.PencilDarkness = pencilDarkness;
            state.Effects.PencilColors = pencilColors;
            state.Effects.Focus = Enum.TryParse(focus, out PhotoshootFocus focused) ? focused : PhotoshootFocus.Eyes;
            state.Effects.FocusPoint = focusPoint;
            state.Effects.FocusDistance = focusDistance;
            state.Effects.Lens = Enum.TryParse(lens, out PhotoshootLens opening) ? opening : PhotoshootLens.Round;
            state.Effects.ForegroundBlur = foregroundBlur;
            state.Effects.BackgroundBlur = backgroundBlur;
            state.Effects.Bokeh = bokeh;
            state.FramingPreset = Enum.TryParse(framing, out PhotoshootService.FramingPreset preset) ? preset : (PhotoshootService.FramingPreset?)null;
            state.Zoom = Mathf.Clamp(zoom, PhotoshootState.MinZoom, PhotoshootState.MaxZoom);
            state.Placement = new Vector2(Mathf.Clamp(placement.x, -PhotoshootService.MaxPlacement, PhotoshootService.MaxPlacement),
                Mathf.Clamp(placement.y, -PhotoshootService.MaxPlacement, PhotoshootService.MaxPlacement));
            state.RotationDegrees = turn;
            state.TiltDegrees = tilt;
            state.Pivot = Enum.TryParse(pivot, out PhotoshootService.TurnPivot turnPivot) ? turnPivot : PhotoshootService.TurnPivot.Hips;
            state.LookAtCamera = lookAtCamera;
            state.LookWithEyes = Mathf.Clamp01(lookWithEyes);
            state.Text = text != null ? text.Clone() : new PhotoshootText();
            state.RefSheetBackground = refSheetBackground;
            state.RefSheetSideFacesRight = refSheetSideFacesRight;
            state.RefSheetZoom = refSheetZoom;
            state.RefSheetLift = refSheetLift;
            return missing.Count == 0 ? null : "Not found on this computer: " + string.Join(", ", missing) + ". The rest of the arrangement is back.";
        }

        // The built-in item by GUID (it survives a rename), else by path; the user's own by file name.
        private static int Find<T>(List<T> options, Func<T, string> path, Func<T, bool> custom, string wanted, string guid, bool inLibrary)
        {
            if (inLibrary)
                return options.FindIndex(o => custom(o) && string.Equals(Path.GetFileName(path(o) ?? ""), wanted, StringComparison.OrdinalIgnoreCase));
            if (!string.IsNullOrEmpty(guid))
            {
                string byGuid = PhotoshootAssets.GuidToPath(guid);
                int index = string.IsNullOrEmpty(byGuid) ? -1 : options.FindIndex(o => !custom(o) && string.Equals(path(o), byGuid, StringComparison.OrdinalIgnoreCase));
                if (index >= 0) return index;
            }
            return options.FindIndex(o => !custom(o) && string.Equals(path(o), wanted, StringComparison.OrdinalIgnoreCase));
        }

        // The index chosen after a reload, only when it is the restored file (a reload falls back to the first option).
        private static int Chosen<T>(List<T> options, int index, Func<T, string> path, string restored) =>
            index >= 0 && index < options.Count && string.Equals(Path.GetFullPath(path(options[index]) ?? ""), Path.GetFullPath(restored), StringComparison.OrdinalIgnoreCase) ? index : -1;

        private static bool TryRestore(string folder, string copy, Func<string, string> restore, out string restored)
        {
            restored = null;
            if (string.IsNullOrEmpty(folder) || string.IsNullOrEmpty(copy)) return false;
            string file = Path.Combine(folder, copy);
            if (!File.Exists(file)) return false;
            try { restored = restore(file); }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is InvalidOperationException) { return false; }
            return !string.IsNullOrEmpty(restored);
        }

        public string ToJson() => JsonUtility.ToJson(this, true);

        public static PhotoshootSetup FromJson(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return null;
            try { return JsonUtility.FromJson<PhotoshootSetup>(json); }
            catch (ArgumentException) { return null; }
        }

        /// <summary>The same arrangement, whatever it is of and whenever it was saved.</summary>
        public bool SameArrangement(PhotoshootSetup other)
        {
            if (other == null) return false;
            return Arrangement(this) == Arrangement(other);
        }

        private static string Arrangement(PhotoshootSetup setup)
        {
            var copy = FromJson(setup.ToJson());
            copy.subject = copy.blueprintId = copy.objectId = copy.saved = copy.poseCopy = copy.backgroundCopy = "";
            // A framing preset is fitted again on the avatar as it is now: its zoom and placement follow from it.
            if (!string.IsNullOrEmpty(copy.framing))
            {
                copy.zoom = 0f;
                copy.placement = Vector2.zero;
                copy.pivot = "";
            }
            return copy.ToJson();
        }
    }

    /// <summary>
    /// Keeps photoshoot setups as files in the project, one per subject, each in a folder of its own under a root the host
    /// chooses (in Assets: versioned and copied with the project, never reached from what VRChat builds since nothing in
    /// a scene refers to it). A setup is found by the subject's VRChat blueprint id first, then by Unity's object id.
    /// </summary>
    public static class PhotoshootSetupStore
    {
        public const string FileName = "photoshoot.json";

        /// <summary>The project the setups are read from: Unity's own in the editor; set by a player (N4N0's studio), which
        /// reads a project it never opens.</summary>
        public static string ProjectRootOverride;

        /// <summary>
        /// Where <see cref="Save"/> writes in a player: a folder of the player's own, laid out as the project is, whose files
        /// its host moves into the project. Null in the editor, which writes into the project through the asset database.
        /// </summary>
        public static string WriteRoot;

        private static string ProjectRoot => ProjectRootOverride ?? Path.GetDirectoryName(Application.dataPath);

        /// <summary>The asset path of the setup saved for this subject under <paramref name="root"/>, or null.</summary>
        public static string Find(string root, string blueprintId, string objectId)
        {
            string full = Path.Combine(ProjectRoot, root);
            if (!Directory.Exists(full)) return null;
            string byObject = null;
            foreach (string file in Directory.GetFiles(full, FileName, SearchOption.AllDirectories).OrderBy(f => f, StringComparer.OrdinalIgnoreCase))
            {
                PhotoshootSetup setup;
                try { setup = PhotoshootSetup.FromJson(File.ReadAllText(file)); }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { continue; }
                if (setup == null) continue;
                string asset = AssetPaths(file);
                if (!string.IsNullOrEmpty(blueprintId) && string.Equals(setup.blueprintId, blueprintId, StringComparison.Ordinal)) return asset;
                if (byObject == null && !string.IsNullOrEmpty(objectId) && string.Equals(setup.objectId, objectId, StringComparison.Ordinal)
                    && (string.IsNullOrEmpty(setup.blueprintId) || string.IsNullOrEmpty(blueprintId)))
                    byObject = asset;
            }
            return byObject;
        }

        public static PhotoshootSetup Load(string path)
        {
            if (string.IsNullOrEmpty(path)) return null;
            string full = Path.Combine(ProjectRoot, path);
            try { return File.Exists(full) ? PhotoshootSetup.FromJson(File.ReadAllText(full)) : null; }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { return null; }
        }

        /// <summary>The folder a setup's copies are kept in (beside it), as a full path.</summary>
        public static string CopiesFolder(string path) => string.IsNullOrEmpty(path) ? null : Path.GetDirectoryName(Path.Combine(ProjectRoot, path));

        /// <summary>
        /// Writes <paramref name="setup"/> to <paramref name="path"/> (an asset path ending in <see cref="FileName"/>), with
        /// copies of the user's own pose and background beside it, and imports it. Stale copies go.
        /// </summary>
        public static void Save(string path, PhotoshootSetup setup)
        {
            if (setup == null) throw new ArgumentNullException(nameof(setup));
            string folder = Path.GetDirectoryName(path).Replace('\\', '/');
            if (WriteRoot != null)
            {
                SaveAsFiles(path, folder, setup);
                return;
            }
#if !UNITY_EDITOR
            throw new InvalidOperationException("A player saves photoshoot setups through PhotoshootSetupStore.WriteRoot.");
#else
            EnsureFolder(folder);
            string fullFolder = Path.Combine(ProjectRoot, folder);
            setup.poseCopy = Copy(setup.PoseSource, fullFolder, "photoshoot pose", setup.poseInLibrary ? setup.poseCopy : null);
            setup.backgroundCopy = Copy(setup.BackgroundSource, fullFolder, "photoshoot background", setup.backgroundInLibrary ? setup.backgroundCopy : null);
            foreach (string stale in Directory.GetFiles(fullFolder, "photoshoot *").Where(f => !f.EndsWith(".meta", StringComparison.OrdinalIgnoreCase)))
            {
                string name = Path.GetFileName(stale);
                if (name == setup.poseCopy || name == setup.backgroundCopy) continue;
                AssetDatabase.DeleteAsset(folder + "/" + name);
            }
            setup.format = PhotoshootSetup.CurrentFormat;
            setup.saved = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ");
            File.WriteAllText(Path.Combine(ProjectRoot, path), setup.ToJson());
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            if (!string.IsNullOrEmpty(setup.poseCopy)) AssetDatabase.ImportAsset(folder + "/" + setup.poseCopy);
            if (!string.IsNullOrEmpty(setup.backgroundCopy)) AssetDatabase.ImportAsset(folder + "/" + setup.backgroundCopy);
#endif
        }

        /// <summary>
        /// <see cref="Save"/> for a player: the setup and its copies as plain files under <see cref="WriteRoot"/> at the same
        /// relative paths, for its host to move into the project (which removes the folder's other "photoshoot *" files, as the
        /// editor does). A copy kept in the project when no source is known is named as kept.
        /// </summary>
        private static void SaveAsFiles(string path, string folder, PhotoshootSetup setup)
        {
            string writeFolder = Path.Combine(WriteRoot, folder);
            string projectFolder = Path.Combine(ProjectRoot, folder);
            Directory.CreateDirectory(writeFolder);
            setup.poseCopy = Copy(setup.PoseSource, writeFolder, "photoshoot pose", setup.poseInLibrary ? setup.poseCopy : null, projectFolder);
            setup.backgroundCopy = Copy(setup.BackgroundSource, writeFolder, "photoshoot background", setup.backgroundInLibrary ? setup.backgroundCopy : null, projectFolder);
            setup.format = PhotoshootSetup.CurrentFormat;
            setup.saved = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ");
            File.WriteAllText(Path.Combine(WriteRoot, path), setup.ToJson());
        }

        private static void Writable(string file)
        {
            if (!File.Exists(file)) return;
            var attributes = File.GetAttributes(file);
            if ((attributes & FileAttributes.ReadOnly) != 0) File.SetAttributes(file, attributes & ~FileAttributes.ReadOnly);
        }

        // The library file copied beside the setup as "<name><ext>"; the copy already there is kept when no source is known.
        private static string Copy(string source, string folder, string name, string kept, string keptFolder = null)
        {
            if (string.IsNullOrEmpty(source) || !File.Exists(source)) return kept != null && File.Exists(Path.Combine(keptFolder ?? folder, kept)) ? kept : "";
            string file = name + Path.GetExtension(source).ToLowerInvariant();
            string target = Path.Combine(folder, file);
            // A copy of a read-only file is read-only too: the next save could not replace it.
            Writable(target);
            File.Copy(source, target, true);
            Writable(target);
            return file;
        }

#if UNITY_EDITOR
        private static void EnsureFolder(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder)) return;
            string parent = Path.GetDirectoryName(folder).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
        }
#endif

        private static string AssetPaths(string full)
        {
            string root = ProjectRoot.Replace('\\', '/').TrimEnd('/') + "/";
            string normalized = full.Replace('\\', '/');
            return normalized.StartsWith(root, StringComparison.OrdinalIgnoreCase) ? normalized.Substring(root.Length) : normalized;
        }

        /// <summary>A file-name-safe folder name for a subject.</summary>
        public static string FolderName(string name) => SafePaths.FileName(name, "Untitled");
    }
}
