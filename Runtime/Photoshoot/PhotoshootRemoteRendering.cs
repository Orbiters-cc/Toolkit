using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Orbiters.Toolkit.Editor.Photoshoot
{
    /// <summary>
    /// What a photoshoot host sends N4N0 (frames, card pictures, the catalog), built the same way by the editor's worker
    /// (<c>PhotoshootRemote</c>) and by N4N0's studio player.
    /// </summary>
    internal static class PhotoshootRemoteRendering
    {
        internal struct SwatchTask
        {
            public string Kind;
            public int Index;
            public string Key;
        }

        /// <summary>A rendered frame ready to send, or an error.</summary>
        internal sealed class FrameResult
        {
            public PhotoshootRemoteProtocol.FrameMetaPayload Meta;
            public byte[] Image;
            public bool Unsettled;
            public string Error;
        }

        internal static FrameResult RenderFrame(PhotoshootState state, GameObject avatarRoot, ulong seq, int width, int height, bool interactive, bool refit, bool forceBlendshapes, bool raw = false)
        {
            var size = new Vector2Int(width, height);
            Texture source;

            if (state.RefSheetOpen)
            {
                state.RenderRefSheet(avatarRoot, size, refit, forceBlendshapes);
                source = state.RefSheetPreview;
            }
            else
            {
                state.RenderPreview(avatarRoot, PhotoshootService.ShotKind.Thumbnail, size, forceBlendshapes);
                if (refit && state.FramingPreset.HasValue)
                {
                    if (state.TrySuggestFraming(PhotoshootService.ShotKind.Thumbnail, size, state.FramingPreset.Value, out float zoom, out Vector2 placement))
                    {
                        zoom = Mathf.Clamp(zoom, PhotoshootState.MinZoom, PhotoshootState.MaxZoom);
                        if (Mathf.Abs(Mathf.Log(zoom) - Mathf.Log(state.Zoom)) >= 0.01f || (placement - state.Placement).sqrMagnitude >= 0.0001f)
                        {
                            state.Zoom = zoom;
                            state.Placement = placement;
                            state.RenderPreview(avatarRoot, PhotoshootService.ShotKind.Thumbnail, size, false);
                        }
                    }
                }
                source = state.GetPreviewTexture(PhotoshootService.ShotKind.Thumbnail);
            }

            if (!string.IsNullOrEmpty(state.Error) || source == null)
            {
                return new FrameResult { Error = state.Error ?? "Photoshoot frame could not be rendered." };
            }

            bool unsettled = state.TakeUnsettled();
            var shotColors = !interactive && !state.RefSheetOpen ? PhotoshootFrames.ExtractShotColors(source) : new List<float[]>();
            float[] textBounds = null;
            byte[] encoded;
            string format = raw ? PhotoshootRemoteProtocol.RawPixels : interactive ? "jpg" : "png";

            var read = PhotoshootFrames.ReadTexture2D(source, width, height, upload: false);
            try
            {
                if (!state.RefSheetOpen && state.Text != null && !state.Text.IsEmpty)
                {
                    var textImg = PhotoshootTextRenderer.Render(state.Text, width, height, out var bounds);
                    if (textImg != null)
                    {
                        try
                        {
                            textBounds = new[] { bounds.x / width, bounds.y / height, bounds.width / width, bounds.height / height };
                            PhotoshootFrames.CompositePixels(read, textImg, bounds);
                        }
                        finally
                        {
                            Object.DestroyImmediate(textImg);
                        }
                    }
                }
                encoded = raw ? PhotoshootFrames.RawRows(read) : interactive ? read.EncodeToJPG(88) : read.EncodeToPNG();
            }
            finally
            {
                Object.DestroyImmediate(read);
            }

            var perFrame = state.PlacementPerFrame(PhotoshootService.ShotKind.Thumbnail, size);
            float liftPerView = state.RefSheetOpen ? state.RefSheetLiftPerView(size) : 1f;
            return new FrameResult
            {
                Unsettled = unsettled,
                Image = encoded,
                Meta = new PhotoshootRemoteProtocol.FrameMetaPayload
                {
                    seq = seq,
                    width = width,
                    height = height,
                    format = format,
                    refSheet = state.RefSheetOpen,
                    state = PhotoshootRemoteProtocol.StateDto.From(state),
                    placementPerFrame = new[] { perFrame.x, perFrame.y },
                    refSheetLiftPerView = liftPerView,
                    focus = state.Effects.Strength(PhotoshootEffect.DepthOfField) > 0f && !state.RefSheetOpen ? state.FocusDistance : 0f,
                    textBounds = textBounds,
                    shotColors = shotColors,
                    unsettled = unsettled,
                },
            };
        }

        /// <summary>The card pictures N4N0 said it keeps, as <see cref="AllSwatches"/> compares them.</summary>
        internal static HashSet<string> Cached(List<PhotoshootRemoteProtocol.SwatchRef> refs)
        {
            var set = new HashSet<string>();
            if (refs == null) return set;
            foreach (var r in refs)
            {
                if (r != null && !string.IsNullOrEmpty(r.key)) set.Add(SwatchId(r.kind, r.key));
            }
            return set;
        }

        private static string SwatchId(string kind, string key) =>
            (kind ?? "").Trim().ToLowerInvariant() + "\n" + (key ?? "").Trim().Replace('\\', '/').ToLowerInvariant();

        /// <summary>Every card picture of the catalog, poses first, but those N4N0 keeps already (<paramref name="cached"/>).</summary>
        internal static IEnumerable<SwatchTask> AllSwatches(PhotoshootState state, HashSet<string> cached = null)
        {
            foreach (var task in Swatches(state))
            {
                if (cached == null || !cached.Contains(SwatchId(task.Kind, task.Key))) yield return task;
            }
        }

        private static IEnumerable<SwatchTask> Swatches(PhotoshootState state)
        {
            if (state?.Catalog == null) yield break;
            for (int i = 0; i < state.Catalog.bodyPoses.Count; i++)
            {
                var p = state.Catalog.bodyPoses[i];
                yield return new SwatchTask { Kind = "pose", Index = i, Key = string.IsNullOrEmpty(p.assetPath) ? "__default_pose" : p.assetPath };
            }
            for (int i = 0; i < state.Catalog.lightPresets.Count; i++)
            {
                yield return new SwatchTask { Kind = "light", Index = i, Key = state.Catalog.lightPresets[i].displayName ?? ("light_" + i) };
            }
            for (int i = 0; i < state.Catalog.backgrounds.Count; i++)
            {
                var bg = state.Catalog.backgrounds[i];
                if (!bg.solidColor && bg.texture != null)
                {
                    yield return new SwatchTask { Kind = "background", Index = i, Key = bg.assetPath ?? bg.displayName ?? ("bg_" + i) };
                }
            }
        }

        /// <summary>A card picture as PNG with its description, or null when there is none to send.</summary>
        internal static byte[] RenderSwatch(PhotoshootState state, GameObject avatarRoot, SwatchTask task, out PhotoshootRemoteProtocol.SwatchMetaPayload meta)
        {
            meta = null;
            if (state?.Catalog == null || avatarRoot == null) return null;
            Texture tex = null;
            int maxSide = 64;
            switch (task.Kind)
            {
                case "pose":
                    if (task.Index >= 0 && task.Index < state.Catalog.bodyPoses.Count)
                        tex = state.GetPoseIcon(avatarRoot, state.Catalog.bodyPoses[task.Index]);
                    break;
                case "light":
                    if (task.Index >= 0 && task.Index < state.Catalog.lightPresets.Count)
                        tex = state.GetLightIcon(state.Catalog.lightPresets[task.Index]);
                    break;
                case "background":
                    if (task.Index >= 0 && task.Index < state.Catalog.backgrounds.Count)
                    {
                        tex = state.Catalog.backgrounds[task.Index].texture;
                        maxSide = 96;
                    }
                    break;
            }
            if (tex == null) return null;
            float scale = Mathf.Min(1f, maxSide / (float)Mathf.Max(1, Mathf.Max(tex.width, tex.height)));
            int w = Mathf.Max(1, Mathf.RoundToInt(tex.width * scale));
            int h = Mathf.Max(1, Mathf.RoundToInt(tex.height * scale));
            var read = PhotoshootFrames.ReadTexture2D(tex, w, h);
            try
            {
                meta = new PhotoshootRemoteProtocol.SwatchMetaPayload { kind = task.Kind, index = task.Index, key = task.Key };
                return read.EncodeToPNG();
            }
            finally
            {
                Object.DestroyImmediate(read);
            }
        }

        internal static PhotoshootRemoteProtocol.CatalogPayload Catalog(PhotoshootState state, GameObject avatarRoot, string blueprintId, bool hasAnimator, string missingArrangement, IEnumerable<string> fonts)
        {
            var cat = state.Catalog;
            return new PhotoshootRemoteProtocol.CatalogPayload
            {
                avatarName = avatarRoot.name,
                blueprintId = blueprintId,
                hasAnimator = hasAnimator,
                missingArrangement = missingArrangement,
                initialState = PhotoshootRemoteProtocol.StateDto.From(state),
                openedState = PhotoshootRemoteProtocol.StateDto.From(state),
                poses = cat.bodyPoses.Select(p => new PhotoshootRemoteProtocol.PoseItemDto
                {
                    displayName = p.displayName ?? "",
                    assetPath = p.assetPath ?? "",
                    custom = p.custom,
                }).ToList(),
                lights = cat.lightPresets.Select(l => new PhotoshootRemoteProtocol.LightItemDto
                {
                    displayName = l.displayName ?? "",
                }).ToList(),
                backgrounds = cat.backgrounds.Select(b => new PhotoshootRemoteProtocol.BackgroundItemDto
                {
                    displayName = b.displayName ?? "",
                    assetPath = b.assetPath ?? "",
                    solidColor = b.solidColor,
                    custom = b.custom,
                }).ToList(),
                blendshapes = cat.faceBlendshapes.Select(b => new PhotoshootRemoteProtocol.BlendshapeItemDto
                {
                    name = b.name ?? "",
                    rendererCount = b.rendererCount,
                }).ToList(),
                fonts = fonts.Select(path => new PhotoshootRemoteProtocol.FontItemDto
                {
                    assetPath = path,
                    familyName = PhotoshootText.FamilyName(PhotoshootText.LoadFont(path)),
                }).ToList(),
            };
        }

        /// <summary>Applies a framing preset (rendering first when nothing was drawn yet).</summary>
        internal static void ApplyPreset(PhotoshootState state, GameObject avatarRoot, PhotoshootService.FramingPreset preset, int w, int h)
        {
            if (!state.HasPreviewTexture(PhotoshootService.ShotKind.Thumbnail))
            {
                state.RenderPreview(avatarRoot, PhotoshootService.ShotKind.Thumbnail, new Vector2Int(w, h), false);
            }
            if (state.TrySuggestFraming(PhotoshootService.ShotKind.Thumbnail, new Vector2Int(w, h), preset, out float zoom, out Vector2 placement))
            {
                state.FramingPreset = preset;
                state.Zoom = Mathf.Clamp(zoom, PhotoshootState.MinZoom, PhotoshootState.MaxZoom);
                state.Placement = new Vector2(
                    Mathf.Clamp(placement.x, -PhotoshootService.MaxPlacement, PhotoshootService.MaxPlacement),
                    Mathf.Clamp(placement.y, -PhotoshootService.MaxPlacement, PhotoshootService.MaxPlacement));
            }
        }

        internal static void ResetFraming(PhotoshootState state)
        {
            if (state.RefSheetOpen)
            {
                state.RefSheetZoom = 1f;
                state.RefSheetLift = 0f;
            }
            else
            {
                state.FramingPreset = null;
                state.Zoom = PhotoshootState.DefaultZoom;
                state.Placement = Vector2.zero;
                state.RotationDegrees = 0f;
                state.TiltDegrees = 0f;
                state.Pivot = PhotoshootService.TurnPivot.Hips;
            }
        }

        /// <summary>The setup to store: everything now, or (ref sheet only) the stored one with the ref sheet's framing.</summary>
        internal static PhotoshootSetup SetupToKeep(PhotoshootState state, GameObject avatarRoot, bool refSheetOnly, PhotoshootSetup stored, PhotoshootSetup opened)
        {
            var now = PhotoshootSetup.From(state, avatarRoot);
            var toStore = refSheetOnly ? (stored ?? opened ?? now) : now;
            if (refSheetOnly)
            {
                toStore.refSheetBackground = now.refSheetBackground;
                toStore.refSheetSideFacesRight = now.refSheetSideFacesRight;
                toStore.refSheetZoom = now.refSheetZoom;
                toStore.refSheetLift = now.refSheetLift;
            }
            return toStore;
        }
    }
}
