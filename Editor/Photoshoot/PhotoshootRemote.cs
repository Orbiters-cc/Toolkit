using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using Orbiters.Toolkit.Editor.LiveLink;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Debug = UnityEngine.Debug;

namespace Orbiters.Toolkit.Editor.Photoshoot
{
    /// <summary>
    /// Remote photoshoot worker for Orbiters - N4N0: runs either in a hidden batch-mode Unity process
    /// (<see cref="RunBatch"/>) or on demand inside an already-open interactive Unity editor when N4N0 writes
    /// <c>UserSettings/Orbiters/Photoshoot/attach.json</c>. Uses the exact same <see cref="PhotoshootService"/>,
    /// <see cref="PhotoshootState"/>, <see cref="PhotoshootEffects"/>, <see cref="PhotoshootTextRenderer"/> and
    /// <see cref="PhotoshootSetupStore"/> as My Avatar.
    /// </summary>
    [InitializeOnLoad]
    public static class PhotoshootRemote
    {
        private const string SetupRoot = "Assets/Orbiters/MyAvatar/Thumbnails";
        private const string MyAvatarFontFolder = "Packages/orbiters.myavatar/Editor/Fonts";
        private const string AttachRelativePath = "UserSettings/Orbiters/Photoshoot/attach.json";
        private static readonly Vector2Int ThumbnailCaptureSize = new Vector2Int(1200, 900);
        private const double AttachPollInterval = 0.5;
        private const double BatchConnectTimeout = 90.0;
        private const double DisconnectTimeout = 12.0;

        /// <summary>Returns the VRChat blueprint ID of an avatar root (registered by Orbiters.Toolkit.Editor.VRChat).</summary>
        public static Func<GameObject, string> FindBlueprintId;

        private static LiveLinkServer server;
        private static string token;
        private static string endpointFile;
        private static string sessionId = "";
        private static bool batchMode;
        private static double startedAt;
        private static double disconnectedAt = -1;
        private static bool everConnected;
        private static int activeConnection = -1;
        private static double nextAttachPoll;
        // Batch mode: the N4N0 process that started this worker; once it is gone the worker quits (checked each second).
        private static int parentPid;
        private static double nextParentCheck;

        // Current avatar photoshoot session.
        private static PhotoshootState state;
        private static GameObject avatarRoot;
        private static Component myAvatarComponent;
        private static string currentBlueprintId = "";
        private static string setupPath;
        private static PhotoshootSetup openedSetup;
        private static Scene? openedAdditiveScene;
        private static readonly List<string> textFonts = new List<string>();
        private static readonly Queue<PhotoshootRemoteRendering.SwatchTask> swatchQueue = new Queue<PhotoshootRemoteRendering.SwatchTask>();
        /// <summary>The card pictures N4N0 keeps for the open avatar (sent with OpenAvatar): never rendered again.</summary>
        private static HashSet<string> cachedSwatches = new HashSet<string>();

        // Settle re-renders after a pose or expression change (skinned meshes catch up over 2 ticks).
        private static int settleRemaining;
        private static ulong settleSeq;
        private static int settleWidth = 512;
        private static int settleHeight = 384;
        private static bool settleInteractive;
        private static bool settleRaw;

        static PhotoshootRemote()
        {
            if (Application.isBatchMode) return;
            EditorApplication.update += PollAttach;
            EditorApplication.quitting += Stop;
            AssemblyReloadEvents.beforeAssemblyReload += Stop;
        }

        /// <summary>
        /// Batch-mode entry point invoked by Orbiters - N4N0:
        /// <c>Unity -batchmode -projectPath &lt;p&gt; -executeMethod Orbiters.Toolkit.Editor.Photoshoot.PhotoshootRemote.RunBatch -orbitersPhotoshootEndpoint &lt;file&gt;</c>
        /// (without <c>-quit</c> and without <c>-nographics</c> so GPU shaders render identically to My Avatar).
        /// </summary>
        public static void RunBatch()
        {
            string ep = CommandLineArg("-orbitersPhotoshootEndpoint");
            if (string.IsNullOrWhiteSpace(ep))
            {
                Debug.LogError("[Orbiters Photoshoot] Missing -orbitersPhotoshootEndpoint argument.");
                EditorApplication.Exit(2);
                return;
            }
            string sid = CommandLineArg("-orbitersPhotoshootSession") ?? "";
            parentPid = int.TryParse(CommandLineArg("-orbitersPhotoshootParent"), out int pid) ? pid : 0;
            if (parentPid > 0 && !ProcessAlive(parentPid))
            {
                Debug.Log("[Orbiters Photoshoot] The app that asked for this worker is gone; quitting.");
                EditorApplication.Exit(0);
                return;
            }
            if (!StartServer(ep, sid, isBatch: true))
            {
                EditorApplication.Exit(3);
            }
        }

        // ---- Lifecycle ------------------------------------------------------------------------------------------

