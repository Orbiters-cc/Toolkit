using System;
using System.Collections.Generic;
using System.Text;
using Newtonsoft.Json;
using Orbiters.Toolkit.Editor.LiveLink;
using UnityEngine;

namespace Orbiters.Toolkit.Editor.Photoshoot
{
    /// <summary>
    /// Wire protocol between Orbiters - N4N0 and Unity's photoshoot worker (batch-mode or attached interactive editor),
    /// carried over <see cref="LiveLinkServer"/> on loopback with a per-session token and HMAC proof handshake.
    /// </summary>
    internal static class PhotoshootRemoteProtocol
    {
        /// <summary>ASCII "OPS1" little-endian.</summary>
        internal const uint Magic = 0x3153504Fu;
        internal const byte Version = 1;
        internal const int MaxPayloadBytes = 32 * 1024 * 1024;
        /// <summary>A frame's format when it is not encoded: RGBA, 8 bits each, the top row first. Encoding and decoding a picture
        /// for the same computer was most of its time (batch 1233).</summary>
        internal const string RawPixels = "rgba8";
        internal static bool Raw(string pixels) => string.Equals(pixels, RawPixels, StringComparison.OrdinalIgnoreCase);

        internal enum FrameType : byte
        {
            // Client -> Unity
            Hello = 1,
            OpenAvatar = 2,
            Render = 3,
            ApplyPreset = 4,
            BeginTurn = 5,
            ResetFraming = 6,
            AddPose = 7,
            RemovePose = 8,
            AddBackground = 9,
            RemoveBackground = 10,
            Capture = 11,
            KeepArrangement = 12,
            Ping = 13,
            Bye = 14,
            /// <summary>N4N0 changed the user's pose or background library (a player's <see cref="LibraryChange"/>): read it again.</summary>
            ReloadLibrary = 15,
            /// <summary>A player: make the fast-opening copy of an avatar's bundle now, before it is opened.</summary>
            PrepareBundle = 16,

            // Unity -> Client
            Welcome = 101,
            Catalog = 102,
            Frame = 103,
            Swatch = 104,
            Captured = 105,
            StateUpdated = 106,
            Error = 107,
            Pong = 108,
            /// <summary>A player's answer to adding or removing a pose or background: the files for N4N0 to copy and delete.</summary>
            LibraryChange = 109,
            /// <summary>A player's answer to <see cref="PrepareBundle"/>.</summary>
            Prepared = 110,
        }

        internal static readonly LiveLinkFormat Format = new LiveLinkFormat(
            Magic,
            Version,
            MaxPayloadBytes,
            type => Enum.IsDefined(typeof(FrameType), type));

        /// <summary>Binary payload: u32_le JSON byte length + UTF-8 JSON + raw image bytes.</summary>
        internal static byte[] EncodeBinary(object meta, byte[] imageBytes)
        {
            byte[] metaBytes = LiveLinkJson.Encode(meta);
            imageBytes ??= Array.Empty<byte>();
            var data = new byte[4 + metaBytes.Length + imageBytes.Length];
            BitConverter.GetBytes(metaBytes.Length).CopyTo(data, 0);
            metaBytes.CopyTo(data, 4);
            imageBytes.CopyTo(data, 4 + metaBytes.Length);
            return data;
        }