        private static void PollAttach()
        {
            if (server != null || EditorApplication.isPlayingOrWillChangePlaymode) return;
            double now = EditorApplication.timeSinceStartup;
            if (now < nextAttachPoll) return;
            nextAttachPoll = now + AttachPollInterval;

            string attachPath = Path.Combine(ProjectRoot, AttachRelativePath);
            if (!File.Exists(attachPath)) return;

            var req = LiveLinkEndpointFile.Read<PhotoshootRemoteProtocol.AttachRequest>(attachPath);
            LiveLinkEndpointFile.Delete(attachPath);
            if (req == null || string.IsNullOrWhiteSpace(req.endpointFile)) return;
            if (!IsAllowedEndpointPath(req.endpointFile))
            {
                Debug.LogWarning("[Orbiters Photoshoot] Ignored attach request with disallowed endpoint path: " + req.endpointFile);
                return;
            }
            if (!string.IsNullOrWhiteSpace(req.createdUtc) &&
                DateTime.TryParse(req.createdUtc, null, System.Globalization.DateTimeStyles.RoundtripKind, out var created) &&
                (DateTime.UtcNow - created.ToUniversalTime()).TotalSeconds > 60)
            {
                return;
            }
            StartServer(req.endpointFile, req.sessionId ?? "", isBatch: false);
        }

        private static bool StartServer(string endpointPath, string sid, bool isBatch)
        {
            Stop();
            batchMode = isBatch;
            endpointFile = endpointPath;
            sessionId = sid ?? "";
            token = NewToken();
            startedAt = EditorApplication.timeSinceStartup;
            disconnectedAt = -1;
            everConnected = false;
            activeConnection = -1;

            try
            {
                server = new LiveLinkServer(
                    PhotoshootRemoteProtocol.Format,
                    token,
                    port: 0,
                    singleClient: true,
                    accept: PhotoshootRemoteProtocol.DecodeInbound,
                    collapseKey: frame => frame.Type == (byte)PhotoshootRemoteProtocol.FrameType.Render ? "render" : null,
                    closingType: (byte)PhotoshootRemoteProtocol.FrameType.Bye,
                    threadName: "Orbiters Photoshoot remote");
            }
            catch (Exception ex)
            {
                Debug.LogError("[Orbiters Photoshoot] Failed to start listener: " + ex.Message);
                return false;
            }

            server.Received += OnFrame;
            // An editor behind N4N0's window turns its loop about ten times a second: woken, it answers at once.
            server.Arrived += WakeEditor;
            server.ConnectionChanged += OnConnection;
            EditorApplication.update += Tick;
            EditorApplication.quitting += Stop;

            var info = new PhotoshootRemoteProtocol.EndpointInfo
            {
                protocol = PhotoshootRemoteProtocol.Version,
                pid = Process.GetCurrentProcess().Id,
                port = server.Port,
                token = token,
                mode = isBatch ? "batch" : "attached",
                sessionId = sessionId,
                projectPath = ProjectRoot,
                unityVersion = Application.unityVersion,
            };
            LiveLinkEndpointFile.Write(endpointFile, info);
            Debug.Log($"[Orbiters Photoshoot] Listening on 127.0.0.1:{server.Port} ({info.mode}).");
            return true;
        }

        private static void Stop()
        {
            EditorApplication.update -= Tick;
            swatchQueue.Clear();
            settleRemaining = 0;

            if (state != null)
            {
                state.Dispose();
                state = null;
            }
            avatarRoot = null;
            myAvatarComponent = null;
            currentBlueprintId = "";
            setupPath = null;
            openedSetup = null;

            if (openedAdditiveScene.HasValue)
            {
                var sc = openedAdditiveScene.Value;
                openedAdditiveScene = null;
                if (sc.IsValid() && sc.isLoaded)
                {
                    try { EditorSceneManager.CloseScene(sc, true); }
                    catch (Exception) { }
                }
            }

            if (server != null)
            {
                server.Received -= OnFrame;
                server.Arrived -= WakeEditor;
                server.ConnectionChanged -= OnConnection;
                server.Dispose();
                server = null;
            }

            if (!string.IsNullOrEmpty(endpointFile))
            {
                LiveLinkEndpointFile.Delete(endpointFile);
                endpointFile = null;
            }
            activeConnection = -1;
        }

        // Unity's own way to turn its loop now, from any thread (internal, so found by name; without it, the loop's pace as before).
        private static readonly Action SignalTick = FindSignalTick();

        private static Action FindSignalTick()
        {
            var method = typeof(EditorApplication).GetMethod("SignalTick",
                System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic, null, Type.EmptyTypes, null);
            return method == null || method.ReturnType != typeof(void) ? null : (Action)Delegate.CreateDelegate(typeof(Action), method, throwOnBindFailure: false);
        }

        private static void WakeEditor() => SignalTick?.Invoke();