        internal static bool DecodeInbound(LiveLinkFrame frame)
        {
            try
            {
                switch ((FrameType)frame.Type)
                {
                    case FrameType.Hello: frame.Decoded = LiveLinkJson.Decode<HelloPayload>(frame.Payload) ?? new HelloPayload(); break;
                    case FrameType.OpenAvatar: frame.Decoded = LiveLinkJson.Decode<OpenAvatarPayload>(frame.Payload); break;
                    case FrameType.Render: frame.Decoded = LiveLinkJson.Decode<RenderPayload>(frame.Payload); break;
                    case FrameType.ApplyPreset: frame.Decoded = LiveLinkJson.Decode<ApplyPresetPayload>(frame.Payload); break;
                    case FrameType.BeginTurn: frame.Decoded = LiveLinkJson.Decode<SeqPayload>(frame.Payload) ?? new SeqPayload(); break;
                    case FrameType.ResetFraming: frame.Decoded = LiveLinkJson.Decode<ResetFramingPayload>(frame.Payload) ?? new ResetFramingPayload(); break;
                    case FrameType.AddPose: frame.Decoded = LiveLinkJson.Decode<PathPayload>(frame.Payload); break;
                    case FrameType.RemovePose: frame.Decoded = LiveLinkJson.Decode<AssetPathPayload>(frame.Payload); break;
                    case FrameType.AddBackground: frame.Decoded = LiveLinkJson.Decode<PathPayload>(frame.Payload); break;
                    case FrameType.RemoveBackground: frame.Decoded = LiveLinkJson.Decode<AssetPathPayload>(frame.Payload); break;
                    case FrameType.Capture: frame.Decoded = LiveLinkJson.Decode<CapturePayload>(frame.Payload); break;
                    case FrameType.KeepArrangement: frame.Decoded = LiveLinkJson.Decode<KeepArrangementPayload>(frame.Payload); break;
                    case FrameType.ReloadLibrary: frame.Decoded = LiveLinkJson.Decode<ReloadLibraryPayload>(frame.Payload); break;
                    case FrameType.PrepareBundle: frame.Decoded = LiveLinkJson.Decode<PrepareBundlePayload>(frame.Payload); break;
                    case FrameType.Ping: frame.Decoded = new SeqPayload(); break;
                    case FrameType.Bye: frame.Decoded = frame.Payload.Length > 0 ? (LiveLinkJson.Decode<ByePayload>(frame.Payload) ?? new ByePayload()) : new ByePayload(); break;
                    default: return false;
                }
                return frame.Decoded != null;
            }
            catch (Exception)
            {
                return false;
            }
        }

        // ---- Endpoint & Attach request files --------------------------------------------------------------------

        internal sealed class EndpointInfo
        {
            public int protocol = Version;
            public int pid;
            public int port;
            public string token = "";
            public string mode = "batch";
            public string sessionId = "";
            public string projectPath = "";
            public string unityVersion = "";
        }

        internal sealed class AttachRequest
        {
            public string sessionId = "";
            public string endpointFile = "";
            public string createdUtc = "";
        }

        // ---- Inbound payloads -----------------------------------------------------------------------------------

        internal sealed class HelloPayload
        {
            public string client = "";
            public int protocol = Version;
        }

        internal sealed class OpenAvatarPayload
        {
            public string blueprintId = "";
            public string scene = "";
            public string path = "";
            public string name = "";
            /// <summary>A player: the avatar's built bundle (LZ4), and what the editor would know of it.</summary>
            public string bundle = "";
            public string objectId = "";
            public string projectPath = "";
            /// <summary>Card pictures N4N0 already keeps for this avatar: they are not rendered or sent again.</summary>
            public List<SwatchRef> cachedSwatches = new List<SwatchRef>();
        }

        /// <summary>One card picture, by its kind ("pose", "light", "background") and its key as a Swatch frame names it.</summary>
        internal sealed class SwatchRef
        {
            public string kind = "";
            public string key = "";
        }

        internal sealed class PrepareBundlePayload
        {
            public string bundle = "";
        }

        internal sealed class PreparedPayload
        {
            public string bundle = "";
            public bool ok;
            /// <summary>Whether the copy was already there.</summary>
            public bool cached;
            public double milliseconds;
            public string error;
            /// <summary>The names of the assets in the build (an SDK build is told apart by its avatar's id in one).</summary>
            public List<string> assets = new List<string>();
        }

        internal sealed class ReloadLibraryPayload
        {
            /// <summary>"pose" or "background".</summary>
            public string kind = "";
            /// <summary>The library file to choose (one just added), or empty.</summary>
            public string select = "";
        }

        internal sealed class RenderPayload
        {
            public ulong seq;
            public int width = 512;
            public int height = 384;
            public bool interactive;
            public bool refit;
            public bool forceBlendshapes;
            /// <summary><see cref="RawPixels"/>: the picture as it is, not encoded (an N4N0 that says nothing gets JPG and PNG).</summary>
            public string pixels = "";
            public StateDto state;
        }

        internal sealed class ApplyPresetPayload
        {
            public ulong seq;
            public string preset = "";
            public int width = 512;
            public int height = 384;
            public string pixels = "";
        }

        internal sealed class SeqPayload
        {
            public ulong seq;
        }

        internal sealed class ResetFramingPayload
        {
            public ulong seq;
            public int width = 512;
            public int height = 384;
            public string pixels = "";
        }

        internal sealed class PathPayload
        {
            public string path = "";
        }

        internal sealed class AssetPathPayload
        {
            public string assetPath = "";
        }

        internal sealed class CapturePayload
        {
            public ulong seq;
            public string kind = "thumbnail";
            public bool saveToProject = true;
            public bool keepArrangement = true;
            public StateDto state;
        }