        private static void Tick()
        {
            if (server == null) return;
            double now = EditorApplication.timeSinceStartup;

            if (batchMode && parentPid > 0 && now >= nextParentCheck)
            {
                nextParentCheck = now + 1.0;
                if (!ProcessAlive(parentPid))
                {
                    Debug.Log("[Orbiters Photoshoot] The app that asked for this worker is gone; ending the session.");
                    ShutdownSession(exitBatch: true);
                    return;
                }
            }

            if (!everConnected)
            {
                double limit = batchMode ? BatchConnectTimeout : 30.0;
                if (now - startedAt > limit)
                {
                    Debug.Log("[Orbiters Photoshoot] Timed out waiting for client connection.");
                    ShutdownSession(exitBatch: batchMode);
                    return;
                }
            }
            else if (activeConnection < 0 && disconnectedAt >= 0 && now - disconnectedAt > DisconnectTimeout)
            {
                Debug.Log("[Orbiters Photoshoot] Client disconnected; ending photoshoot session.");
                ShutdownSession(exitBatch: batchMode);
                return;
            }

            // Settle pass after pose / blendshape updates.
            if (settleRemaining > 0 && activeConnection >= 0 && state != null && avatarRoot != null)
            {
                settleRemaining--;
                EditorApplication.QueuePlayerLoopUpdate();
                RenderAndSendFrame(activeConnection, settleSeq, settleWidth, settleHeight, settleInteractive, refit: false, forceBlendshapes: false, fromSettle: true, raw: settleRaw);
            }

            // What is left to do does not wait for the slow loop either.
            if (settleRemaining > 0 || swatchQueue.Count > 0) WakeEditor();

            // Stream swatch thumbnails gently (2 per tick) so interactive previews stay responsive.
            int sentSwatches = 0;
            while (sentSwatches < 2 && swatchQueue.Count > 0 && activeConnection >= 0 && state != null && avatarRoot != null)
            {
                var task = swatchQueue.Dequeue();
                SendSwatch(activeConnection, task);
                sentSwatches++;
            }
        }

        private static void ShutdownSession(bool exitBatch)
        {
            bool shouldExit = exitBatch && Application.isBatchMode;
            Stop();
            if (shouldExit)
            {
                EditorApplication.Exit(0);
            }
        }

        private static void OnConnection(int connection, bool connected)
        {
            if (connected)
            {
                everConnected = true;
                activeConnection = connection;
                disconnectedAt = -1;
            }
            else if (activeConnection == connection)
            {
                activeConnection = -1;
                disconnectedAt = EditorApplication.timeSinceStartup;
                swatchQueue.Clear();
                settleRemaining = 0;
            }
        }

        // ---- Command dispatch -----------------------------------------------------------------------------------

        private static void OnFrame(LiveLinkFrame frame)
        {
            int conn = frame.Connection;
            try
            {
                switch ((PhotoshootRemoteProtocol.FrameType)frame.Type)
                {
                    case PhotoshootRemoteProtocol.FrameType.Hello:
                        SendJson(conn, PhotoshootRemoteProtocol.FrameType.Welcome, new PhotoshootRemoteProtocol.WelcomePayload
                        {
                            protocol = PhotoshootRemoteProtocol.Version,
                            mode = batchMode ? "batch" : "attached",
                            unityVersion = Application.unityVersion,
                            projectPath = ProjectRoot,
                        });
                        break;

                    case PhotoshootRemoteProtocol.FrameType.OpenAvatar:
                        HandleOpenAvatar(conn, (PhotoshootRemoteProtocol.OpenAvatarPayload)frame.Decoded);
                        break;

                    case PhotoshootRemoteProtocol.FrameType.Render:
                        HandleRender(conn, (PhotoshootRemoteProtocol.RenderPayload)frame.Decoded);
                        break;

                    case PhotoshootRemoteProtocol.FrameType.ApplyPreset:
                        HandleApplyPreset(conn, (PhotoshootRemoteProtocol.ApplyPresetPayload)frame.Decoded);
                        break;

                    case PhotoshootRemoteProtocol.FrameType.BeginTurn:
                        HandleBeginTurn(conn, (PhotoshootRemoteProtocol.SeqPayload)frame.Decoded);
                        break;

                    case PhotoshootRemoteProtocol.FrameType.ResetFraming:
                        HandleResetFraming(conn, (PhotoshootRemoteProtocol.ResetFramingPayload)frame.Decoded);
                        break;

                    case PhotoshootRemoteProtocol.FrameType.AddPose:
                        HandleAddPose(conn, (PhotoshootRemoteProtocol.PathPayload)frame.Decoded);
                        break;

                    case PhotoshootRemoteProtocol.FrameType.RemovePose:
                        HandleRemovePose(conn, (PhotoshootRemoteProtocol.AssetPathPayload)frame.Decoded);
                        break;

                    case PhotoshootRemoteProtocol.FrameType.AddBackground:
                        HandleAddBackground(conn, (PhotoshootRemoteProtocol.PathPayload)frame.Decoded);
                        break;

                    case PhotoshootRemoteProtocol.FrameType.RemoveBackground:
                        HandleRemoveBackground(conn, (PhotoshootRemoteProtocol.AssetPathPayload)frame.Decoded);
                        break;

                    case PhotoshootRemoteProtocol.FrameType.Capture:
                        HandleCapture(conn, (PhotoshootRemoteProtocol.CapturePayload)frame.Decoded);
                        break;

                    case PhotoshootRemoteProtocol.FrameType.KeepArrangement:
                        HandleKeepArrangement(conn, (PhotoshootRemoteProtocol.KeepArrangementPayload)frame.Decoded);
                        break;

                    case PhotoshootRemoteProtocol.FrameType.Ping:
                        SendJson(conn, PhotoshootRemoteProtocol.FrameType.Pong, new PhotoshootRemoteProtocol.SeqPayload());
                        break;

                    case PhotoshootRemoteProtocol.FrameType.Bye:
                        var bye = (PhotoshootRemoteProtocol.ByePayload)frame.Decoded;
                        ShutdownSession(exitBatch: batchMode || bye.shutdown);
                        break;
                }
            }
            catch (Exception ex)
            {
                SendError(conn, 0, "internal", ex.Message);
            }
        }

        private static void HandleOpenAvatar(int conn, PhotoshootRemoteProtocol.OpenAvatarPayload req)
        {
            swatchQueue.Clear();
            cachedSwatches = PhotoshootRemoteRendering.Cached(req.cachedSwatches);
            settleRemaining = 0;
            state?.Dispose();
            state = new PhotoshootState();
            avatarRoot = null;
            myAvatarComponent = null;
            currentBlueprintId = (req.blueprintId ?? "").Trim();

            var found = LocateAvatar(currentBlueprintId, req.scene, req.path, req.name, out string locateError);
            if (found == null)
            {
                SendError(conn, 0, "avatar_not_found", locateError ?? "The avatar could not be found in this project.");
                return;
            }

            avatarRoot = found;
            myAvatarComponent = FindMyAvatarComponent(avatarRoot);
            if (string.IsNullOrEmpty(currentBlueprintId) && FindBlueprintId != null)
            {
                currentBlueprintId = FindBlueprintId(avatarRoot) ?? "";
            }

            bool hasAnimator = avatarRoot.GetComponentInChildren<Animator>(true) != null;
            LoadFonts();
            state.EnsureCatalog(avatarRoot);
            string missing = LoadArrangement();

            SendCatalog(conn, hasAnimator, missing);
            // Render the initial settled preview immediately so the modal shows the avatar right away.
            RenderAndSendFrame(conn, 0, 512, 384, interactive: false, refit: false, forceBlendshapes: true, fromSettle: false);
            QueueAllSwatches();
        }

        private static void HandleRender(int conn, PhotoshootRemoteProtocol.RenderPayload req)
        {
            if (state == null || avatarRoot == null)
            {
                SendError(conn, req.seq, "no_avatar", "No avatar is open in the photoshoot session.");
                return;
            }
            bool poseChanged = false;
            bool blendshapesChanged = false;
            if (req.state != null)
            {
                int prevPose = state.BodyPoseIndex;
                var prevShapes = new HashSet<string>(state.SelectedFaceBlendshapes, StringComparer.OrdinalIgnoreCase);
                req.state.ApplyTo(state, avatarRoot);
                poseChanged = prevPose != state.BodyPoseIndex;
                blendshapesChanged = !prevShapes.SetEquals(state.SelectedFaceBlendshapes);
            }
            int w = Mathf.Clamp(req.width, 64, 1920);
            int h = Mathf.Clamp(req.height, 64, 1080);
            RenderAndSendFrame(conn, req.seq, w, h, req.interactive, req.refit || poseChanged || blendshapesChanged, req.forceBlendshapes || blendshapesChanged, fromSettle: false, raw: PhotoshootRemoteProtocol.Raw(req.pixels));
        }

        private static void HandleApplyPreset(int conn, PhotoshootRemoteProtocol.ApplyPresetPayload req)
        {
            if (state == null || avatarRoot == null)
            {
                SendError(conn, req.seq, "no_avatar", "No avatar is open.");
                return;
            }
            if (!Enum.TryParse(req.preset, true, out PhotoshootService.FramingPreset preset))
            {
                SendError(conn, req.seq, "bad_preset", "Unknown framing preset: " + req.preset);
                return;
            }
            int w = Mathf.Clamp(req.width, 64, 1920);
            int h = Mathf.Clamp(req.height, 64, 1080);
            PhotoshootRemoteRendering.ApplyPreset(state, avatarRoot, preset, w, h);
            RenderAndSendFrame(conn, req.seq, w, h, interactive: false, refit: false, forceBlendshapes: false, fromSettle: false, raw: PhotoshootRemoteProtocol.Raw(req.pixels));
        }

        private static void HandleBeginTurn(int conn, PhotoshootRemoteProtocol.SeqPayload req)
        {
            if (state == null || avatarRoot == null) return;
            state.BeginTurn();
            var perFrame = state.PlacementPerFrame(PhotoshootService.ShotKind.Thumbnail, new Vector2Int(512, 384));
            SendJson(conn, PhotoshootRemoteProtocol.FrameType.StateUpdated, new PhotoshootRemoteProtocol.StateUpdatedPayload
            {
                seq = req.seq,
                state = PhotoshootRemoteProtocol.StateDto.From(state),
                placementPerFrame = new[] { perFrame.x, perFrame.y },
            });
        }

        private static void HandleResetFraming(int conn, PhotoshootRemoteProtocol.ResetFramingPayload req)
        {
            if (state == null || avatarRoot == null) return;
            PhotoshootRemoteRendering.ResetFraming(state);
            int w = Mathf.Clamp(req.width, 64, 1920);
            int h = Mathf.Clamp(req.height, 64, 1080);
            RenderAndSendFrame(conn, req.seq, w, h, interactive: false, refit: false, forceBlendshapes: false, fromSettle: false, raw: PhotoshootRemoteProtocol.Raw(req.pixels));
        }