        internal sealed class KeepArrangementPayload
        {
            public ulong seq;
            public StateDto state;
        }

        internal sealed class ByePayload
        {
            public bool shutdown;
        }

        // ---- Outbound payloads ----------------------------------------------------------------------------------

        internal sealed class WelcomePayload
        {
            public int protocol = Version;
            public string mode = "batch";
            /// <summary>"direct": the host writes into the project and the library itself; "staged": a player, which writes
            /// only into its own folder and lists in its answers what N4N0 copies and deletes.</summary>
            public string writes = "direct";
            public string unityVersion = "";
            public string projectPath = "";
        }

        internal sealed class PoseItemDto
        {
            public string displayName = "";
            public string assetPath = "";
            public bool custom;
        }

        internal sealed class LightItemDto
        {
            public string displayName = "";
        }

        internal sealed class BackgroundItemDto
        {
            public string displayName = "";
            public string assetPath = "";
            public bool solidColor;
            public bool custom;
        }

        internal sealed class BlendshapeItemDto
        {
            public string name = "";
            public int rendererCount;
        }

        internal sealed class FontItemDto
        {
            public string assetPath = "";
            public string familyName = "";
        }

        internal sealed class CatalogPayload
        {
            public string avatarName = "";
            public string blueprintId = "";
            public bool hasAnimator;
            public string missingArrangement;
            public StateDto initialState;
            public StateDto openedState;
            public List<PoseItemDto> poses = new List<PoseItemDto>();
            public List<LightItemDto> lights = new List<LightItemDto>();
            public List<BackgroundItemDto> backgrounds = new List<BackgroundItemDto>();
            public List<BlendshapeItemDto> blendshapes = new List<BlendshapeItemDto>();
            public List<FontItemDto> fonts = new List<FontItemDto>();
        }

        internal sealed class FrameMetaPayload
        {
            public ulong seq;
            public int width;
            public int height;
            public string format = "png";
            public bool refSheet;
            public StateDto state;
            public float[] placementPerFrame;
            public float refSheetLiftPerView;
            /// <summary>How far from the camera the depth of field is sharp, in metres (0 while it is off).</summary>
            public float focus;
            public float[] textBounds;
            public List<float[]> shotColors = new List<float[]>();
            public bool unsettled;
        }

        internal sealed class SwatchMetaPayload
        {
            public string kind = "";
            public int index;
            public string key = "";
        }

        /// <summary>One file a player wrote in its own folder, for N4N0 to copy to <see cref="to"/> (a full path).</summary>
        internal sealed class StagedCopy
        {
            public string from = "";
            public string to = "";
        }

        /// <summary>A player's writes: copies to make and files to delete (with their .meta), all as full paths.</summary>
        internal sealed class StagedFiles
        {
            public List<StagedCopy> copy = new List<StagedCopy>();
            public List<string> remove = new List<string>();
            [JsonIgnore] public bool IsEmpty => copy.Count == 0 && remove.Count == 0;
        }

        internal sealed class LibraryChangePayload
        {
            public string kind = "";
            public string select = "";
            public StagedFiles files = new StagedFiles();
        }

        internal sealed class CapturedMetaPayload
        {
            public ulong seq;
            public string kind = "thumbnail";
            public int width;
            public int height;
            public string localPath;
            public bool arrangementSaved;
            public string warning;
            /// <summary>A player: the picture and arrangement for N4N0 to put into the project (empty from an editor, never null).</summary>
            public StagedFiles staged = new StagedFiles();
        }

        internal sealed class StateUpdatedPayload
        {
            public ulong seq;
            public StateDto state;
            public float[] placementPerFrame;
            public StagedFiles staged = new StagedFiles();
        }

        internal sealed class ErrorPayload
        {
            public ulong seq;
            public string code = "error";
            public string message = "";
        }

        // ---- Shared photoshoot state DTO ------------------------------------------------------------------------

        internal sealed class EffectValueDto
        {
            public bool on;
            public float amount = PhotoshootEffectSettings.DefaultAmount;
        }

        internal sealed class DepthOfFieldDto
        {
            public int focus;
            public float[] point = { 0.5f, 0.5f };
            public float distance = PhotoshootEffectSettings.DefaultFocusDistance;
            public int shape = (int)PhotoshootLens.Round;
            public float near = 1f;
            public float far = 1f;
            public float bokeh = PhotoshootEffectSettings.DefaultAmount;