        private static void HandleAddPose(int conn, PhotoshootRemoteProtocol.PathPayload req)
        {
            if (state == null || avatarRoot == null || string.IsNullOrWhiteSpace(req.path)) return;
            try
            {
                var clips = PhotoshootPoseImport.ClipsIn(req.path);
                string last = null;
                foreach (var clip in clips) last = PhotoshootPoseImport.Add(clip);
                if (last != null)
                {
                    state.ReloadPoses(last);
                    SendCatalog(conn, avatarRoot.GetComponentInChildren<Animator>(true) != null, null);
                    RenderAndSendFrame(conn, 0, 512, 384, interactive: false, refit: true, forceBlendshapes: false, fromSettle: false);
                    QueueAllSwatches();
                }
                else
                {
                    SendError(conn, 0, "add_pose", "No pose animation clip was found in that file.");
                }
            }
            catch (Exception ex)
            {
                SendError(conn, 0, "add_pose", ex.Message);
            }
        }

        private static void HandleRemovePose(int conn, PhotoshootRemoteProtocol.AssetPathPayload req)
        {
            if (state == null || avatarRoot == null || string.IsNullOrWhiteSpace(req.assetPath)) return;
            try
            {
                PhotoshootPoses.Remove(req.assetPath);
                state.ReloadPoses();
                SendCatalog(conn, avatarRoot.GetComponentInChildren<Animator>(true) != null, null);
                RenderAndSendFrame(conn, 0, 512, 384, interactive: false, refit: true, forceBlendshapes: false, fromSettle: false);
                QueueAllSwatches();
            }
            catch (Exception ex)
            {
                SendError(conn, 0, "remove_pose", ex.Message);
            }
        }

        private static void HandleAddBackground(int conn, PhotoshootRemoteProtocol.PathPayload req)
        {
            if (state == null || avatarRoot == null || string.IsNullOrWhiteSpace(req.path)) return;
            try
            {
                string added = PhotoshootBackgrounds.Add(Path.GetFullPath(req.path));
                state.ReloadBackgrounds(added);
                SendCatalog(conn, avatarRoot.GetComponentInChildren<Animator>(true) != null, null);
                RenderAndSendFrame(conn, 0, 512, 384, interactive: false, refit: false, forceBlendshapes: false, fromSettle: false);
                QueueAllSwatches();
            }
            catch (Exception ex)
            {
                SendError(conn, 0, "add_background", ex.Message);
            }
        }

        private static void HandleRemoveBackground(int conn, PhotoshootRemoteProtocol.AssetPathPayload req)
        {
            if (state == null || avatarRoot == null || string.IsNullOrWhiteSpace(req.assetPath)) return;
            try
            {
                PhotoshootBackgrounds.Remove(req.assetPath);
                state.ReloadBackgrounds();
                SendCatalog(conn, avatarRoot.GetComponentInChildren<Animator>(true) != null, null);
                RenderAndSendFrame(conn, 0, 512, 384, interactive: false, refit: false, forceBlendshapes: false, fromSettle: false);
                QueueAllSwatches();
            }
            catch (Exception ex)
            {
                SendError(conn, 0, "remove_background", ex.Message);
            }
        }

        private static void HandleCapture(int conn, PhotoshootRemoteProtocol.CapturePayload req)
        {
            if (state == null || avatarRoot == null)
            {
                SendError(conn, req.seq, "no_avatar", "No avatar is open.");
                return;
            }
            if (req.state != null) req.state.ApplyTo(state, avatarRoot);
            bool isRefSheet = string.Equals(req.kind, "refSheet", StringComparison.OrdinalIgnoreCase);

            Texture2D captured = null;
            try
            {
                captured = isRefSheet
                    ? state.CaptureRefSheet(avatarRoot)
                    : state.Capture(avatarRoot, PhotoshootService.ShotKind.Thumbnail, ThumbnailCaptureSize, withShotEffect: true, text: state.Text);

                byte[] png = captured.EncodeToPNG();
                string localFullPath = null;
                bool kept = false;
                string warning = null;

                if (req.saveToProject)
                {
                    try
                    {
                        var savedTex = SaveTextureToProject(captured, isRefSheet ? "ref sheet" : "thumbnail", out localFullPath);
                        if (!isRefSheet && !batchMode && myAvatarComponent != null && savedTex != null)
                        {
                            AssignMyAvatarThumbnail(myAvatarComponent, savedTex);
                        }
                    }
                    catch (Exception ex)
                    {
                        warning = "Could not save a local copy in the project: " + ex.Message;
                    }
                }

                if (req.keepArrangement)
                {
                    kept = KeepArrangement(isRefSheet, out string keepWarn);
                    if (!kept && keepWarn != null)
                    {
                        warning = warning == null ? keepWarn : warning + " " + keepWarn;
                    }
                }

                var meta = new PhotoshootRemoteProtocol.CapturedMetaPayload
                {
                    seq = req.seq,
                    kind = isRefSheet ? "refSheet" : "thumbnail",
                    width = captured.width,
                    height = captured.height,
                    localPath = localFullPath,
                    arrangementSaved = kept,
                    warning = warning,
                };
                server?.Send(conn, (byte)PhotoshootRemoteProtocol.FrameType.Captured, PhotoshootRemoteProtocol.EncodeBinary(meta, png));
            }
            finally
            {
                if (captured != null) UnityEngine.Object.DestroyImmediate(captured);
            }
        }

        private static void HandleKeepArrangement(int conn, PhotoshootRemoteProtocol.KeepArrangementPayload req)
        {
            if (state == null || avatarRoot == null) return;
            if (req.state != null) req.state.ApplyTo(state, avatarRoot);
            KeepArrangement(refSheetOnly: false, out _);
            var perFrame = state.PlacementPerFrame(PhotoshootService.ShotKind.Thumbnail, new Vector2Int(512, 384));
            SendJson(conn, PhotoshootRemoteProtocol.FrameType.StateUpdated, new PhotoshootRemoteProtocol.StateUpdatedPayload
            {
                seq = req.seq,
                state = PhotoshootRemoteProtocol.StateDto.From(state),
                placementPerFrame = new[] { perFrame.x, perFrame.y },
            });
        }

        // ---- Rendering & Swatch streaming -----------------------------------------------------------------------

        private static void RenderAndSendFrame(int conn, ulong seq, int width, int height, bool interactive, bool refit, bool forceBlendshapes, bool fromSettle, bool raw = false)
        {
            if (state == null || avatarRoot == null) return;
            var frame = PhotoshootRemoteRendering.RenderFrame(state, avatarRoot, seq, width, height, interactive, refit, forceBlendshapes, raw);
            if (frame.Error != null)
            {
                SendError(conn, seq, "render_failed", frame.Error);
                return;
            }
            if (!fromSettle && (frame.Unsettled || settleRemaining > 0))
            {
                // A picture asked meanwhile takes over the size and the number of the settling ones.
                if (frame.Unsettled) settleRemaining = 2;
                settleRaw = raw;
                settleSeq = seq;
                settleWidth = width;
                settleHeight = height;
                settleInteractive = interactive;
            }
            server?.Send(conn, (byte)PhotoshootRemoteProtocol.FrameType.Frame, PhotoshootRemoteProtocol.EncodeBinary(frame.Meta, frame.Image));
        }

        private static void QueueAllSwatches()
        {
            swatchQueue.Clear();
            foreach (var task in PhotoshootRemoteRendering.AllSwatches(state, cachedSwatches)) swatchQueue.Enqueue(task);
        }

        private static void SendSwatch(int conn, PhotoshootRemoteRendering.SwatchTask task)
        {
            byte[] png = PhotoshootRemoteRendering.RenderSwatch(state, avatarRoot, task, out var meta);
            if (png == null) return;
            server?.Send(conn, (byte)PhotoshootRemoteProtocol.FrameType.Swatch, PhotoshootRemoteProtocol.EncodeBinary(meta, png));
        }

        private static void SendCatalog(int conn, bool hasAnimator, string missingArrangement) =>
            SendJson(conn, PhotoshootRemoteProtocol.FrameType.Catalog,
                PhotoshootRemoteRendering.Catalog(state, avatarRoot, currentBlueprintId, hasAnimator, missingArrangement, textFonts));

        // ---- Scene / Avatar location ----------------------------------------------------------------------------

        private static GameObject LocateAvatar(string blueprintId, string sceneAssetPath, string hierarchyPath, string fallbackName, out string error)
        {
            error = null;
            string normalizedScene = (sceneAssetPath ?? "").Replace('\\', '/');

            if (batchMode)
            {
                if (!string.IsNullOrEmpty(normalizedScene))
                {
                    string full = Path.Combine(ProjectRoot, normalizedScene);
                    if (!File.Exists(full))
                    {
                        error = "The avatar's scene could not be found: " + normalizedScene;
                        return null;
                    }
                    EditorSceneManager.OpenScene(normalizedScene, OpenSceneMode.Single);
                }
            }
            else if (!string.IsNullOrEmpty(normalizedScene))
            {
                bool alreadyLoaded = false;
                for (int i = 0; i < SceneManager.sceneCount; i++)
                {
                    if (string.Equals(SceneManager.GetSceneAt(i).path.Replace('\\', '/'), normalizedScene, StringComparison.OrdinalIgnoreCase))
                    {
                        alreadyLoaded = true;
                        break;
                    }
                }
                if (!alreadyLoaded && File.Exists(Path.Combine(ProjectRoot, normalizedScene)))
                {
                    openedAdditiveScene = EditorSceneManager.OpenScene(normalizedScene, OpenSceneMode.Additive);
                }
            }

            var candidates = new List<GameObject>();
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                var sc = SceneManager.GetSceneAt(i);
                if (!sc.isLoaded) continue;
                foreach (var root in sc.GetRootGameObjects())
                {
                    CollectTransforms(root.transform, candidates);
                }
            }