            internal static DepthOfFieldDto From(PhotoshootEffectSettings s) => new DepthOfFieldDto
            {
                focus = (int)s.Focus, point = new[] { s.FocusPoint.x, s.FocusPoint.y }, distance = s.FocusDistance, shape = (int)s.Lens,
                near = s.ForegroundBlur, far = s.BackgroundBlur, bokeh = s.Bokeh,
            };

            internal void ApplyTo(PhotoshootEffectSettings s)
            {
                if (Enum.IsDefined(typeof(PhotoshootFocus), focus)) s.Focus = (PhotoshootFocus)focus;
                if (point != null && point.Length == 2) s.FocusPoint = new Vector2(point[0], point[1]);
                s.FocusDistance = distance;
                if (Enum.IsDefined(typeof(PhotoshootLens), shape)) s.Lens = (PhotoshootLens)shape;
                s.ForegroundBlur = near;
                s.BackgroundBlur = far;
                s.Bokeh = bokeh;
            }
        }

        internal sealed class EffectsDto
        {
            public EffectValueDto bloom = new EffectValueDto();
            public EffectValueDto halftone = new EffectValueDto();
            public EffectValueDto ambientOcclusion = new EffectValueDto();
            public EffectValueDto depthOfField = new EffectValueDto();
            public EffectValueDto chromaticAberration = new EffectValueDto();
            public EffectValueDto grain = new EffectValueDto();
            public EffectValueDto lensDistortion = new EffectValueDto();
            public EffectValueDto vignette = new EffectValueDto();
            public int comicColors = PhotoshootEffectSettings.DefaultComicColors;
            public bool comicDots;
            public float comicDotSize = PhotoshootEffectSettings.DefaultComicDotSize;
            // Ink bleed (its amount the bleed) and Pencil (its amount the hatching), and their other settings.
            public EffectValueDto inkBleed = new EffectValueDto();
            public float inkThreshold = PhotoshootEffectSettings.DefaultInkThreshold;
            public float inkGrain = PhotoshootEffectSettings.DefaultInkGrain;
            public int inkColors;
            public EffectValueDto pencil = new EffectValueDto { amount = PhotoshootEffectSettings.DefaultPencilStrokes };
            public float pencilOutline = PhotoshootEffectSettings.DefaultPencilOutline;
            public float pencilDarkness = PhotoshootEffectSettings.DefaultPencilDarkness;
            public int pencilColors;
            /// <summary>The depth of field's focus and lens. None from an N4N0 that does not know them: they stay as they are.</summary>
            public DepthOfFieldDto lens;

            internal static EffectsDto From(PhotoshootEffectSettings s) => new EffectsDto
            {
                bloom = new EffectValueDto { on = s.IsOn(PhotoshootEffect.Bloom), amount = s.Amount(PhotoshootEffect.Bloom) },
                halftone = new EffectValueDto { on = s.IsOn(PhotoshootEffect.Halftone), amount = s.Amount(PhotoshootEffect.Halftone) },
                ambientOcclusion = new EffectValueDto { on = s.IsOn(PhotoshootEffect.AmbientOcclusion), amount = s.Amount(PhotoshootEffect.AmbientOcclusion) },
                depthOfField = new EffectValueDto { on = s.IsOn(PhotoshootEffect.DepthOfField), amount = s.Amount(PhotoshootEffect.DepthOfField) },
                chromaticAberration = new EffectValueDto { on = s.IsOn(PhotoshootEffect.ChromaticAberration), amount = s.Amount(PhotoshootEffect.ChromaticAberration) },
                grain = new EffectValueDto { on = s.IsOn(PhotoshootEffect.Grain), amount = s.Amount(PhotoshootEffect.Grain) },
                lensDistortion = new EffectValueDto { on = s.IsOn(PhotoshootEffect.LensDistortion), amount = s.Amount(PhotoshootEffect.LensDistortion) },
                vignette = new EffectValueDto { on = s.IsOn(PhotoshootEffect.Vignette), amount = s.Amount(PhotoshootEffect.Vignette) },
                comicColors = s.ComicColors,
                comicDots = s.ComicDots,
                comicDotSize = s.ComicDotSize,
                inkBleed = new EffectValueDto { on = s.IsOn(PhotoshootEffect.InkBleed), amount = s.Amount(PhotoshootEffect.InkBleed) },
                inkThreshold = s.InkThreshold,
                inkGrain = s.InkGrain,
                inkColors = s.InkColors,
                pencil = new EffectValueDto { on = s.IsOn(PhotoshootEffect.Pencil), amount = s.Amount(PhotoshootEffect.Pencil) },
                pencilOutline = s.PencilOutline,
                pencilDarkness = s.PencilDarkness,
                pencilColors = s.PencilColors,
                lens = DepthOfFieldDto.From(s),
            };