            // Every object that is the avatar by its VRChat blueprint ID, its hierarchy path or (with an Animator) its name,
            // ranked together: a copy for another platform (a "Quest" variant) carries the same blueprint ID, and the SDK
            // clears an ID its signed-in account does not own when a scene opens, so the ID alone can name the wrong copy.
            bool hasId = !string.IsNullOrEmpty(blueprintId) && FindBlueprintId != null;
            Func<GameObject, bool> idMatch = go => hasId && string.Equals(FindBlueprintId(go), blueprintId, StringComparison.Ordinal);
            var matches = candidates.Where(go =>
                idMatch(go) ||
                (!string.IsNullOrEmpty(hierarchyPath) && string.Equals(HierarchyPath(go.transform), hierarchyPath, StringComparison.Ordinal)) ||
                (!string.IsNullOrEmpty(fallbackName) && string.Equals(go.name, fallbackName, StringComparison.OrdinalIgnoreCase) && go.GetComponentInChildren<Animator>(true) != null)).ToList();
            if (matches.Count > 0)
            {
                return PickBest(matches, normalizedScene, hierarchyPath, fallbackName, idMatch);
            }

            error = "Could not find this avatar in " + (string.IsNullOrEmpty(normalizedScene) ? "the loaded scenes" : normalizedScene) + ".";
            return null;
        }

        /// <summary>The avatar N4N0 means among <paramref name="matches"/>: in its scene, at the path N4N0 read from that scene,
        /// then by blueprint ID, then by name, then the one that is shown.</summary>
        internal static GameObject PickBest(List<GameObject> matches, string scene, string path, string name, Func<GameObject, bool> idMatch)
        {
            return matches
                .OrderByDescending(go => !string.IsNullOrEmpty(scene) && string.Equals(go.scene.path.Replace('\\', '/'), scene, StringComparison.OrdinalIgnoreCase))
                .ThenByDescending(go => !string.IsNullOrEmpty(path) && string.Equals(HierarchyPath(go.transform), path, StringComparison.Ordinal))
                .ThenByDescending(go => idMatch != null && idMatch(go))
                .ThenByDescending(go => !string.IsNullOrEmpty(name) && string.Equals(go.name, name, StringComparison.Ordinal))
                .ThenByDescending(go => go.activeInHierarchy)
                .First();
        }

        private static void CollectTransforms(Transform t, List<GameObject> output)
        {
            output.Add(t.gameObject);
            for (int i = 0; i < t.childCount; i++) CollectTransforms(t.GetChild(i), output);
        }

        private static string HierarchyPath(Transform t)
        {
            var parts = new List<string>();
            for (var cur = t; cur != null; cur = cur.parent) parts.Add(cur.name);
            parts.Reverse();
            return string.Join("/", parts);
        }

        private static Component FindMyAvatarComponent(GameObject go)
        {
            if (go == null) return null;
            foreach (var c in go.GetComponents<Component>())
            {
                if (c != null && string.Equals(c.GetType().FullName, "Orbiters.MyAvatar.MyAvatar", StringComparison.Ordinal)) return c;
            }
            return null;
        }

        // ---- Arrangement & Local Project Storage (identical to My Avatar) ---------------------------------------

        private static string CurrentObjectId()
        {
            UnityEngine.Object target = myAvatarComponent != null ? (UnityEngine.Object)myAvatarComponent : avatarRoot;
            if (target == null) return "";
            var id = GlobalObjectId.GetGlobalObjectIdSlow(target);
            return id.identifierType == 0 || id.assetGUID.Empty() || id.targetObjectId == 0 ? "" : id.ToString();
        }

        private static string ThumbnailFolder()
        {
            if (!string.IsNullOrEmpty(setupPath))
            {
                return Path.GetDirectoryName(setupPath).Replace('\\', '/');
            }
            UnityEngine.Object target = myAvatarComponent != null ? (UnityEngine.Object)myAvatarComponent : avatarRoot;
            string id = GlobalObjectId.GetGlobalObjectIdSlow(target).ToString();
            string hash = BitConverter.ToString(MD5.Create().ComputeHash(Encoding.UTF8.GetBytes(id))).Replace("-", "").Substring(0, 6).ToLowerInvariant();
            return SetupRoot + "/" + SafeName(avatarRoot.name) + " " + hash;
        }

        private static string LoadArrangement()
        {
            string objId = CurrentObjectId();
            setupPath = PhotoshootSetupStore.Find(SetupRoot, currentBlueprintId, objId);
            var stored = PhotoshootSetupStore.Load(setupPath);
            string missing = null;
            if (stored != null) missing = stored.ApplyTo(state, avatarRoot, PhotoshootSetupStore.CopiesFolder(setupPath));
            else { state.Reset(false); state.Text = new PhotoshootText(); state.EnsureCatalog(avatarRoot); }
            openedSetup = PhotoshootSetup.From(state, avatarRoot);
            return missing;
        }