            internal void ApplyTo(PhotoshootEffectSettings s)
            {
                ApplyOne(s, PhotoshootEffect.Bloom, bloom);
                ApplyOne(s, PhotoshootEffect.Halftone, halftone);
                ApplyOne(s, PhotoshootEffect.AmbientOcclusion, ambientOcclusion);
                ApplyOne(s, PhotoshootEffect.DepthOfField, depthOfField);
                ApplyOne(s, PhotoshootEffect.ChromaticAberration, chromaticAberration);
                ApplyOne(s, PhotoshootEffect.Grain, grain);
                ApplyOne(s, PhotoshootEffect.LensDistortion, lensDistortion);
                ApplyOne(s, PhotoshootEffect.Vignette, vignette);
                s.ComicColors = comicColors;
                s.ComicDots = comicDots;
                s.ComicDotSize = comicDotSize;
                ApplyOne(s, PhotoshootEffect.InkBleed, inkBleed);
                s.InkThreshold = inkThreshold;
                s.InkGrain = inkGrain;
                s.InkColors = inkColors;
                ApplyOne(s, PhotoshootEffect.Pencil, pencil);
                s.PencilOutline = pencilOutline;
                s.PencilDarkness = pencilDarkness;
                s.PencilColors = pencilColors;
                lens?.ApplyTo(s);
            }

            private static void ApplyOne(PhotoshootEffectSettings s, PhotoshootEffect e, EffectValueDto v)
            {
                if (v == null) return;
                s.SetOn(e, v.on);
                s.SetAmount(e, v.amount);
            }
        }

        internal sealed class TextDto
        {
            public string value = "";
            public string font = "";
            public float[] center = { 0.5f, 0.8f };
            public float size = 0.13f;
            public float[] color = { 1f, 1f, 1f, 1f };
            public string style = nameof(PhotoshootTextStyle.Outline);

            internal static TextDto From(PhotoshootText t)
            {
                t ??= new PhotoshootText();
                return new TextDto
                {
                    value = t.value ?? "",
                    font = t.font ?? "",
                    center = new[] { t.center.x, t.center.y },
                    size = t.size,
                    color = ColorToArray(t.color),
                    style = t.style.ToString(),
                };
            }

            internal PhotoshootText ToText()
            {
                var t = new PhotoshootText
                {
                    value = value ?? "",
                    font = font ?? "",
                    center = center != null && center.Length >= 2 ? new Vector2(Mathf.Clamp01(center[0]), Mathf.Clamp01(center[1])) : new Vector2(0.5f, 0.8f),
                    size = Mathf.Clamp(size, PhotoshootText.MinSize, PhotoshootText.MaxSize),
                    color = ArrayToColor(color, Color.white),
                    style = Enum.TryParse(style, true, out PhotoshootTextStyle parsed) ? parsed : PhotoshootTextStyle.Outline,
                };
                return t;
            }
        }

        internal sealed class StateDto
        {
            public int bodyPoseIndex;
            public int backgroundIndex;
            public float[] backgroundColor = ColorToArray(PhotoshootService.DefaultBackgroundColor);
            public int lightPresetIndex;
            public float ambientIntensity = 1f;
            public string framingPreset;
            public float zoom = PhotoshootState.DefaultZoom;
            public float[] placement = { 0f, 0f };
            public float rotationDegrees;
            public float tiltDegrees;
            public string pivot = nameof(PhotoshootService.TurnPivot.Hips);
            public bool lookAtCamera;
            public float lookWithEyes = 0.5f;
            public List<string> selectedFaceBlendshapes = new List<string>();
            public EffectsDto effects = new EffectsDto();
            public TextDto text = new TextDto();
            public bool refSheetOpen;
            public float[] refSheetBackground = ColorToArray(PhotoshootRefSheet.DefaultBackground);
            public bool refSheetSideFacesRight;
            public float refSheetZoom = 1f;
            public float refSheetLift;