        private static bool KeepArrangement(bool refSheetOnly, out string warning)
        {
            warning = null;
            try
            {
                var toStore = PhotoshootRemoteRendering.SetupToKeep(state, avatarRoot, refSheetOnly,
                    refSheetOnly ? PhotoshootSetupStore.Load(setupPath) : null, openedSetup);
                toStore.subject = avatarRoot.name;
                toStore.blueprintId = currentBlueprintId;
                toStore.objectId = CurrentObjectId();
                string path = setupPath ?? ThumbnailFolder() + "/" + PhotoshootSetupStore.FileName;
                PhotoshootSetupStore.Save(path, toStore);
                setupPath = path;
                openedSetup = toStore;
                return true;
            }
            catch (Exception ex)
            {
                warning = "The photoshoot arrangement could not be saved: " + ex.Message;
                return false;
            }
        }

        private static Texture2D SaveTextureToProject(Texture2D image, string kind, out string fullPath)
        {
            string folder = ThumbnailFolder();
            EnsureAssetFolder(folder);
            string assetPath = AssetDatabase.GenerateUniqueAssetPath(folder + "/" + SafeName(avatarRoot.name) + " " + kind + ".png");
            fullPath = Path.GetFullPath(Path.Combine(ProjectRoot, assetPath));
            Directory.CreateDirectory(Path.GetDirectoryName(fullPath));
            File.WriteAllBytes(fullPath, image.EncodeToPNG());
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
            if (AssetImporter.GetAtPath(assetPath) is TextureImporter importer && (importer.mipmapEnabled || importer.npotScale != TextureImporterNPOTScale.None))
            {
                importer.mipmapEnabled = false;
                importer.npotScale = TextureImporterNPOTScale.None;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
        }

        private static void AssignMyAvatarThumbnail(Component comp, Texture2D texture)
        {
            try
            {
                var so = new SerializedObject(comp);
                var prop = so.FindProperty("thumbnail");
                if (prop != null && prop.propertyType == SerializedPropertyType.ObjectReference)
                {
                    Undo.RecordObject(comp, "My Avatar: thumbnail");
                    prop.objectReferenceValue = texture;
                    so.ApplyModifiedProperties();
                    EditorUtility.SetDirty(comp);
                }
            }
            catch (Exception) { }
        }

        private static void EnsureAssetFolder(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder)) return;
            string parent = Path.GetDirectoryName(folder).Replace('\\', '/');
            EnsureAssetFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
        }

        private static void LoadFonts()
        {
            textFonts.Clear();
            textFonts.Add("");
            if (AssetDatabase.IsValidFolder(MyAvatarFontFolder))
            {
                foreach (string guid in AssetDatabase.FindAssets("t:Font", new[] { MyAvatarFontFolder }))
                {
                    string path = AssetDatabase.GUIDToAssetPath(guid);
                    if (!string.IsNullOrEmpty(path)) textFonts.Add(path);
                }
                textFonts.Sort(1, textFonts.Count - 1, StringComparer.OrdinalIgnoreCase);
            }
        }

        // ---- Utilities ------------------------------------------------------------------------------------------

        private static void SendJson(int conn, PhotoshootRemoteProtocol.FrameType type, object payload) =>
            server?.Send(conn, (byte)type, LiveLinkJson.Encode(payload));

        private static void SendError(int conn, ulong seq, string code, string message) =>
            SendJson(conn, PhotoshootRemoteProtocol.FrameType.Error, new PhotoshootRemoteProtocol.ErrorPayload { seq = seq, code = code, message = message ?? "" });

        private static string ProjectRoot => Path.GetDirectoryName(Application.dataPath);

        private static string SafeName(string name) =>
            string.Concat((name ?? "Avatar").Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c)).Trim();

        private static string CommandLineArg(string flag)
        {
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (string.Equals(args[i], flag, StringComparison.OrdinalIgnoreCase)) return args[i + 1];
            }
            return null;
        }

        private static bool ProcessAlive(int pid)
        {
            try
            {
                using (var p = Process.GetProcessById(pid)) return !p.HasExited;
            }
            catch (ArgumentException) { return false; }
            catch (InvalidOperationException) { return false; }
            catch (Exception) { return true; } // Not allowed to look at it: it exists.
        }

        private static string NewToken()
        {
            var bytes = new byte[24];
            using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(bytes);
            return Convert.ToBase64String(bytes).Replace('+', '-').Replace('/', '_').TrimEnd('=');
        }

        private static bool IsAllowedEndpointPath(string path)
        {
            try
            {
                if (!path.EndsWith(".json", StringComparison.OrdinalIgnoreCase)) return false;
                string full = Path.GetFullPath(path).Replace('\\', '/');
                string appData = Application.platform == RuntimePlatform.OSXEditor
                    ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Library", "Application Support", "Orbiters")
                    : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Orbiters");
                var roots = new[]
                {
                    Path.Combine(ProjectRoot, "UserSettings", "Orbiters", "Photoshoot"),
                    Path.Combine(appData, "Photoshoot"),
                    Path.GetTempPath(),
                };
                var cmp = Application.platform == RuntimePlatform.LinuxEditor ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
                return roots.Any(r =>
                {
                    string nr = Path.GetFullPath(r).Replace('\\', '/').TrimEnd('/') + "/";
                    return full.StartsWith(nr, cmp);
                });
            }
            catch (Exception)
            {
                return false;
            }
        }
    }
}