            internal static StateDto From(PhotoshootState s) => new StateDto
            {
                bodyPoseIndex = s.BodyPoseIndex,
                backgroundIndex = s.BackgroundIndex,
                backgroundColor = ColorToArray(s.BackgroundColor),
                lightPresetIndex = s.LightPresetIndex,
                ambientIntensity = s.AmbientIntensity,
                framingPreset = s.FramingPreset.HasValue ? s.FramingPreset.Value.ToString() : null,
                zoom = s.Zoom,
                placement = new[] { s.Placement.x, s.Placement.y },
                rotationDegrees = s.RotationDegrees,
                tiltDegrees = s.TiltDegrees,
                pivot = s.Pivot.ToString(),
                lookAtCamera = s.LookAtCamera,
                lookWithEyes = s.LookWithEyes,
                selectedFaceBlendshapes = new List<string>(s.SelectedFaceBlendshapes),
                effects = EffectsDto.From(s.Effects),
                text = TextDto.From(s.Text),
                refSheetOpen = s.RefSheetOpen,
                refSheetBackground = ColorToArray(s.RefSheetBackground),
                refSheetSideFacesRight = s.RefSheetSideFacesRight,
                refSheetZoom = s.RefSheetZoom,
                refSheetLift = s.RefSheetLift,
            };

            internal void ApplyTo(PhotoshootState s, GameObject avatarRoot)
            {
                s.EnsureCatalog(avatarRoot);
                s.BodyPoseIndex = s.Catalog.bodyPoses.Count > 0 ? Mathf.Clamp(bodyPoseIndex, 0, s.Catalog.bodyPoses.Count - 1) : 0;
                s.BackgroundIndex = s.Catalog.backgrounds.Count > 0 ? Mathf.Clamp(backgroundIndex, 0, s.Catalog.backgrounds.Count - 1) : 0;
                s.BackgroundColor = ArrayToColor(backgroundColor, PhotoshootService.DefaultBackgroundColor);
                s.LightPresetIndex = s.Catalog.lightPresets.Count > 0 ? Mathf.Clamp(lightPresetIndex, 0, s.Catalog.lightPresets.Count - 1) : 0;
                s.AmbientIntensity = ambientIntensity;
                s.FramingPreset = !string.IsNullOrEmpty(framingPreset) && Enum.TryParse(framingPreset, true, out PhotoshootService.FramingPreset preset)
                    ? preset : (PhotoshootService.FramingPreset?)null;
                s.Zoom = Mathf.Clamp(zoom, PhotoshootState.MinZoom, PhotoshootState.MaxZoom);
                if (placement != null && placement.Length >= 2)
                {
                    s.Placement = new Vector2(
                        Mathf.Clamp(placement[0], -PhotoshootService.MaxPlacement, PhotoshootService.MaxPlacement),
                        Mathf.Clamp(placement[1], -PhotoshootService.MaxPlacement, PhotoshootService.MaxPlacement));
                }
                s.RotationDegrees = rotationDegrees;
                s.TiltDegrees = tiltDegrees;
                if (!string.IsNullOrEmpty(pivot) && Enum.TryParse(pivot, true, out PhotoshootService.TurnPivot parsedPivot))
                {
                    s.Pivot = parsedPivot;
                }
                s.LookAtCamera = lookAtCamera;
                s.LookWithEyes = Mathf.Clamp01(lookWithEyes);
                s.SelectedFaceBlendshapes.Clear();
                if (selectedFaceBlendshapes != null)
                {
                    foreach (string name in selectedFaceBlendshapes)
                    {
                        if (!string.IsNullOrWhiteSpace(name)) s.SelectedFaceBlendshapes.Add(name);
                    }
                }
                effects?.ApplyTo(s.Effects);
                s.Text = text != null ? text.ToText() : new PhotoshootText();
                s.RefSheetOpen = refSheetOpen;
                s.RefSheetBackground = ArrayToColor(refSheetBackground, PhotoshootRefSheet.DefaultBackground);
                s.RefSheetSideFacesRight = refSheetSideFacesRight;
                s.RefSheetZoom = refSheetZoom;
                s.RefSheetLift = refSheetLift;
                s.EnsureCatalog(avatarRoot);
            }
        }

        internal static float[] ColorToArray(Color c) => new[] { c.r, c.g, c.b, c.a };

        internal static Color ArrayToColor(float[] a, Color fallback) =>
            a != null && a.Length >= 3 ? new Color(Mathf.Clamp01(a[0]), Mathf.Clamp01(a[1]), Mathf.Clamp01(a[2]), a.Length >= 4 ? Mathf.Clamp01(a[3]) : 1f) : fallback;
    }
}
