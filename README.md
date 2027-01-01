# Orbiters Toolkit

## 0.5.46 — 2027-01-01

- **Packages install again from Orbiters' own windows** (face tracking, an item's requirements). Since 0.5.44 every such install stopped with
  "SetLogCallbackDefined can only be called from the main thread".

## 0.5.45 — 2026-12-31

- **Japanese bone names are recognised** ("左腕", "上半身2", "右親指０", as MikuMikuDance models and some clothing name them): fitting,
  mirroring and attaching find the body's bones and their sides on such armatures.
- A set-up asked for by Orbiters - N4N0 stays with its avatar when the scene is saved under another name, and says "done" only when the
  avatar has the item.
- The files a package would replace are found more exactly, and none can be edited between that check and its import.

## 0.5.44 — 2026-12-31

- **A package that could not be installed now says why.** The note only said that VPM could not install it; it now adds VPM's own reason
  (a file another program holds, an incomplete download, no space).
- Files kept beside a project are saved even where another program refuses the replacement: it is tried again, then the old file is
  moved aside and only deleted once the new one is in place.

## 0.5.43 — 2026-12-30

- **Error reports wait for your answer.** A tool's card about them used to count once it had been in view; now nothing is sent until
  you press "Got it" or use the tool's switch. Until then reports stay in Unity's memory, and "Turn off" drops them.
- **New mesh files are saved as binary**, also in projects that save assets as text: they save several times faster and are smaller. Where
  the project's Git rules would damage a binary file, they stay text. Meshes you already have keep their format.
- Reducing a mesh, saving it again after a small edit, making thumbnails and reading large files for a check are faster.
- **Mixer, ReFit and My Avatar keep working where Burst fails.** On a computer whose Burst cannot compile a mesh loop, hovering a
  mesh in Mixer only gave errors; the same code now runs without Burst, more slowly. `BurstEntries` does it for any set of compiled
  loops, and reports say which Burst is installed.
- Get Help no longer lists an avatar's files again each time an unrelated file is imported.

## 0.5.42 — 2026-12-29

- **The hand player's 24 designs are lighter: a quarter fewer triangles (120,587 → 90,412) and 15% less to download, and they look the
  same.** Only faces hidden inside a design, and empty ones, are gone. An avatar that has designs already keeps its models
  until its choice changes: apply another design on N4N0's card, then yours again, and upload it.

## 0.5.41 — 2026-12-29

- **Updating the VRChat SDK no longer leaves a project with script errors because of an old VRCFury.** VRCFury before 1.1435 does not
  compile with VRChat SDK 3.10.6 and later, and says so nowhere. A plan that updates the SDK now updates VRCFury with it, as a step
  you see before anything changes.

## 0.5.40 — 2026-12-29

- Issue reports: an error of Unity's own made inside a tool's call says its kind (a shader error with its line and graphics API, a
  file it could not reach, an import), still never Unity's words. One about a shader made by someone else is no report: importing
  any shader makes Unity repeat the errors of those already broken in the project.
- A prop's shader already in the project with the same text is kept, not imported again.
- N4N0's text shader asks for Direct3D 11 alone: a project set to Android no longer logs errors for it (from the next N4N0).

## 0.5.39 — 2026-12-28

- **Renaming or moving an animated bone no longer freezes Unity for half a second.** What other avatars share is read ahead, a few
  milliseconds per frame.
- **Checking a mesh for surfaces seen from behind takes milliseconds.** A mesh made of many cards (a fur tail) took ten seconds and
  more the first time; it is measured in the background now.
- Pictures of models and hierarchies are made twice as fast, and searching an avatar for textures used twice reads far fewer files.
- A project without its Library/TempArtifacts folder no longer opens on Unity's "Opening file failed" message.
- For tools: `VrcFury.TooOld` says when the installed VRCFury can't be run by a hidden build (`HiddenAvatarBuild.Blockers`
  gives it).
- For tools: `ShownContent.FillInSteps` builds a long page over several frames, `MaterialSides.Measure` and
  `VpmDependencies.PrepareAsync` read in the background.

## 0.5.38 — 2026-12-28

- **The hand player has 24 designs.** A new N4N0 comes with Dune Light. One placed before keeps its plain frame until you choose a
  design on its card in My Avatar and upload again. Only the chosen designs are in the upload, 17 to 81 KB of download each.
- With two designs or more, **Change design** (Action Menu, N4N0) shows the next one, for everyone and kept between sessions. It takes
  1 synced bit for 2 designs, up to 5 for all 24; none with a single design.
- **Adding N4N0 to an avatar the project has several times asks which ones.** All are listed and selected; deselect those you don't
  want. Nothing is added before you press the button.
- A photoshoot background or pose that is a read-only file no longer stops the arrangement from being kept.

## 0.5.37 — 2026-12-27

- For tools: `ShownContent.WhenShown` builds an Inspector's content the first time it is on screen. Unity builds every
  Inspector tab at each selection, those hidden behind another tab included.
- What a bone's name says (its side, its plain form) is read once and remembered: every tool that looks an avatar's bones over
  answers sooner.

## 0.5.36 — 2026-12-27

- When a disk cleaner removes Unity's empty working folders while a project is open, they are put back. Without them, installing or updating an accessory stopped at "Opening file failed: VirtualArtifacts/Primary/…".

## 0.5.35 — 2026-12-25

- Diagnostics: a tool can take the names only it recognises out of its own messages before they are kept or sent (`IssueReporterOptions.Clean`), for Mixer, whose messages name objects, branches and scenes. The shared masking still follows.

## 0.5.34 — 2026-12-24

- **The floating N4N0 and its menu are off unless you turn them on.** An avatar uploaded again without the option no longer has them, an avatar set up with an earlier version included. To have them: My Avatar, N4N0's card, **Floating N4N0 and its menu**, then upload the avatar again.
- What the option holds: the N4N0 that floats next to the shoulder, on PC and on phones, its speech panel, its menu on a screen in VRChat, the link card and the screen mirror. Off, an upload has no object, contact, menu entry, parameter or animator layer of them, and 11 synced bits fewer (76 with 8 text slots, 44 with 4). The hand player and its light, 3D pictures, recordings, Talk and calls need none of it. An update of N4N0 keeps the option as it was chosen. For tools: `N4N0Installer.SetDrone`, `HasDrone`; the local parameter `N4N0/Drone` is there only with the option on.
- Fixed: the hand player lit the room only while the drone was shown. The lamp and its glow hung under the floating N4N0, which Show N4N0 turns off. The light has a place of its own now (`Shown/Light`), beside the head where N4N0 floats, and **Stay there** holds the light itself.
- N4N0 is recognised on an avatar without its drone: recordings, their marks, recordings without the wearer and the hand player taking Hand screen's place no longer look for the floating N4N0's touch contact.

## 0.5.33 — 2026-12-24

- The Toolkit an open Unity has loaded is said to Orbiters - N4N0 (`UserSettings/Orbiters/toolkit.json`: version, process, start): a version installed while Unity is open is not used until its scripts load.

## 0.5.32 — 2026-12-24

- **Adding N4N0 from Orbiters - N4N0 switches Unity's tools to the right server.** When Unity's Orbiters tools use the other server (development or production), the question in Unity says so and its button is **Switch and add**; before, the request was refused after the press. A request that still meets another server is answered with `reason: "other-server"` and `unityServer` (`ProjectSetupRequests.SwitchFor`).

## 0.5.31 — 2026-12-23

- **A project with script errors is told so before N4N0 or a held prop is set up.** Unity gives no VRChat behaviours on new animator states while a project's scripts do not compile, so adding or updating N4N0 stopped halfway with an exception that said nothing. It now says to fix the errors in the Console first, before anything on the avatar or in the project changes (`ScriptErrorsException`).
- The server switch in Orbiters Settings says that Development is for development only (`OrbitersEnvironment.DevelopmentWarning`).
- The avatar's animations are listed straight from its controllers (`AvatarUsage.ClipsOf`): Unity's own list logged an error on a controller with an empty layer.
- Diagnostics: what a tool measured on the person's own models can join its trail without being a report (`IssueReporterOptions.IsOutcome`), and Info is no longer a level that sends (Warning, Error or Fatal; an earlier choice of Info counts as Warning).

## 0.5.30 — 2026-12-22

- **Depth of field is a lens now**, in the photoshoot and in N4N0's thumbnail studio: a focus (the avatar's eyes as before, what lies under a point of the picture, or a distance), a lens shape (round, hexagon, pentagon, octagon, star, or a gaussian), how much of the blur shows before the focus and behind it, and how much lights stand out (Bokeh). Its amount is the lens's aperture. What is behind the focus and what is before it are blurred apart, so a sharp avatar keeps its outline and a blurred hand spreads over what is behind it. The blur has no noise: a shiny ball out of focus was a cloud of dots. Saved with the photoshoot's setup; a setup or an N4N0 from before keeps its amount, focused on the eyes; a reference sheet always focuses on the avatar.
- Fixed: Ambient occlusion turned whole surfaces black (a plane behind the avatar, mirrored parts) when their mesh's normals point away from the side they show. It now reads which way each surface faces from its depth, takes a face the material hides as not there, casts nothing from what stands far in front, and has no grain left.
- N4N0's studio through an open editor answers at once: an editor behind another window turned about 10 times a second and each change waited for its next turn (96 ms measured in the middle back to back, 1 ms now). `LiveLinkServer.Arrived` says a message came, and the photoshoot's remote wakes the editor.
- Preview pictures can be sent as they are (`pixels: "rgba8"` in Render, ApplyPreset and ResetFraming): no PNG or JPEG to make and to read. An N4N0 that does not ask gets the encoded ones. The frame's answer says the distance in focus (`focus`, in metres), and `EffectsDto.lens` carries the lens.

## 0.5.29 — 2026-12-22

- Fixed: an upload stopped with "ShortNames failed (An attachment moved an animated object outside its nested Animator…)" when an item with an Animator of its own (a hoodie prefab with a VRCFury Armature Link) had bones moved onto the avatar's by another step, with My Avatar's optimization on Big. Its own Animator can't play those objects any more in VRChat: while that Animator is still on the uploaded avatar, the build says so in one Console line per item ("…'s own Animator animates …, which now follows the avatar's bones outside it: those animations don't play in VRChat…") and goes on; the renames reach every other controller as before.
- **Item settings can declare what an item needs at install** (each documented in Orbiters' documentation, Item settings, checked when the creator packages the item, inert for items that declare none, and only ever about the item's own objects and the avatar's bones): `heldInHand` (held in either palm along the hand, sized to it, with a desktop anchor before the eyes), `fitToBody` (contacts made for a 1.6 m avatar, placed and sized to the avatar's body), `keepOne` (contacts an upload leaves out when another one with the same settings over the same place, shown and enabled in the upload, already does the same: the first stays, `ItemKeepOneStep` before VRCFury) and, on an option, `controllers` (the controller a VRCFury Full Controller of the item plays with that option). A file's unknown or misspelt fields are named at packaging. An item's object paths never go above its root ("..").
- The avatar gun is no longer part of the Toolkit: `AvatarGunInstaller`, its beam shader, `AvatarGunReceiverStep` and their tests are gone, and the gun's builder lives with the gallery item's sources. What it needed from the Toolkit is the item settings above. N4N0 keeps its receiver for props that hit (`N4N0Installer.AddPropHitReceiver`, `PropHit`, `PropHitTag`; same contract names), fitted by the shared `HeldPropRig.FitToBody`; `HeldPropRig.Eyes`, `BodySize`, `HandFrame` and `SourceAt` are N4N0's and the items' shared measures of the avatar. An avatar gun 1.0.0 already on an avatar keeps working as it was fitted, without its card's Hand option, and its receiver is kept beside N4N0's at upload (both report the same touches). Added after this release, 1.0.0 is no longer fitted to the hand: the gun's 1.1.0, which declares its fitting in its item settings, goes with this release.
- The Toolkit compiles again with VRChat SDK 3.7.0, the oldest the Orbiters tools support: VRC constraint sources are given their offsets (3.7.0 has no optional ones; 63 places, N4N0 and the hand screen among them). Checked by compiling every shipped assembly of the Toolkit, My Avatar, MCB and Mixer against SDKs 3.7.0, 3.7.6, 3.8.1, 3.10.2, 3.10.3 and 3.10.6. The `ORBITERS_VRCSDK_3_10_3_OR_NEWER` define is gone with the gun.
- Fixed: on an avatar with a custom base installed by MCB, an upload with My Avatar's optimization on Big uploaded clothing, props and the avatar's own parts whose toggles no longer did anything ("all my clothing is gone" while Play Mode was fine). MCB's version step takes the build's own copies of the animations before VRCFury, and the build kept only those: the FX VRCFury built afterwards was never taken in, so the short names renamed every object while the FX kept the old names, and the toggled meshes merged into others kept toggles that played nowhere. `AttachmentAnimationBuild.Prepare` now takes in, each time a step asks, the controllers put on the avatar since (each animator's in a graph with the paths of then), so renames, moves and merges reach the controllers that play. An override controller a step puts over one of the build's copies keeps its own clips.

## 0.5.28 — 2026-12-21

- Two new looks in the photoshoot's Effects, after Comic halftone: **Ink bleed** turns the shot's dark parts into ink soaked into paper, ragged at the edges, with the paper's fibres showing (Bleed, Ink, Paper grain); **Pencil** shades the tones with cross-hatched strokes and draws the edges as lines (Hatching, Outlines, Darkness). Each has four ink and paper pairs: black, navy or violet ink, or light lines on dark paper. They scale with the shot, so the live preview and a 4K capture look alike, and they are saved with the photoshoot's setup and sent to N4N0's photoshoot. N4N0's photo editor draws the same looks from the same settings. Nothing of them is drawn while they are off.
- The live banner preview no longer shimmers where the panel shows it smaller (fine hatching, halftone dots); captured pictures are unchanged.
- `PhotoshootEffectSettings.Listed` gives the order the panel shows the effects in; `PhotoshootEffectSettings.DefaultAmountOf` an effect's starting amount.
- The two looks port the maths of React Bits' SVG Filter Pack (MIT + Commons Clause); its notice is in `Runtime/Photoshoot/THIRD_PARTY_NOTICES.md`.

## 0.5.27 — 2026-12-21

- Fixed: with a VRChat SDK older than 3.10.3 the Toolkit did not compile (“VRCRaycast could not be found” in AvatarGunInstaller.cs), which stopped every Orbiters tool in the project. It compiles there again.

## 0.5.26 — 2026-12-17

- New bridge for face tracking tools (`AvatarFaceTracking`): MCB replaces face tracking made for the previous body through My Avatar in one click, or opens its card when it needs the person's say, without depending on My Avatar.
- New `FaceTrackingFit`: the one check saying whether an avatar's face tracking was made for another body (how many of the shapes it moves the face lacks), shared by MCB's warning and My Avatar's card. A setup renamed to the face at upload (My Avatar's legacy template) always fits.
- `AvatarScope` says what uploads leave out (EditorOnly) in one place; the parameter budget no longer counts VRCFury components under a left-out object.
- `UndoStep.Revert` undoes a step only while it is still the last one (an Undo button beside what a tool did).
- The dependency plan shows its progress while it applies ("Downloading Pawlygon - VRC Facetracking 2.3.0…") instead of freezing.
- VRChat's viseme names (`vrc.v_aa`, `AA_V_AA`, `Viseme_aa`…) are now recognised in one shared place, used by My Avatar and MCB.
  It also handles `v_*`, `Viseme_*` and the `E`/`Eh` and `IH`/`EE` spellings, prefers the most explicit name, and always picks the same shape when two fit equally. A name is a viseme only when everything after its viseme word is one spelling: `Viseme_AA_R` or `Tail_V_U_P` are other shapes.
- New `AvatarScope`: what belongs to one avatar, leaving out another avatar placed under it.
- New `FaceTrackingSetups`: one shared answer to "what is a face tracking setup", used by My Avatar and MCB. A setup is what brings the tracked values to the avatar, not what reads them: native face tracking (on the descriptor, Pawlygon's component, a VRCFury Full Controller), or an object (VRCFury Full Controller, Modular Avatar parameters, the avatar's own expression parameters) declaring at least 3 of the values VRCFaceTracking sends (Unified Expressions or SRanipal names, binary parts included) together with a controller of its own that reads them. A template's parts under it count once, as the outermost.
- New `ModularAvatar`: reads Modular Avatar's components without referencing it: the parameters a Parameters component declares (renamed and internal ones told apart), the parameters its menus and menu items name (a submenu item's menu asset included), and whether a component only places what its object brings (Bone Proxy, Blendshape Sync, Menu Group, Install Target, Visible Head Accessory). `FaceTrackingSetups` uses it, so internal parameters (Modular Avatar renames them) never count as tracked values.
- `FaceTrackingSetups` reads OSCmooth's names (`LeftEyeXOSCm_Proxy`, `OSCm/Proxy/…`, `OSCm/Smooth/…`) and every binary part (`JawOpen64`, `JawOpen128` are `JawOpen`), plus SRanipal's `MouthOverlay` and `MaxDilation`. Values declared on one object and read by a controller elsewhere on the avatar (a parent, a second Full Controller, the descriptor's own parameters) are one setup; parameters nothing reads still never count. Override controllers are read through to their controller, and VRCFury's `allNonsyncedAreGlobal` is honoured. Which layers read tracked values can be asked per layer.

## 0.5.25 — 2026-12-17

- Duplicate-texture detection now opens deeply nested Windows asset paths over 260 characters using extended-length paths and skips individual unreadable files cleanly instead of aborting the whole avatar scan.

## 0.5.24 — 2026-12-17

- N4N0's hand-player video light now matches the manual lamp's room reach, sits cleanly on the front face of the screen, and uses a linear colour curve so dark rooms pick up the video's colour clearly without clipping.
- N4N0's hand player now displays a flat N4N0 mark when no QR code is shown.
- Updating N4N0 on an existing avatar refreshes the generated menu controller cleanly while preserving chosen options.

**Light is optional and off by default.** Choose Light on N4N0's card in My Avatar to include it. Adding it gives your PC avatar a Poor performance rank or worse, even while the lamp is switched off. Walls do not block the light. Leave Light off in My Avatar to leave the lamp out of the avatar.

## 0.5.23 — 2026-12-15

N4N0’s hand player now reports which hand holds it and when a guest takes it. The player screen also uses tighter bounds that follow the frame.

With a compatible N4N0 and desktop app, videos can cast colour onto nearby surfaces. Switching on the lamp by hand takes priority.

**Light is optional and off by default.** Choose Light on N4N0’s card in My Avatar to include it. Adding it gives your PC avatar a Poor performance rank or worse, even while the lamp is switched off. Walls do not block the light. Leave Light off in My Avatar to leave the lamp out of the avatar.

## 0.5.22 — 2026-12-15

- N4N0 now enables texture streaming on generated textures so avatars can pass the VRChat SDK's mipmap check.
- Avatar tools can distinguish an update waiting for a decision from one that's still running.
- Package and gallery publishers can check dependency requirements against the versions available in the target catalog before publishing.

## 0.5.21 — 2026-12-14

- **N4N0's hand player stays with your hand**: carried in one hand it turns with your wrist instead of always facing
  you, and taking it with your second hand no longer stretches it (Smaller and Larger set its size).
- When the world's video player doesn't share its picture with avatars, the hand player shows its owner a card saying
  so, which Orbiters - N4N0 reads to explain what to do; everyone else sees its idle screen.
- Ctrl+Z right after changing N4N0's options no longer empties the controller made for those options (one Ctrl+Z took
  every state out of it, and every N4N0 given those options later reused it empty).

## 0.5.20 — 2026-12-14

- Error reports leave out Unity's messages about transitions in an avatar's own animator controllers.

## 0.5.19 — 2026-12-13

- **N4N0 takes 87 of an avatar's 256 synced parameter bits instead of 121** (100 instead of 139 with the light, 55
  instead of 89 with 4 text values), with every feature kept and the hand player below included. An N4N0 placed
  before keeps its layout until its options are changed, which gives it the new layout without the hand player (83
  bits); a newly placed N4N0 has the hand player. Either way the avatar changes only once it is uploaded again.
- **A screen held in the hand.** N4N0 › More › Hand player opens a screen in front of you: take one handle to carry it,
  both to stretch it, and let go to leave it where it is. For now it shows an idle screen. People who hide custom shaders
  see N4N0's mark and orbiters.cc/n4n0 on it.
- On an avatar that also has Hand screen, an N4N0 with the hand player leaves Hand screen out of the uploaded avatar
  (your scene keeps it), so there is only one screen in the hand.
- Avatars with the new layout need an up-to-date Orbiters - N4N0 for other people to see where their N4N0 screen is
  placed and how big it is.

## 0.5.18 — 2026-12-13

- Error reports never include Unity's own messages: when Unity reports a problem with one of your assets during an
  Orbiters tool's work, the report only says that Unity spoke and in which step, never Unity's text, as the sharing
  notice says.
- Thumbnail studio: a file saved again after a build is no longer recorded as part of that build, and a build that
  finishes late never replaces a newer one.

## 0.5.17 — 2026-12-12

- **N4N0's options can be changed again** on an N4N0 placed with a thumbnail size that is no longer offered.
- Error reports no longer include Unity's own warnings about your assets (an FBX import, another tool's animator
  controller) as errors of Orbiters' tools; they only give context to a later report.
- No more warnings about an obsolete VRChat SDK call on recent SDKs.

## 0.5.16 — 2026-12-11

- **Thumbnails without opening Unity.** Each successful avatar build is kept in the project, so Orbiters - N4N0 can
  show the avatar in its thumbnail studio in about a second, with the project closed.
- **Builds are followed** when the VRChat SDK panel was already open as Unity started.
- **Faster studio.** Card pictures Orbiters - N4N0 already has are no longer rendered again.

## 0.5.15 — 2026-12-10

- **Avatar thumbnails from Orbiters - N4N0.** The app's thumbnail studio takes an avatar's picture through this project:
  in a hidden Unity when the project is closed, or through your open editor, without changing your scene, selection or
  play mode. Shaders, poses and expressions look exactly as they do in My Avatar's photoshoot.
- **Sessions end by themselves** when Orbiters - N4N0 closes or loses the connection, and clean up everything they loaded.

## 0.5.14 — 2026-12-08

- **N4N0's camera marks.** An avatar uploaded with this Toolkit can show five small round marks (a magenta dot in a green
  ring) on VRChat's handheld camera screen when Orbiters - N4N0 asks for them (`N4N0/Capture/Marks`), so the app finds that
  screen in your headset's view and puts its camera tools, translations and QR code pages exactly on it. You see the marks
  only on your own client, only on the camera's screen and its stream: never in photos, never in 3D pictures, never in a view
  or mirror, and nobody else sees them. Cost: one local parameter (no synced bit), one FX layer of two states; no mesh,
  material, contact or constraint, so your avatar's performance rank stays the same. PC only.
- **Fixed: 3D pictures and the marks could be missing after a rebuild.** When an avatar's bones changed since its last
  upload from the same project, the capture kit was saved over the old one and drew nothing: no 3D pictures from that
  avatar, and no camera marks. Upload such an avatar again with this Toolkit.

## 0.5.13 — 2026-12-08

- **Recomputed mesh bounds keep a 2 mm margin whatever the scale of the object they are measured in** (an armature at scale 100 used to get a margin 100 times too wide). At scale 1 the result is the same as before.
- **A controller copy that fails part way leaves nothing behind**: the states, trees and clips it had already made are destroyed.

## 0.5.12 — 2026-12-03

- **A photoshoot's arrangement is kept in the project** (`photoshoot.json` under `Assets`, found by the avatar's blueprint id, then by its object): pose, light, background, expression, effects, framing, text and the ref sheet's framing, with the person's own poses and backgrounds copied beside it. It is editor-only and never part of an upload.

## 0.5.11 — 2026-12-03

- **A gallery setup question survives a script reload.** A question window ("Add / Update N4N0?") that was open when Unity
  reloaded its scripts could come back invalid and invisible, and the request then waited for ever. After every reload the
  Toolkit now closes such leftover windows without counting that as "Not now" and asks again in a new, focused window.

## 0.5.10 — 2026-12-02

- **N4N0's world anchor reads from the eyes, turned like the head** (Orbiters - N4N0 batch 2026-11-30 M, round 8): its
  receivers and its two points now copy N4N0's eyes (`Gaze`: where the avatar sees from, turned with the head bone) instead
  of N4N0's head (at the head bone, turned like the avatar's body). The readings are then in the headset's own frame:
  Orbiters - N4N0 places them with the headset's pose and no longer infers which way the body faces (it misread a body turned
  from the head, and a world that turns the player, as the world moving). Simulated in VR: a capture stays within 0-24 mm
  (median) on flat ground, slopes, stairs, jumps, falls and lifts, against 7-34 mm with the first anchor and the app's
  round-7 reading of it. Its values are `N4N0/World/Eyes/A0..A3`, `B0..B3`; `N4N0/World/Hold` is unchanged. Same cost:
  5 constraints, 10 local contacts (left out of the rank), **no synced bits**.
- **N4N0s with the first anchor keep it** (made by 0.5.6 to 0.5.9, `N4N0/World/A0..B3`): taken away and given back with the
  World anchor option, it is the same one (`WorldAnchorAtTheEyes`), and every controller made now carries both anchors'
  values (17 local parameters, unsaved), so an older N4N0 switched to new options keeps reading. Options folder **Menu 27**.
  Upload the avatar with the next N4N0 release to get the new anchor; Orbiters - N4N0 reads both.
- Tests: `N4N0Tests.ItHasAWorldAnchorOfTwoPointsReadByEightLocalReceiversInARoomOfItsOwn` (at the eyes, both names),
  `N4N0Tests.AnN4N0WithTheFirstAnchorKeepsIt`.

## 0.5.9 — 2026-12-02

- A locked (optimized) Poiyomi material that lost the tag naming its original shader is still recognised: the original
  is read from the locked shader's own name.

- **Issue reporting is on by default for every tool** (Enzo, 2026-12-02: the ecosystem is in beta, and opt-in
  diagnostics brought no report at all). `IssueReporterOptions.SharedByDefault` is gone: every reporter sends until the
  person turns it off, and nothing leaves before the tool has shown `DiagnosticsNotice` once on the computer
  (`OrbitersIssueReporter.NoticeShown`, kept as `<SettingsKey>_DiagnosticsNoticeShown`) or the person chose.
  `NoticeNeeded` says whether the notice still shows (until it is answered); `Changed` fires when sharing or the notice
  changes.
- **`DiagnosticsNotice`**, the compact card MCB showed, is now shared: a shield, "Error reports are on", one line,
  "What is sent? · Turn off" and "Got it". Each tool places it at the bottom of its page and gives it its margins; it
  hides itself once answered, here or with the tool's switch.
- **Reports say more** (the route's `browserInfo`, the same fields as the desktop app's): the tool's version
  (`IssueReporterOptions.PackageName`), Unity's, the operating system, a random id per editor run (`session`, shared by
  every tool), `kind` ("log" or "event"), the versions of the Orbiters, VRChat SDK, VRCFury, shader and avatar build
  packages in the project (at most 40) and `trail`: the tool's latest 40 entries before the report, oldest first, of
  every level (also below the level sent and repeats the queue folds; the same line in a row is counted, "(×3)"), each
  masked like the message and cut to 300 characters. The trail is kept across script reloads.
- **`Event(text)`**: a milestone a tool records on purpose (counts and outcome, never names) joins the trail and is sent
  as an INFO report of its own (`kind: "event"`) whatever the level sent; **`Shown(text, type, exception)`**: a message a
  tool shows in its window without logging it is its log like any other ("Shown: …"); **`Note(message, type)`**: a log
  below the level sent from a tool's own logger joins the trail without a stack trace.
- Budgets per tool and editor session: 60 warnings and errors (as before) and, on a budget of their own, 40 events;
  events wait in a lane of their own (16) that is sent after the logs waiting, so they never delay or use up what
  warnings and errors need. "Send from" stays Warning by default: the trail and the events carry the Info lines.
- Unity's Test Runner's "a run is active" answer now holds between its once-a-second checks: a report queued in between
  is dropped like the others of a test run.

## 0.5.8 — 2026-12-01

- **The avatar manifest lists the gallery assets the avatar carries** (`gallery`: asset id, name, version, setup, from the
  receipts noted when the build starts), so Orbiters - N4N0 can show an asset's update and its changelog per project.

## 0.5.7 — 2026-12-01

- **Updating N4N0 keeps the world anchor.** Updating an N4N0 made before 0.5.6 through My Avatar carried the old
  copy's missing anchor over as "World anchor: Off". It now stays on unless it was turned off by hand or would lower
  the avatar's rank. Test: `AnUpdateKeepsTheAnchorUnlessItWasTakenAway`.

## 0.5.6 — 2026-11-30

- **N4N0's world anchor** (`N4N0Installer.World`, for Orbiters - N4N0's 3D pictures that stay in VRChat's world): two points
  N4N0 drops in the world when Orbiters - N4N0 sets `N4N0/World/Hold` over OSC (a parent constraint's FreezeToWorld), read by
  eight local proximity receivers on a copy of N4N0's head (`N4N0/World/A0..A3`, `B0..B3`, read over OSC): the app knows how
  the world moves through the play space as its owner walks, turns, jumps, falls or is teleported. All of it in a room of its
  own twice the contact room's depth below the avatar, local only: 8 contact pairs, none in anyone's cells. Nine parameters,
  none synced, none saved: **no synced bits**. Its 10 contacts are local only, so **VRChat leaves them out of the performance
  rank**; it adds **5 constraints** (the anchor, and a copy of the head and of the anchor in its room). Measured in VRChat 2026-11-30 (desktop, a Build & Test avatar): a value every frame,
  one frame behind VRChat's own speed; with the camera closed, Orbiters - N4N0 kept the world to 0.08 m and 4° after 21 m
  and 1221° of turning.
- **On only when it fits**: placed on an avatar, the anchor is kept unless its 5 constraints would lower the avatar's
  performance rank (its worst category, VRChat's own ratings) on PC or on mobile. The card's new **World anchor** option adds
  or removes it. Without it Orbiters - N4N0 estimates from the avatar's movement alone, as before.
- Options folder **Menu 26** (the controllers now carry the anchor's layer and parameters; switching any option makes them).
  Upload the avatar with the next N4N0 release to get the anchor.
- **The avatar budget counts contacts as VRChat does**: local-only senders (SDK 3.7.6 and later) no longer count, as
  local-only receivers did not (`AvatarBudget`, `RankContributors`): N4N0 counted 11 contacts where VRChat's rating counts 1.
- Tests: `N4N0Tests.ItHasAWorldAnchorOfTwoPointsReadByEightLocalReceiversInARoomOfItsOwn`,
  `N4N0Tests.TheWorldAnchorIsKeptOnlyWhenItLeavesTheRankAsItIs`.

## 0.5.5 — 2026-11-24

- **The avatar gun** (`AvatarGunInstaller`, Orbiters contracts' `Docs/avatar-gun.md`; see Avatar gun below), a new gallery
  item: a toy ray gun in N4N0's look that its wearer points at another player; with Orbiters - N4N0 on both sides, the hit
  player's avatar changes to the public avatar the gun is loaded with. Its menu (**Avatar gun**, **Choose avatar**),
  the right palm or, through the card's **Hand** option, the left one, before the eyes in desktop mode; the fist (or
  Orbiters - N4N0's `AvatarGun/Pull`) fires a loaded gun for 0.25 s, then 0.75 s before the next; every copy of the
  avatar casts the ray and shows the beam from the synced `AvatarGun/Fire`. 3 synced bits, 2 contacts and a raycast
  that count. Tests: `AvatarGunTests`.
- **N4N0 carries the avatar gun's receiver** (around the body, on N4N0's root, in PC and phone builds): a player wearing
  N4N0 can be changed by a shot. It raises `AvatarGun/Hit` (local, no synced bit; declared by both of N4N0's controllers
  for OSC). A build with the gun and N4N0 keeps one receiver. Options folder Menu 25. Upload the avatar with the next N4N0
  release to get it.
- `VrcParameters` leaves `AvatarGun/` parameters to OSC apps (optimizers do not touch them). `VrcFury.Reference` and
  `VrcFury.OwnComponent` are shared by N4N0's options and the gun's Hand option.

## 0.5.4 — 2026-11-20

- **N4N0's bot and its menu are two choices** (`N4N0Installer.Controller`, Orbiters contracts' `Docs/n4n0.md`; screen version
  17, `N4N0Installer.ScreenWithoutBot`). **Show N4N0** (`N4N0/Visible`) hid the whole of N4N0, its menu's screen with it, so the
  menu could not show without the bot beside the head. It now hides the bot alone: N4N0 on its tether (its touch, its light and
  the PhysBone that carries it), its beam to the screen and the link card, and its speech panel. The screen, its contact room,
  pointers and place are no part of it: the Menu toggle opens the menu before the eyes as ever, pressed with the eyes in desktop
  mode and the fingers in VR, with the bot on or off. No new parameter, no synced bit, no new component: performance rank and
  parameter budget as before. Show N4N0 stays saved and on by default, so an updated avatar keeps its bot. Options folder
  Menu 24. Upload the avatar with the new N4N0 to get it; until then Orbiters - N4N0 opens the menu in its overlay while
  the bot is hidden. Tests: `N4N0Tests.TheMenuShowsAndPressesWithoutTheBot`.

## 0.5.3 — 2026-11-20

- **An uploaded avatar's mouth and blink move again with a recent VRCFury.** VRCFury 1.1475 with the VRChat SDK 3.10.6
  turns an avatar's visemes and eyelids into face tracking sets when an accessory's BlendShape Link shares one of their
  names (a cheek fluff following the body's visemes, say), with a lip sync mode of its own. The blendshape pruning that
  runs after it (MCB's versions, My Avatar's optimizer) only kept the visemes of the classic mode: the uploaded body
  lost all of them and its blink, and the mouth stayed closed in VRChat. `BlendShapePruning.Used` now keeps every shape
  the avatar descriptor names on a mesh it refers to, in whatever field and lip sync mode.
- Tests: the constraint solver helper follows SDK 3.10.6, and the build order test knows MCB 1.14.2's logic step.

## 0.5.2 — 2026-11-15

- N4N0's capture kit measures depth where a world leaves Unity's depth texture empty (contracts' depth probe,
  `Docs/depth-frames.md`): worlds whose shaders have no shadow-caster pass (冥滩酒吧｜DeathStranding) no longer come out
  of a 3D picture as a flat backdrop. Each upload now writes the kit's shader from this Toolkit, as it already did the
  rig's, so uploading an avatar again is all it takes, whichever N4N0 release placed it. No material, mesh or component
  is added: the avatar's performance rank does not change.

## 0.5.1 — 2026-11-14

- Issue reporting: a tool can share its diagnostics until the person turns them off
  (`IssueReporterOptions.SharedByDefault`; `OrbitersIssueReporter.HasChoice` says whether they chose, for the notice
  such a tool shows first). `ConsentText` says which of the two the tool does. My Avatar and ReFit stay opt-in.
- Animation paths: a shared clip copied for an avatar is kept as one copy per avatar and source file (marked in the
  copy's import settings) and reused by later plans, instead of "Walk (Avatar) (Avatar)" copies of copies. MCB's going
  back on a migrated avatar copied the stock toe clips again each time.

## 0.4.20 — 2026-11-06

- **N4N0's menu presses wherever its pointer is, whoever stands near** (`N4N0Installer.Room`, Orbiters contracts' `Docs/n4n0.md`;
  needs Orbiters - N4N0 with screen version 16). VRChat's contact broad phase stops at 1024 pairs a 5 m cell, which N4N0's own 28
  large receivers brought within reach of one other person: past the end of its sweep along the world's X a whole sender reads
  nothing, its beam showing as ever, so a part of the screen went dead depending on which way its owner faced. N4N0's contacts
  that only measure its owner now measure in a room of their own 100 m below the avatar, which reads the same and pairs with
  nobody; the real cell has 28 fewer large receivers on top.
- **Stay here** (`N4N0/Screen/Pinned`, local and saved): on Home and in the Action Menu, the screen stays where it is whatever its
  owner does, closed and open, until turned off. Its first place after the avatar loads is before the eyes. With an option on
  the avatar, Record goes in More with it to keep the Action Menu at eight controls.
- **The screen waits for a hand**: `N4N0/Screen/Busy` (local, from Orbiters - N4N0) holds it from following while a hand is at it.
- **Everyone else sees it where it is**: `N4N0/Screen/PlaceX`, `Y`, `Z` and `Settle`, 25 more synced bits. Their screen replays the
  glide and then settles at the place its owner's rests at, or at load.

## 0.4.19 — 2026-11-05

- **N4N0's rig frames fill the frame** (`N4N0Installer.Capture`, Orbiters contracts' `Docs/rig-frames.md`). The six faces, 512 px
  squares at 90° drawn at 420 px with black bars around them, become 640 x 420 pictures that fill the frame under the strip
  pixel for pixel: scene pixels from 49 % to 75 % of a 1080p frame, half as many again across every face, the render work up
  about 2.5 %. The cube stays, with physical cameras (gate fit None) stretching it over the wider picture, and its scene
  pixels now leave no direction out, where the square faces' borders and stamps left 2 % of the sphere. Each upload's build
  gives the build copy its own render textures, projections and shader (`BuildRigFaces`), whichever N4N0 release is placed, so
  uploading the avatar again is all it takes. Until then an avatar goes on drawing the old layout, which Orbiters - N4N0 keeps
  reading. Tests: N4N0CaptureTests.
- **Two 3D pictures, two buttons** (`N4N0Installer`, Orbiters contracts' `Docs/n4n0.md`; needs Orbiters - N4N0 with screen
  version 15). The N4N0 Action Menu's one 3D picture button, which took whichever was last chosen, becomes **3D picture of
  people** and **3D picture of the world** (`N4N0/Photo3DPeople`, `N4N0/Photo3DWorld`, local: no synced bit). The Action Menu
  holds eight controls, so an N4N0 with both Walk boost and Light keeps those two in a **More** submenu; with either alone
  nothing moves. Options folder Menu 22.
- **N4N0 screen version 15** (screen files revision 21). A new 3D picture page (page 40) has the same two pictures as large
  buttons above the timer and the camera flight, where versions 12 to 14 have one Take and a line that a press changes: 41
  page slices and layout rows, both looks, and N4N0's five language files, from `orbiters-desktop --n4n0-menu`. Every older
  page's picture is byte for byte what it was. Upload the avatar with the new N4N0 to get both.

## 0.4.18 — 2026-11-04

- **Recording without the wearer** (`N4N0Installer.HideSelf`, Orbiters contracts' `Docs/rig-frames.md`). VRChat's camera mask
  Local User culls N4N0's capture kit with the avatar, so a recording with it off had no strip and no keyframes (0 of 509
  frames against 678 of 748 with it on, same avatar). Each PC build now gets a last FX layer, `Capture hide self`, and the
  local parameter `N4N0/Capture/HideSelf`: while Orbiters - N4N0 records with the mask off, it keeps Local User on and flips
  that parameter, and every renderer but the kit's and the rig's is off on the wearer's client. Others keep seeing the
  avatar; the wearer sees no body or N4N0 in their own view or mirrors meanwhile. It comes back by itself about 1.5 s after the last
  flip (a crash, OSC stopping), at once when recording ends, and never hides again on a stuck value. Added after every
  other avatar tool, it reads the renderers as they are uploaded: on the sample avatar (VRCFury, d4rk's optimizer) none is
  missed, its performance rank and synced bits do not change, and the project's own assets stay as they were. Upload the avatar
  again to get it; the app says so until then.

## 0.4.17 — 2026-11-03

- **The upload's OSC config reset clears every account's file, with Haï's package too.** 0.4.15 left the job to Haï's
  Auto-reset OSC config when it was installed, and that package deletes only the signed-in account's file: the other
  VRChat accounts of the computer kept the old parameters. `AvatarManifestExporter` now always runs
  `VrchatOscConfig.AfterUpload`, which deletes `OSC\usr_*\Avatars\<avatar id>.json` in every account's folder; one
  Console line says how many went.
- **A switch for it.** `VrchatOscConfig.Feature` (`toolkit.reset-osc-config`), registered by My Avatar (Orbiters settings >
  Features > My Avatar, last, on by default). Off, an upload deletes nothing; where nothing registers it (Toolkit
  without My Avatar) the reset stays on. Tests: VrchatOscConfigTests (switch on, off, unregistered).
- **Features keep an order within their product.** `OrbitersFeature.Order` (lowest first, equal ones as registered) and
  `OrbitersFeatures.ByProduct()`, which the settings window lists: a setting hardly anyone changes goes last. Test:
  OrbitersFeaturesTests.ProductsListTheirFeaturesByOrder.
- **What the clean-up passes would take out, without changing anything.** `ComponentCleanup.Removes(usage, renderer,
  hiddenObjects, disabledComponents)` follows `RemoveHiddenObjects` and `RemoveDisabledComponents` for one renderer.
  `MaterialCleanup.DuplicateTextures(root)` gives the textures `MergeDuplicateTextures` would replace, and the one kept
  instead; the merge uses it. My Avatar 0.9.25's rank estimates read both.

## 0.4.16 — 2026-11-03

- **A 3D preview's ambient light is computed before it is read.** Unity leaves the ambient probe black until an editor
  update after it opened a scene, so the preview written once after the editor loads could record a sunless scene with
  no ambient light (`ambient: null`), and Orbiters - N4N0 drew its avatars unlit. `PreviewLighting` now asks the editor
  for it (`DynamicGI.UpdateEnvironment`, filled in the same call, the scene unchanged) when the probe reads black, and
  writes `null` only when it stays black; an ambient intensity of 0 is written as black. Measured in Unity 2022.3.22f1:
  the default sky without a sun gives about 0.17 facing up, no skybox the Lighting window's Ambient Color (0.055).
  Orbiters - N4N0 (after 0.3.4-dev.19) draws a scene whose light shows nothing in its studio light. Lights are read
  from the loaded scenes' own objects. Tests: PreviewLightingTests.

## 0.4.15 — 2026-11-02

- **A switch for noticing renames that break animations.** Orbiters settings > Features > Toolkit: "Notice renames
  that break animations" (on by default, kept in your EditorPrefs). Off, `AnimationPathWatch` holds no notice and drops
  the ones it held; tools that rename or move objects themselves (Mixer) still ask. Tests: AnimationPathWatchSwitchTests.
- **Meshes always shown that animate only their materials, the same way, merge.** `MeshMerge.MergeStill(usage,
  animations)`: an always-shown mesh whose every animation sets material properties exactly as another's do (the same
  properties, the same keys in the same clips) joins that one. That one's animations must set nothing else the joining
  materials have, and no material may rename the property when Poiyomi locks it (`<property>Animated` 2). At upload the
  joining mesh's duplicate curves leave the build's animations. Meshes that can't follow (an animated blendshape,
  something pointing at them) take the others in, whatever their size. MasculineCanine at Big (compatibility project,
  real SDK preprocess): Tail2 joins MohawkHair ("Shininess 0"). Skinned meshes 9 → 8 (10 → 9 with the fixture items),
  PC's skinned-mesh category Poor → Medium; overall still Very Poor / Very Poor (polygons, texture memory...), download
  15.74 MB, unresolved bindings 16 → 16.
- **A toggled part on several bones folds onto one point (fix).** `MergeToggled`'s blendshape now folds the whole part onto
  the origin of the bone it follows most: faces on one or two bones go flat in every pose, faces between three keep a
  sliver near that point. Measured on MasculineCanine's body weights (89,166 vertices, rest, arms down, elbows bent,
  sitting, twist and bend): 0.15–0.17% of its area stays, the largest face under 1 cm². 0.4.14's fold onto each
  vertex's own joints kept 12–18%, faces up to 137 cm² between joints.
- **No NaN-scaled hide bones.** Tried for parts on several bones (as d4rkAvatarOptimizer's NaNimation): Unity refuses a NaN
  scale from scripts and editor sampling turns it into 0, so it can't be stored at rest (an avatar whose animations are
  blocked would show hidden parts) nor checked outside VRChat. d4rk documents that it depends on each shader keeping
  the NaN and can move the nameplate. The blendshape stays.
- **What a hiding blendshape may add, by platform.** `ToggledPolicy.For(mobile)`: PC 256 KB per toggle and 1 MB in all
  (about 32,000 and 130,000 vertices), mobile 64 KB and 256 KB (2.5% of its 10 MB download limit). Measured per hidden
  vertex: 40 B of offsets in video memory, 8 B of download, 2–11 ns per frame on Unity's CPU path while hidden.
- **Checks: AAO's Trace and Optimize keeps Orbiters items working.** Measured on N4N0 (AAO 1.9.21): every renderer,
  contact, PhysBone, constraint and animation curve stays; AAO only folds empty parent objects into their children
  (renamed "Parent$Child$n"). The note now says so (0.4.13's "merges and removes" misread those renames).
- **Lazy Optimiser is off for the uploads of Orbiters avatars.** It deletes objects an animation switches on through a
  component (N4N0's capture rig and kit): `Optimization.LazyOptimiser` turns it off just around its passes (−101 to
  −89) for avatars holding Orbiters components, in memory only (its setting doesn't change, other avatars keep it);
  the "Other tools" check says so.
- **Checks: VRCFury's Write Defaults question with NDMF.** With NDMF in the project the SDK's default layers are filled
  in before VRCFury looks; next to an avatar whose own layers are mostly Write Defaults on, VRCFury asks at every
  upload whether to fix the mix: a note says why.
- **3D previews record the scene's lighting.** `Preview.PreviewLighting` writes the loaded scenes' directional lights
  (the sun first, at most four: direction, the colour shaders receive, shadows), the ambient light facing up, round the
  horizon and down, and the reflection intensity into the preview (contracts' Docs/project-preview.md, `lighting`,
  optional within schema 2). Orbiters - N4N0 draws the preview in it by default, with a switch to its studio light; a
  project shows it after its next scene save.
- **An upload resets VRChat's OSC config of the avatar.** VRChat writes an avatar's OSC config
  (`%USERPROFILE%\AppData\LocalLow\VRChat\VRChat\OSC\<account>\Avatars\<avatar id>.json`) the first time it loads the
  avatar and keeps reading it after the avatar is uploaded again with other parameters, so OSC apps (face tracking,
  Orbiters - N4N0) miss new parameters or send to gone ones. After every successful upload of an `avtr_` avatar, for
  any platform, `AvatarManifestExporter`'s upload handler deletes that file in every account's folder
  (`VRChat.VrchatOscConfig.Reset`) and says so in one Console line; VRChat writes it again the next time it loads the
  avatar. Not when Haï's Auto-reset OSC config (`dev.hai-vr.fuck-osc-config`, whose idea this is) is installed.
- **Uploads no longer write `uploaded.json`** (0.4.13): Orbiters - N4N0 dropped switching VRChat to an avatar just
  uploaded.

## 0.4.14 — 2026-11-02

- **Meshes toggled on their own merge too, their toggles kept.** `VRChat.Optimization.MeshMerge.MergeToggled(usage,
  build, policy)`, run after `MergeTogether`, merges skinned meshes and props that one toggle each shows and hides
  (an object's `m_IsActive`, or the renderer's own `m_Enabled`) into a skinned mesh that is always shown and drawn the
  same way. The toggle then hides its part of the merged mesh: a part that follows one bone (a rigid accessory, a prop)
  follows a new `Orbiters hide <toggle>` bone scaled 1 ↔ 0 (exact in every pose, one bone more); any other part gets an
  `Orbiters hidden <toggle>` blendshape 0 ↔ 100 that folds each vertex onto a joint of its bones (flat in every pose for
  vertices on one bone or a parent and its child). The toggle's own curves stay (PhysBones, contacts and lights under its
  object still stop while hidden) and get the same keys, stepped, on the bone or the blendshape in every clip that sets
  them; the rest state is the toggle's, so Write Defaults on and off layers behave as before. It only merges when
  `ToggledPolicy` finds a better rating for skinned meshes or meshes (the SDK's limits for the platform built: the best
  level the candidates can reach, cheapest first), with at most 256 KB of blendshape download per toggle and 1 MB in all,
  and never a bone more that would rate the bones worse (that part gets a blendshape instead). Every blocker of the
  other merges stays (pointed at, materials swapped, other properties animated, `Crosses`, draw and skinning settings,
  pending build tools, particle emitters), plus two toggles above one mesh, constraints moving it (a dropped prop),
  and, on an estimate, animated blendshapes. `Result.Skipped` says why each toggled mesh stayed apart.
  `AvatarUsage.Animates` lets the later steps see the new animations (bones that never move leave the hide bones alone;
  short names keep them bound). Measured on MasculineCanine (compatibility project, `base`, real SDK preprocess): nothing
  merges — 9 skinned meshes, Very Poor / Very Poor, 15.74 MB at Big before and after, 16 unresolved bindings as before:
  its toggled meshes are the drawing pen's parts (a constraint moves them: the pen can be dropped) and N4N0's parts and
  capture kits (their animations set their own material properties or bounds). On the control avatar a toggled band (hide bone) or scarf (blendshape) joins the body: 2 → 1 skinned mesh,
  toggles sampled and driven in Gesture Manager and Av3Emulator.

## 0.4.13 — 2026-11-02

- **Checks: AAO's Trace and Optimize.** With its component on the avatar it also merges and removes Orbiters items'
  renderers (N4N0's orb and capture parts in a test build): a note names the items and points at its Exclusions.
- **Checks: Lazy Optimiser.** Installed and on, it deletes at upload the objects an animation switches on through a
  component (it follows `m_IsActive` only), such as N4N0's capture rig and kit: the "Other tools" check warns,
  naming the Orbiters items, and says how to turn it off.
- **Short names keep siblings of one name.** Two objects named alike under one parent stopped an upload at
  Optimization Big ("An item with the same key has already been added"); they, and what is under them, keep their
  names now, as animations only ever find the first of them.
- **A build no longer stops on a clip a later step destroyed.** With Modular Avatar and no VRCFury, an upload at
  Optimization Big whose menu leaves items out stopped in short names ("Value cannot be null. Parameter name: clip"):
  the build's animation copies kept listing a clip removed with a left-out item. Only live copies are rewritten now.
- **The menu preview sorts an item's toggle where the build puts the item.** `Attachments.AttachmentBuild.Reparented(avatar)`
  lists what the build moves onto its bone before VRCFury reads its components (each becomes its bone's last child),
  without changing the avatar; `Apply` uses the same selection.
- **Checks: "Other tools".** `VRChat.Checks.ToolConflicts.Find(avatar)` turns what the compatibility matrix found about
  other avatar tools into notes and warnings, read on the avatar itself (their components leave a built copy).
  `ToolConflicts.MenuTools(avatar)` names the tools on it whose menus are added at upload by their own build pass
  (lilycalInventory, FaceEmo, Avatar Menu Creator for MA, AvatarPoseLibrary, EmotePrefab, Bavi Motion Patcher):
  My Avatar's menu preview doesn't model them and offers the menu of a real build instead.
- **One listener for the SDK's builds.** `VrcSdkBuilds.Succeeded` / `Last`: which avatar the VRChat SDK built, its bundle
  and that file's size, the platform and time. My Avatar keeps the real size from it; Mixer Git takes its bundle from it
  instead of subscribing itself (Mixer's console keeps its own timing hooks: it depends on no package).
- **Rank plans (`Budget/RankPlan`).** `RankStats.Of` keeps one platform's SDK stats as plain data (every category's value
  and rating); `RankPlan.For(now, upload, target, mobile)` gives, per category, the value at upload against the target
  rank's limit with the SDK's own PC or mobile levels, the overshoot (absolute and share), every rank's limit and
  whether it blocks the target; pure arithmetic. `RankContributors` reads what costs most in each category (polygons,
  material slots and bones per renderer, each skinned mesh and mesh, transforms and collision checks per PhysBone,
  colliders, contacts, constraints, lights, particles, sounds, cloth, texture memory per texture) and what each Orbiters
  item adds; `ItemLookup` finds an object's item on a copy through the avatar it was copied from.
- **Avatar budget limits for PC or mobile.** `AvatarBudget.Limit/Rate/Limits` take the platform (they were PC only); the
  XRay budget overlay rates with the limits of the platform the project builds for.
- `QuestParity.QuestShows(shader)` and `QuestParity.DisplayName(shader)`.
- **Installed tools by package, not by type (VRCFury Stub).** `InstalledTools` answers whether VRCFury, Modular Avatar,
  NDMF, AAO, d4rkAvatarOptimizer, TexTransTool and Meshia (or one of its forks) are installed from Unity's registered
  packages (the Creator Companion's included), with their version and source, read again when the project's packages
  change. VRCFury counts only without VRCFury Stub (`net.nrzk.vfstub`), which keeps VRCFury's component types and GUIDs
  but builds none of them: `VrcFury.Installed` and `VrcFury.Builds` follow it, so no tool sets up VRCFury toggles,
  armature links or parameter compression for a build that never happens, and the parameter budget counts none of
  their bits. Reflection into a tool still finds its types (`VrcFury.Find`); components are still recognised by type.
  `InstalledTools.Pretend(...)` lets tests decide each case. New Checks group **Other tools**
  (`Checks/ToolConflicts.Find`): VRCFury components on an avatar that VRCFury Stub (or no VRCFury) leaves unbuilt.
- **Animations follow renamed and moved objects (`Animations.AnimationPaths`).** `Plan(avatar, moves)` is a dry run:
  per clip, mask and state audio (`VRCAnimatorPlayAudio.SourcePath`) of the avatar (playable layers, Animator and legacy
  Animation components, VRCFury components from their object looking further up as VRCFury does, Modular Avatar merges
  from their path root or the avatar in absolute mode), each path that would stop reaching its object and the one that
  does, plus paths broken already with the one object of that name they most likely meant. `Apply` rewrites the
  project's assets in one Undo step; assets in packages, read-only files and model files are listed, never changed; a
  clip another avatar, object or controller uses too is copied for this avatar (its controllers and components point
  at the copy) unless fixed everywhere. `PathSnapshot` is the path map `AttachmentAnimationBuild` resolves with too.
  `AnimationPathWatch` notices when a rename or move in Unity's Hierarchy breaks an open scene's avatar's animations
  and holds a notice until Fix or Leave (never fixing by itself); tools call `Check` after their own moves, and a fix
  confirmed right after joins the move's Undo step (`UndoStep`). `BindingAudit.Of(avatar)` reads the avatar's clips
  through it. New check `Checks.BrokenBindings`: paths that reach nothing both on the avatar and on the copy built as
  an upload builds it, with a Fix when one object matches (`AvatarIssue.Fix`). Tests: AnimationPathsTests.
- **3D previews carry each material's look (schema 2).** Orbiters - N4N0 drew every material with the same glossy
  highlight. `Preview.PreviewLook` now reads how the shader takes the light (lilToon, Poiyomi by its lighting type,
  MToon, Unity Toon Shader, unlit shaders, else Standard and its look-alikes such as VRChat's Standard Lite): `lit`,
  `toon`, `flat` or `unlit`, metallic and smoothness as the shader computes with them (with their map), the normal map
  and emission; normal and metallic-smoothness maps are stored as linear JPEGs at half the colour pictures' side
  (contracts' Docs/project-preview.md). A project's preview shows it after its next scene save; Orbiters - N4N0
  releases before this one refuse schema 2 files ("3D preview unreadable") until updated.
- **BindingAudit: which animation bindings find nothing to animate.** `Animations.BindingAudit.Of(clips)` reads every
  curve of each clip from the object it plays from (`AvatarUsage.Clips` on a VRChat avatar) and lists those with no
  object at their path, no component of their type on it, or no blendshape of their name on its mesh (Unity binds the
  first child of a name, as an Animator does). The compatibility matrix counts them per tool profile on built copies;
  repathing reuses it.
- **Fix clipping, shared by the Orbiters tools.** `RefitPreferences.FixClipping` (ProjectSettings/OrbitersRefit.json,
  off by default like ReFit's own default) asks the refit engine to push the fabric a fit leaves inside the body out of
  it (ReFit's `declipAfterFit`). `RefitBatch.FixClipping` takes it for every mesh and `RefitJob.FixClipping` carries it to
  the engine; the refit cache keys results by it.
- **Uploads tell Orbiters - N4N0, which makes VRChat wear the new version.** After every successful upload of an
  `avtr_` avatar, for whichever platform, `AvatarManifestExporter` (its existing `OnSdkUploadSuccess` handler) replaces
  `%LOCALAPPDATA%\Orbiters\Avatars\uploaded.json` in one step: `schema` 1, `avatarId`, `platform` (`windows`,
  `android`, `ios`), `name`, `project`, `uploadedAt` (UTC, milliseconds), `unityPid` (contracts' `Docs/avatar-upload.md`).

## 0.4.12 — 2026-11-02

- **Plans the user approves may change the VRChat SDK and the tools pinning it.** `VpmDependencyPlan.Resolve` takes a
  `VpmPlanScope`: `Requested` (as before: never the SDK, never a package nothing asked for), `Sdk` (com.vrchat.* may be
  updated or downgraded), `InstalledTools` (an installed tool whose range does not allow a version the plan chooses is
  updated or downgraded to one that does) and `Removal` (last resort: such a tool is removed when none of its versions
  works; never Orbiters' own packages, never a developed one, never one something else needs).
  `ResolveForApproval` widens through them, least disruptive first, and where tools may change, versions that leave
  more of them as they are come first: an asset needing SDK 3.7.6 on a 3.7.5 project moves the SDK to 3.7.6 and touches
  no tool. New step actions `Downgrade` and `Remove`; `VpmPlanStep.Approval` marks the changes only an approved plan makes
  and `VpmPlanStep.Limiting` the tools changed because they limit another package (its `Reason`: "3.9.3 works only with
  VRChat SDK - Avatars >=3.5.2 <3.8.X; 3.9.9 works with VRChat SDK - Avatars 3.10.6."). `VpmDependencyPlan.Blocker` is the
  step that keeps a plan from applying.
- **`VpmApprovalPlanner.PlanAsync`**: that plan, and when it needs a removal or finds none, the installed tools no
  configured repository offers another version of are looked up in the repositories this computer's Creator Companion
  read before (`VpmRepositoryHistory`, its Repos cache: removed and community repositories too; only https URLs), their
  versions read live, and the plan solved again (the repository is added when the plan is applied, as it shows).
- **`VpmPlanInstaller.ApplyAsync`** applies a plan with the editor responsive: each step (repositories, removals first,
  installs, updates, downgrades, VPM's resolve and the check of what VPM installed) runs off the main thread and reports
  `VpmApplyProgress`; Unity imports nothing until it ends, and with `reload: false` the caller saves what must survive
  the reload before `VpmPlanInstaller.Reload()`. `Apply` handles removals and downgrades too.

## 0.4.11 — 2026-11-01

- **Compiles with every VRChat SDK from 3.7.0.** A project on SDK 3.7.5 failed to compile Toolkit's VRChat part (and
  with it My Avatar's editor, the Mixer's VRChat parts and the Avatar Gizmos' clothing button). APIs that came later
  are behind version defines with the older SDK's equivalent: contact senders' local-only switch (3.7.6,
  `ORBITERS_VRCSDK_3_7_6_OR_NEWER`), the SDK panel's selected avatar and per-platform overrides (3.8.1,
  `ORBITERS_VRCSDK_3_8_1_OR_NEWER`; `VrcSdkAvatarBuilder` reads and sets the panel's avatar on every SDK), and
  `DynamicsComponent` and PhysBone grab content types (3.10.0, `ORBITERS_VRCSDK_3_10_OR_NEWER`). Building the N4N0
  prefab needs SDK 3.7.6 or newer (its contact senders are local only) and says so.
- **N4N0's name everywhere.** The installer is `N4N0Installer` (`N4N0Installer*.cs`, `N4N0State`, `N4N0*Hook`), its
  templates and pictures are `N4N0*.shader.txt` / `N4N0*.png.bytes`, the shared UI classes are `orbiters-*`. The avatar
  manifest's key and tag are `n4n0`, a project preview starts with `N4N0PRV` and N4N0's menu pages are drawn with
  `--n4n0-menu`: Orbiters - N4N0 0.3.4-dev.9 or later reads them (and the former names of older files).
- The Scene view's Avatar Gizmos only ask for toolbar elements that are registered: no more "Failed to load EditorToolbar
  ID 'Orbiters/XRayGizmos/Clothing'" when the VRChat part is missing.
- Photoshoot's text editor gets the text's size and colour in code (USS has no `inherit`, which logged a warning).

## 0.4.10 — 2026-10-29

- **Controller input for avatars** (contracts' Docs/n4n0-input.md): N4N0 declares each hand's touchpad and thumbstick
  as its local parameters, which VRChat gives avatars none of: `N4N0/Touchpad/Left/X`, `/Y` (−1 to 1, 0 untouched),
  `/Touch`, `/Click`, `/Force` (0 to 1) and the same for `Right`; `N4N0/Stick/Left/X`, `/Y`, `/Touch`, `/Click` and the
  same for `Right` (`N4N0Installer.TouchpadParameters`, `StickParameters`, `InputParameters`). Orbiters - N4N0 (its N4N0 page ›
  On your avatar › Controller input, on by default) reads them through SteamVR and sends them to an avatar that lists them. Use
  them in your own animators by adding parameters of the same names; they cost no synced bits. Takes a new N4N0 from the
  gallery and an upload.
- **N4N0 brings a world's video screen to its projected screen** (screen version 14, screen files revision 20; contracts'
  Docs/n4n0.md, Screen mirror). Avatars cannot read a world's textures, so N4N0 carries a small camera
  (`N4N0Installer.Mirror`, `Shown/Mirror`): More › Screen mirror (page 39's card) opens page 38, the camera follows its
  owner's eyes for 3 seconds and then stays where they looked, frozen in the world, and the page shows its 384 × 216
  picture (`_Mirror`, drawn while the camera's layer sets `_MirrorLive`, as dots in the retro look) with Aim, Zoom in,
  Zoom out and Stop. It renders on its wearer's client only, every other frame, only while the page shows, players,
  menus and mirror reflections left out; everyone else sees the page's placeholder. Three local parameters
  (`N4N0/Mirror/On`, `Placed`, `Zoom`), no synced bit; PC only (phones lose it with the PC N4N0), and the build points
  each camera at its screen's picture or leaves it out of an older screen (`N4N0MirrorHook`). Options folder Menu 21.
- **The back of N4N0's screen shows Orbiters - N4N0's icon** (the N4N0 mark on its night square, in the retro look the
  mark in brackets) instead of the Orbiters logo, as the SteamVR overlay's back does.

## 0.4.9 — 2026-10-29

- **Orbiters - N4N0's setup requests are asked in a small window that blocks nothing.** "Add N4N0 to …?" was a modal
  dialog that froze the editor, and anything driving it, until answered. `SetupRequestWindow` shows what is added (its
  name and version), to which avatar and in which scene, and what happens after, with **Add** and **Not now** (closing it
  is Not now); the request waits in its folder until it is answered, through script reloads (`ProjectSetupRequests.Ask`,
  `Answer`). `N4N0Logo`: N4N0's logo for the tools' cards about N4N0.

- **Orbiters - N4N0 and VRChat thumbnails for worlds too.** `OrbitersDesktopApp` (whether Orbiters - N4N0 is installed and
  runs, `StartInTray`, `InstallAndOpenAsync`) moved to the generic editor assembly (`Orbiters.Toolkit.Editor.Net`), so
  world tools use it (My World's Publish 3D captures); it also finds the installed app itself (`Installed`, `Override`
  for a development build, which was `N4N0Installer.DesktopApp`). `VrcThumbnailHash` (the MD5 VRChat compares a
  thumbnail upload by, from My Avatar) is public in `Orbiters.Toolkit.Editor` for avatars and worlds alike.

- **N4N0's capture kit records whatever VRChat's camera looks at.** Its strip, skeleton band and depth frames were in a
  frame only while the camera saw the avatar: My Avatar's upload gave the kit the avatar's shared box at the hips
  (`AvatarBounds.Unify`), and the rig that was to carry its box to the camera stood elsewhere. Meshes whose box a
  constraint carries (their root bone, or what it hangs from, moved by one) now keep their own box, and while the kit
  records, N4N0's animator makes its bounds 10 km wide (`m_AABB` extents 5000, 2 when off), so VRChat's camera is
  always inside them; in a recording of 2026-10-28, none of the 1137 frames without the avatar in view had a strip.
- **N4N0's camera rig hangs from the hips** (contracts' `Docs/rig-frames.md`). Its Parent Constraint's first source was
  the world origin, a source without a transform, which VRChat leaves out of an upload: the animator's offsets then
  moved the rig from the hips, 5 to 33 m from the camera, and most of a recording's six-view moments gave nothing. The
  constraint now has the hips as its one source (set as the avatar is built); `N4N0/Capture/RigX`, `RigY`, `RigZ` and
  `RigYaw` are offsets from them (Orbiters - N4N0 reads where the hips are from the skeleton band), zero while
  `N4N0/Capture/Follow` is off; the "Capture follow" layer is gone. Takes a new N4N0 from the gallery and an upload.

- **A variant never changes the files of another.** A variant's folder was named by its JSON and its files' sizes, so a
  second variant with the same JSON and same-sized pictures or FBX wrote its bytes over the first one's: earlier items
  and their Undo steps showed the new ones. The folder is now named by the variant's record (id, author, published hash,
  thumbnail) and the SHA-256 of every file it names (`ItemParts.VariantIdentity`), and files already there are taken as
  they are: a material is reused only when it is the very same material with the same record, else the new one gets its
  own file beside it (`… 1.mat`), a baked mesh already saved is kept (`ModelMesh`), a record already written leaves its
  `.meta` alone, and an FBX already imported for variants is not imported again (`ImportModel`). An apply that fails or
  is cancelled leaves only new files, which go once nothing uses them.
- **Cancelling and failing apply nothing.** `ItemParts.ApplyAsync` checks its cancellation before it starts and between
  its steps (a values or model part without a renderer applied even when cancelled), and a change that throws while the
  item changes takes back the changes made before it in the same Undo step.
- **One apply at a time per item.** `ItemParts.ApplyAsync` waits for the item's apply before it (a card's choice, an
  update's carry, another part's choice) to finish: a renderer draws every part of the item from the choices it reads as
  it starts, so two parts chosen together no longer overwrite each other's choice.
- **An update takes its options first, then its parts.** `AttachmentHooks.CarryOptions` sets the new copy's card options
  before the registered carries (its parts' variants) run: an option can redraw the parts (N4N0's thumbnail size).
- **Model variants under scale and mirroring.** Baking a variant object's transform (`ModelMesh`) turned normals and
  shape normals by the rotation alone; they now go by the inverse transpose (right under non-uniform scale), tangents as
  directions, and a mirroring transform also turns the triangles around and flips the tangents' handedness, so faces
  still face out (`ItemParts.BakeTransform`). Folders made before keep what they hold: the new bake gets new folders.
- **Checked redirects and a byte budget for downloads.** `OrbitersTransfer.DownloadFileAsync` follows redirects one hop
  at a time, each to HTTPS or to this computer only (never from HTTPS down to plain HTTP elsewhere, where a signed
  storage URL would travel in the clear), at most five, and the account token only goes to the first. New
  `expectedBytes` (the size Orbiters published: it must be exactly that) and `maxBytes` stop a download as soon as it
  announces or brings more, instead of filling the disk before a check (`Result.TooLarge`; not retried).
  `PartVariant.ReadZipFile` refuses a variant file larger than a variant zip may be before reading it.
- **Uploads prepare their body off the editor thread.** `UploadMultipartAsync` writes the multipart file on a worker
  thread: a 64 MB package no longer freezes the editor before the upload starts.
- **Import settings count as changes.** A `.unitypackage` entry with the bytes the project has but other import settings
  (normal map, rig, texture size, user data) replaces those settings: `UnityPackagePreview` lists it under `Replaced`
  (`Change.SettingsOnly`), so the conflicts question asks. Lines Unity rewrites without changing the import
  (`timeCreated`, `licenseType`, line ends) don't count (`UnityPackageFiles.ImportSettingsHash`).
- **Every asset kind counts as a user.** `ProjectReferences.ScanAsync` reads every asset under Assets/ but pictures,
  sounds, scripts and plain data, instead of a list of types: a clip only an override controller uses (or a sprite
  atlas, a shader include…) no longer looks unused to My Avatar's Cleanup and generated-file sweeps.
- **Dependency plans are solved, not guessed.** `VpmDependencyPlan.Resolve` searches the versions (newest first, the
  installed one first when it fits) and goes back to an older version when the newest leaves another package without
  one, follows the dependencies of packages the project keeps (a kept package's missing dependency is installed), and
  makes a version it installs fit what the project's other installed packages ask of it (the plan names them). Steps
  come dependencies first. A long chain no longer stops after 32 rounds while saying it can be applied; a search
  without an answer stops after 20,000 tries and names the package it could not choose. Packages Orbiters does not
  curate offer every version the VPM repositories have, not only the newest, and an applied plan is checked against what
  VPM installed. `IVpmCatalog` has `InstalledDependencies` and `InstalledPackages`.
- **Collapsed triangles have a nearest point.** `MeshBvh.ClosestPointOnTriangle` gave NaN for a triangle with two
  corners at one place, and a wrong edge for one with its corners on a line; such triangles now give the nearest point
  of their edges. Other triangles give exactly the answers they gave.
- **Faster raycasts and welds.** `MeshBvh.Raycast` searches the child box the ray enters first and skips boxes entered
  past the best hit (about 1.3x faster on a 240k-triangle mesh, the same hits). Welding by normal compares a vertex with
  a group's distinct normals, not every member: 8,000 coincident vertices weld in 1 ms instead of 90 ms, with the same
  groups.

## 0.4.8 — 2026-10-26

- **Pictures at the mesh's own scale**: skinned meshes scaled on their object (N4N0's ball) were pictured 1/scale too
  large, so Mixer's Hierarchy showed an avatar root as N4N0's sphere; ReFit's relevance and bounds measure bone-less
  renderers at their scale too.
- **Never refit**: `OrbitersAttachment.neverRefit` (from the creator's gallery setup, or the Inspector) and props the
  Toolkit fits itself (N4N0, the drawing pen, the hand screen) never get a fit question (`FitCheck.NeverRefit`).
- **Stay there** (N4N0 › Light › Stay there, `N4N0/Light/Stay`, one synced bit, not saved): N4N0 and its light stay
  where they are in the world, a steady light, until it is turned off. N4N0 hangs from a stay frame under the head
  (`Head/Stay`, a VRC Parent Constraint on the head that the light's animator layer freezes to the world).
- **N4N0 stays upright**: a VRC Rotation Constraint turns N4N0 with its stay frame, whatever way the swinging tether
  tilts its tip, so it no longer nods as its owner walks.
- **Expressions without clipping**: each expression has in-between frames at 25, 50 and 75 % that follow the sphere a
  little above it, and N4N0's states change one expression at a time (each state has an intro: the old expression
  blends out, then the new one ramps in), so the face's patterns never cut through the ball on their way. Listening no
  longer blinks.
- **N4N0's folder icon**: the N4N0 folder in the expressions menu shows the N4N0 mark in its aqua-to-lime gradient
  (`N4N0 icon.png` in N4N0's folder).
- **Screen version 9**: the Music page's timeline (16 segments lit to where the track is; tap or drag along it to move
  in the track) and Take back card on the Results and Music pages while the link card is out (Orbiters - N4N0 0.3.2);
  the screen's back shows N4N0's face logo. N4N0's language files have the new text (`card.takeBack`).
- **Full pictures' diagnostics**: with Orbiters - N4N0's N4N0 › Testing › Picture diagnostics on, the screen (which
  also reads CRT A now) frames each picture in the colour of why it shows what it shows and draws the textures' state
  in a row of cells at its bottom left (contracts `Docs/n4n0-picture.md`, Diagnostics). A picture shows once CRT B ran:
  B's heartbeat is no longer compared with the screen's clock (Custom Render Texture updates and cameras need not share
  `_Time`).
- N4N0's options folder is `Menu 16`, its screen revision 13.

## 0.4.7 — 2026-10-26

- **VRCFury 1.1434**: VRCFury now builds controllers that reuse the avatar's own clips, blend trees and masks where it
  changed nothing; a build step right after it (`VrcFuryBuiltAnimations`, order -9999) copies them into its
  controllers, so the build steps after it (blendshape links, face tracking, ReFit, MCB) never edit project assets.
  Hidden builds run each VRCFury step inside its build context (`VrcFury.BuildContext`, `VrcFury.RunMain` for direct
  callers), and Armature Link targets fall back to related bones and resolve offsets from the avatar root as VRCFury
  does. Needs VRCFury 1.1434 or later where VRCFury is installed.
- **N4N0's new look** (`N4N0Installer.Model`): a black sphere with white patterns, its face on the front (two wide eyes
  wrapping round its sides and a small mouth) and the N4N0 mark under a triangle's three corners on the back. Its
  expressions are the model's blendshapes (Surprised, Annoyed, Happy, Thinking, Sleeping, Blink, Talk), which N4N0's
  states set: it blinks now and then, its mouth moves while it talks, its eyes widen with its owner's voice while it
  listens; everyone sees it face ahead, its owner sees it turn to them. One VRChat/Mobile/Standard Lite material (two
  4 × 4 pictures: a dark shell, white patterns that glow alone), the same mesh and material for the phone N4N0, about
  1,600 triangles; the Light option tints the patterns' glow, annoyed turns it red. The shader-drawn sphere and the
  phones' face picture are gone.
- **Customizable parts** (`ItemParts`): a creator's `<Prefab>.parts.json` beside the prefab names parts others may make
  variants of (values on materials, a model, texts), each limited to the files the creator allows (pictures, one FBX,
  JSON; never scripts); variants are checked, applied in place with Undo, kept on the item and through gallery updates
  (see Orbiters' documentation, "Customizable parts and variants"). N4N0 has three: its menu theme, its model and its
  language (English, French, Spanish, Portuguese, Japanese), its menu pages drawn by Orbiters - N4N0 for the item's
  theme and language. The card's Look option is gone: Customize › Menu theme replaces it.
- **N4N0's pointers ride the hands**: each pointer is held to the hand bone where the index fingertip is with the
  finger straight, so curling the index to pull a trigger no longer moves it.
- **N4N0's menu glides back lazily**: out of sight for 0.4 s, it glides (0.5 s) to where its owner looked as it set
  off, a point that stays put in the world, and stays there; out of sight a moment more, it glides again. It never
  rides the head any more.
- **Out of recordings and 3D pictures**: while N4N0's capture kit records (`N4N0/Capture/Record`), its owner's client
  hides N4N0's screen, handle, link card, text panel and desktop dot, and shows them again after, the menu left open.
- **N4N0's full pictures** (screen version 8; Orbiters contracts, `Docs/n4n0-picture.md`): the screen shows the
  pictures Orbiters - N4N0 sends at the size of their place (the results' thumbnails at 128 × 72, the music's art and
  the link card's picture at 256 × 144) over the small thumbnails they belong to, for everyone once they arrived: the
  owner's first, through 64 local float parameters over OSC (`N4N0/Picture/Value0` to `Value63` and
  `N4N0/Picture/Send`, unsynced and unsaved: no synced bit), everyone else's through the text channel (pointers 188 to
  251, with 8 or 16 text slots; with 4 they reach their owner only). N4N0 carries a bridge renderer under its head
  (`Head/Pictures`, on only while chunks flow: it writes them into a keyed slot of the frame, a GrabPass before and
  after) and two Custom Render Textures in its screen folder: CRT A (512 × 256) keeps each picture's stream and decodes
  one picture at a time, CRT B (512 × 290) keeps the decoded pictures with their signatures and a heartbeat. Their
  shaders are written from the contracts' `OrbitersPicture.cginc`, every chunk value in a register of its own
  (`N4N0PicturesHook` gives the bridge the screen's own folder before each upload). A picture shows only over the
  thumbnail whose first 8 bytes it carries, while CRT B is alive, and while a screen pixel spans under two of its
  texels; the thumbnail shows otherwise. Tests: `N4N0PictureTests` (a contracts vector's chunks through the bridge and
  both CRTs' shaders into CRT B, pixel for pixel).
- N4N0's options folder is `Menu 15`, its screen revision 11.

## 0.4.6 — 2026-10-26

- **N4N0's capture kit and camera rig** (`N4N0Installer.Capture`; Orbiters contracts 0.7.0, `Docs/rig-frames.md`,
  N4N0's capture kit): what lets Orbiters - N4N0 record a VRChat world through VRChat's camera (3D pictures,
  recordings) is part of N4N0 now, instead of Mixer's "Orbiters Capture Kit" with its own Action Menu toggles. N4N0
  carries the rig (six square 90° cameras into 512² HDR render textures, and the renderer of their rig frames) and the
  kit's renderer under `Capture`, beside `Shown` (hiding N4N0 leaves capture working); the kit's skinned helper mesh,
  one triangle per humanoid bone, is made for the avatar's armature as the avatar is built for upload
  (`N4N0CaptureHook`, after the platform's N4N0 is kept and before VRCFury; its files in
  `Assets/Orbiters/N4N0/Capture kit/<avatar>`), and phones' builds leave the capture part out. The contracts' shaders
  are copied into N4N0's folder under their own names (`Hidden/Orbiters/N4N0 Capture Kit`, `… Capture Rig`), their
  includes written into them. Orbiters - N4N0 drives them over OSC through local, unsynced, unsaved parameters (no
  synced bits): `N4N0/Capture/Record` (N4N0 › Record in the Action Menu sets it too), `N4N0/Capture/Depth`,
  `N4N0/Capture/Follow`, `N4N0/Capture/Rig`, `N4N0/Capture/RigX`, `RigY`, `RigZ`, `RigYaw`. While following, the rig
  stands at VRChat's camera (a VRChat Parent Constraint: the world origin's source, whose offsets the animator sets, or
  the hips'), and the kit's bounds, 4 m around the rig, go with it: the kit draws wherever the camera goes without
  bounds that rank the avatar "Very Poor". The rig's cameras and the kit draw on the wearer's client only (`IsLocal`).
  The six render textures count in VRChat's texture memory. N4N0 must be built again (a new gallery version) for
  avatars to get it; an avatar wearing Mixer's old kit should lose it.
- **N4N0 screen version 7** (revision 9, options folder `Menu 14`): in VR each index finger points at N4N0's menu with
  a beam and a dot the screen's own shader draws (`N4N0 Ray`). Two local contact senders per finger, its tip and a point
  0.3 m along it, are found by four receivers each, and Orbiters - N4N0 solves the ray, then presses with the trigger or
  a touch. Everyone else's index fingertips have four receivers of their own, so other players press by touching.
  VRChat's raycasts of versions 4 to 6 never met their own avatar. The menu stays where it is in the world and glides
  back before its owner's eyes only after 0.4 s out of their sight. Its handle is a pickup latched to the palm, as the
  Hand screen's is. Its size is the synced `N4N0/Screen/Size`, which Orbiters - N4N0 sets. N4N0 floats lazier and
  smoother.
- **N4N0's link card is an object of its own** (`N4N0Installer.Card`): Drop puts the card out (synced `N4N0/Card/Out`)
  in front of its owner, projected by N4N0's beam for 1.5 s. It then stays where it is in the world, apart from N4N0
  and the menu. Anyone's pickup grab moves it (its owner's hand latches it, `N4N0/Card/HeldLeft`/`HeldRight`), and
  grabbing it still copies its link. It draws with the screen's mesh and materials, with a memory of its own that
  every client writes from the text channel's blocks past the screen's (pointer 252 clears it). The screen is never
  the card any more: `N4N0/Screen/Drop` and pointer 253 are gone, and page 15 loses its countdown.
- **Toggles show the item's picture**: an accessory or piece of clothing whose creator gave it no menu toggle (no VRCFury
  Toggle or Full Controller, no Modular Avatar menu) gets Toolkit's toggle with the item's own picture as its menu
  icon, pictured once it is fitted with the renderer My Avatar's list and Mixer's Hierarchy use (transparent
  background, `AttachmentIcons`, `Assets/Orbiters/Accessory Icons/<avatar>/<item>.png`, 128 px). Each install, update
  or reinstall makes its picture; removing the item sweeps it. Items installed before keep the white dot until they
  are installed again or updated.
- **Faster avatar builds**: Unity rebuilds a whole animator controller whenever one of its states, transitions, masks or
  clips changes, so edits to big controllers (VRCFury's FX) cost seconds each. `ControllerEdits.Batch` gives the
  layers a stand-in state machine and no mask while edits run, then puts them back with one rebuild each, around the
  build's path rewrites (`AttachmentAnimationBuild`), short names, merged meshes' shape curves, blendshape links and My
  Avatar's texture swaps. The build changes the controllers VRCFury made for the build copy in place (so VRCFury's
  parameter compressor no longer copies the whole FX), copies clips without walking every key, and writes its cache
  once at the end. MasculineCanine's build steps went from 948 s to 113-213 s. New: `ControllerEdits`,
  `AttachmentAnimationBuild.Save`/`Edits`, `AttachmentIcons`, `ModelThumbnails.Picture` and `VrcFury.IWriter.Icon`.

## 0.4.5 — 2026-10-25

- **Sign in without a code**: one **Sign in** button opens Orbiters in the browser, where **Connect** (after signing in
  with Discord or Telegram if needed) hands the tool its credential through a listener on this computer's loopback
  (`OrbitersBrowserLogin.Callback`: a port the system picks and a random path); the tool trades that one-time code,
  with the secret only it holds, for its credential. No code to type, and a link someone else sends connects nothing.
  Needs the Orbiters server's new sign-in; older Toolkit versions can no longer sign in once it is live.
- **N4N0's menu looks projected and follows its owner**, as N4N0's speech panel does: the page's dark card is a tinted,
  see-through plate with a bright edge, a glow past it, a light from the top and faint scan lines, front and back,
  and N4N0's beam reaches its corners (a second part of the now skinned screen, `N4N0Beam`). It no longer freezes in
  the world: it hangs from a PhysBone swing rooted at the eyes (`Head/Screen swing`), lagging behind the head and
  the avatar's turns and settling in front of them. The retro look keeps its own tube.
- **Link cards** (`N4N0Installer.Card`): Orbiters - N4N0 drops the screen in the world with a link on it; it stays
  where it is for its owner while `N4N0/Screen/Drop` is on, even in VR without Replace and through Menu off, and for
  everyone else from text pointer 253 until 254. Meanwhile it carries an `N4N0Card` contact sender, which every
  N4N0's hand receivers feel (`N4N0/Card/TouchL`, `TouchR`, local): a grab copies the link. Screen blocks now stay
  below pointer 253.
- **Screen version 5**: the seven-tile Home (with States), the States page and the link card's page, from
  Orbiters - N4N0's new pictures (16 page slices). Screen files revision 7, options files in `N4N0/Menu 12`. An N4N0
  built before this version must be updated as a whole (My Avatar) before its options change.
- **N4N0 on Quest** (`N4N0Installer.Mobile`): every N4N0 built from now on carries a mobile N4N0 beside the PC one
  (`Mobile`, off in the editor), and a build step before VRCFury (`N4N0PlatformHook`) keeps it in Android and iOS builds
  and the PC N4N0 in PC builds, which stay as before: one avatar uploads to both. The mobile N4N0 is one skinned sphere
  (384 triangles, one bone) with one `VRChat/Mobile/Toon Standard` material. Its face comes from `N4N0 faces.png`
  (3 × 3 cells of 256², drawn from the N4N0 shader's eyes; the animator moves the texture's offset with `N4N0/State`,
  and Idle, Listening and Talking blink); it glows, bobs and hops as the PC N4N0 does, takes the Light option's colour
  at its brightness (green while off, red while annoyed), follows the head without the tether (no PhysBone), looks at
  its owner on their own client and ahead for everyone else, and its owner touches it (`N4N0/Touch`, local). A mobile
  build drops the PC controller but keeps N4N0's parameters and menu in the same order, so synced parameters line up
  between platforms, and adds `N4N0/Mobile/Version` (local, 1), which tells Orbiters - N4N0 that it drives the mobile
  N4N0. On its own it is Excellent on Quest; it costs an avatar one material slot and one skinned mesh, no PhysBone and
  no counted contact. No screen or text on phones yet.

## 0.4.4 — 2026-10-24

- N4N0's Menu toggle has the last word on its owner's screen: turning it off closes the screen and clears
  `N4N0/Screen/Open` (a parameter driver), also when Orbiters - N4N0 opened it and then quit or froze, where the screen
  stayed open and answered nothing. A screen the desktop opened with Menu off closes with Menu on, then off. Options
  files in `N4N0/Menu 11`: an N4N0 built with this version, or one whose options change, gets the fix.
- **Item settings** (`ItemSettings`): a creator's asset gets settings on its card, like N4N0's, from a file named like
  its prefab with `.settings.json` beside it (`Jacket.prefab`, `Jacket.settings.json`). A setting is a switch or a
  choice; an option shows or hides the item's objects (it hides what the setting's other options show), puts
  materials in renderer slots and sets blendshapes, with a picture if it has one. What holds is read back from the
  item, an update keeps it (matched by label), and `ItemSettings.Read` checks a file against its prefab. Orbiters'
  documentation: Item settings.

## 0.4.3 — 2026-10-24

- **N4N0** is the companion's new name in everything the Toolkit puts in a project or on an avatar: the prefab and its
  object, files and folders (`Assets/Orbiters/N4N0/…`), shaders, menu and parameters (`N4N0/…`), contact tags, screen
  pictures and texts. Orbiters desktop is Orbiters - N4N0, and texts name the Mixer console, Mixer Git and Avatar Gizmos
  (were the Logger, Unit Git and XRay Gizmos). The code kept its former names (its source files and types took N4N0's
  later); the sphere on the tether's tip is `Ball`. An avatar with the companion under its former name needs N4N0
  installed again.
- **Colour thumbnails** on N4N0's projected screen (contracts 0.6.0): 64 × 36 pictures, blurred as their first layer
  arrives and sharper with each next one, decoded by straight-line shader code generated from `N4N0Thumbnail.json`
  (about 0.4 ms per million pixels at 128 bytes on an RTX 4080). A **Thumbnail size** option on N4N0's card picks
  72 bytes (as before) or 128 (sharper, slower to arrive, with 8 text slots or more).
- A **Light** option on N4N0's card: a point light under it in eight colours at a synced level, N4N0 › Light in the
  menu (17 synced bits; any light makes the avatar's PC performance rank Poor, and Quest leaves it out). **Screen
  version 3** adds the six-tile Home and the Music and Light pages.
- N4N0's screen shows its **back** from behind, mirrors included, and elements Orbiters - N4N0 greys out fade into the
  card. A **Look** option gives the screen a **retro** look: a cassette-futurism terminal with its own pages, a phosphor
  palette, hover outlines, inverted presses, bracketed choices and thumbnails as dithered green dots; the option shows a
  picture of each look on the card (`AttachmentOption.ChoicePictures`).
- N4N0's screen **points with rays** in VR (screen version 4): a VRChat raycast from each index fingertip meets the
  screen, its owner sees a beam and a bead, and a fingertip within 2.1 cm presses (owner only, while it is open).
  Shared files in `N4N0/Screen 6`, options in `N4N0/Menu 10`.
- **Stick to the skin** (`OrbitersAttachment.stickToSkin`, `SkinStick`): a small accessory on the skin follows the skin
  under it, through one VRChat Parent Constraint on the bones there, and the body's blendshapes there.
- `WorkingMeshes`: a tool editing a working copy of a mesh (Mixer) names the original, so the base fingerprint reads the
  original model while a session edits the body.

## 0.4.2 — 2026-10-21

- **N4N0**, the Orbiters companion (`N4N0Installer.CreatePrefab(folder, textSync)`, Orbiters contracts' Docs/n4n0.md): a
  small glowing sphere in Orbiters green with simple eyes that floats beside its owner's head, lazily and with a spring (a
  two-link PhysBone tether anyone can grab and let spring back), and the text panel it projects in front of its owner.
  Orbiters desktop drives it over OSC: `N4N0/State` shows what it is doing (idle with a slow bob and blinks, listening
  brighter with wide eyes glowing up with its owner's voice, thinking with lidded eyes and a dashed ring turning around
  it, talking with the projector beam to the panel, asleep dim with closed eyes, happy arches, annoyed red slits,
  surprised round eyes and a hop: one shader, the eyes morph from state to state), and the panel shows 4 rows of 32
  glyphs sent a block of 4, 8 or 16 cells at a time (`N4N0/Text/Pointer`, `N4N0/Text/Sync*`, KillFrenzy Avatar Text's
  protocol: pointer 255 clears, the cells stay). Its owner talks to it by holding the menu's Talk button (`N4N0/Talk`) or
  touching it (`N4N0/Touch`, their own hands, on their client only). Every parameter is global in its VRCFury Full
  Controller, so OSC finds them by the contract's names; synced bits 1 + 8 + 1 + 8 + 8 per sync value (82 with 8).
  The cells are kept by one direct blend tree (Write Defaults on, as VRCFury keeps it), whatever the avatar's Write
  Defaults: VRCFury turns a Full Controller's layers to the avatar's setting, which would wipe cells kept with Write
  Defaults off. The panel is only as large as its text (a dark plate with a green edge, white glyphs with a dark outline),
  sits low and to the N4N0's side of its owner's view, out of its middle and below the face as people in front see it,
  reads the right way round from behind and in mirrors, and grows for viewers further away about its corner nearest the
  face. Its atlas (255 glyphs: ASCII, Western European accents, Russian Cyrillic, symbols; drawn by the contracts' tool
  from Cascadia Mono and Noto Sans JP) and both shaders are copied into the prop's folder; `Bind` fits it to the avatar's
  head bone, its facing and its eye height. The text shader derives from KillFrenzy Avatar Text's (MIT), see
  `Editor/THIRD_PARTY_NOTICES.md`.
- **N4N0's text slots on an avatar** (`N4N0Installer.SetTextSync`, `TextSyncOf`): a placed N4N0 switches between 4 and
  8 text sync values (50 or 82 synced bits; a full panel in about 10 or 5 s). Its VRCFury Full Controller takes the
  controller and parameters made once for that number in `Assets/Orbiters/N4N0/Text slots N` and its global
  parameters follow, with Undo; the N4N0's own files (a gallery's) stay as they are.
- **N4N0's Walk boost radial** (`N4N0Installer.SetOptions(n4n0, textSync, walkBoost)`, `OptionsOf`): an option on the N4N0's
  card adds N4N0 › Walk boost to its menu (`N4N0/WalkBoost`, a local saved float, no synced bits), which sets Orbiters
  desktop's walk boost. Each choice of text slots and radial has its shared controller, parameters and menu in
  `Assets/Orbiters/N4N0/Text slots N[ + walk boost]`.
- **N4N0's 3D picture button** (`N4N0/Photo3D`, local): N4N0 › 3D picture asks Orbiters desktop to record a second of
  VRChat's camera swinging around its subject and reconstruct it.
- **N4N0 › Call** (`N4N0/Call/Menu`, `Pick`, `Go`, `End`, all local): the contacts on the panel, a radial choosing one, call
  or answer, decline or hang up, for Orbiters desktop's calls (contracts `Docs/n4n0-calls.md`). N4N0s switched after this get
  their options' files in `Assets/Orbiters/N4N0/Menu 3/` (earlier ones keep theirs).
- **N4N0's projected screen** (on every N4N0; contracts Docs/n4n0.md, Screen): N4N0's menu (fast walk, YouTube, calls, a
  3D picture) opens on a screen in front of its owner in VRChat's desktop mode (`VRMode` 0) and, in VR, with "Replace
  Orbiters overlay" on the N4N0's card (`N4N0Installer.SetOptions(n4n0, textSync, walkBoost, replace)`: the local
  `N4N0/Screen/Replace`'s default, never saved); in VR without it the animator keeps the screen closed and Orbiters
  desktop's SteamVR overlay shows the menu. It shows the page pictures Orbiters
  desktop draws (`N4N0ScreenPages.png.bytes`, `N4N0ScreenLayout.png.bytes`, from `orbiters-desktop`'s menu pages option, `N4N0Installer.MenuPagesOption`) and draws
  over them what the desktop sends: texts, black and white thumbnails, hovered, pressed, chosen and hidden buttons. Its
  744 bytes of memory sit two to an animated parameter, written for its owner through local parameters (16 a block)
  and for everyone else through the text panel's synced channel (no synced bits of its own). It appears 42 cm before
  the eyes and stays frozen in the world while open; eight local contact receivers (four per index finger, not
  counted in VRChat's performance rank) tell the desktop where a finger touches it. A new N4N0's screen files are in
  its own folder; an N4N0 made without a screen gets one (files shared in `Assets/Orbiters/N4N0/Screen 2/`) when its
  options change; options' files are now in `Assets/Orbiters/N4N0/Menu 7/`. Avatar manifests give its `screen` version.
- **N4N0's menu in desktop mode**: look at a button and left-click, as VRChat's own desktop menus work. Two local
  contact senders on the head bone (the eyes and a point 38 cm ahead on the line of sight, `N4N0Eye`/`N4N0Gaze`) and
  four receivers each on the screen (`N4N0/Screen/Eye*`, `N4N0/Screen/Gaze*`) tell Orbiters desktop the line of sight;
  a small dot shows where it points while the menu is open (its owner only, desktop mode only). Local contacts: nothing
  in VRChat's performance rank.
- **N4N0's options survive an upload**: VRCFury reverts every override of its components in a prefab instance when an
  upload starts, so the options set on a placed N4N0 (text slots, walk boost, Replace Orbiters overlay) came back off
  after each upload. `SetOptions` now replaces the prefab's Full Controller by a copy of the N4N0's own (the prefab's
  removed, an override VRCFury keeps). `AttachmentHooks.CarryOptions(from, to)` sets a placed prop's options as an
  older copy's are, by label and choice.
- **N4N0's text no longer comes out scrambled** (`N4N0Installer.ValueLag`): VRChat could apply the sync values a frame
  before the pointer sent with them, so each block of the panel was written with the next one's letters (chunks of
  text in the wrong places). The panel reads the values two updates after the pointer (three against one), and
  everyone else's screen reads its bytes from those late values too. Orbiters desktop also never changes a pointer and
  its values in one step any more. The 3D picture page's cube no longer overlaps the 10 s timer button.
- **N4N0 › Menu** (`N4N0/Menu`, local, no synced bits): a toggle that opens N4N0's menu directly (the projected screen
  when the N4N0 has one, else Orbiters desktop's SteamVR overlay), where the other triggers (the binding, the wake word,
  a hand on the N4N0) all go through Orbiters desktop. With the screen, the owner's screen shows the moment it is on: a
  screen that stays blank says the desktop does not answer. Options' files in `Assets/Orbiters/N4N0/Menu 6/`.
- **Attachment options** (`AttachmentHooks.RegisterOptions`, `Options`, `AttachmentOption`): a prop offers a few
  settings once it is on an avatar, which tools show on its card (N4N0's text slots in My Avatar).
- `AvatarObjectUpdate` / `IAvatarObjectUpdates` (`AvatarObjectTools.RegisterUpdates`, `UpdateOf`): a tool tells views of
  an avatar's objects (Mixer's Hierarchy) that a newer version waits for one of them (My Avatar's gallery items, MCB's
  custom base), how its update is going, and starts it as its own Update button does.
- **Avatar manifests** for Orbiters desktop (`AvatarManifestExporter`, Docs/avatar-manifest.md): while the VRChat SDK
  builds an avatar for Windows (Build & Test or an upload), after every other build step, the Toolkit writes
  `%LOCALAPPDATA%\Orbiters\Avatars\<blueprint id>.json`: the expression parameters with their final names (VRCFury's
  VF##_ ones), every control of the menu by its labels (each submenu once, rich text removed), what each sets, and tags
  from the words of labels, folders and parameter names in English, French, Spanish, German and Japanese (clothing,
  accessory, hair, body, face, nsfw kept to plain words, pose, emote, locomotion, prop, effect, system, N4N0), and the N4N0
  prop's text sync count. A Build & Test build also writes it as `local_sdk_<avatar name>-<hash>.json`: as in contracts
  0.4.0, a name whose id had characters other than letters, digits, _ and - replaced ends with the FNV-1a hash of the
  id, so avatars named "ネコ" and "イヌ" get files of their own and Orbiters desktop finds the one VRChat loaded. An avatar
  that only gets its id at upload gets its file when the upload succeeds. Never stops or slows a build: problems are
  said in the Console. Android and iOS builds, Play Mode and hidden builds (`HiddenAvatarBuild` leaves it out) write
  nothing.
- `VrcFury.IWriter.FullController` takes global parameters (VRCFury's `AddGlobalParam`): they keep their names in the
  avatar. `HeldPropRig.Install` passes them on; `HeldPropRig.Parameter` makes ints, floats, saved and defaults too;
  `CopyFile` copies a binary template (a picture) into a prop's folder; `Quiet` is shared by the glowing props.
- `VrcParameters.OscDriven` counts `N4N0/…`: optimizers leave N4N0's parameters alone.
- `Editor/THIRD_PARTY_NOTICES.md` lists what ships with the Toolkit under its own license: Meshia Mesh Simplification
  (AlterMesh), KillFrenzy Avatar Text (N4N0's text shader) and the fonts drawn into N4N0's glyph atlas.

## 0.4.1 — 2026-10-21

- `VirtualList.SpanOf`: an item may take several rows' height (positions, scrolling and `Reveal` count rows; `TopOf`
  and `HeightOf` say where an item is). Without it the list behaves as before.
- `AvatarObjectTools` / `IAvatarObjectTool`: avatar tools (My Avatar) offer drops on an avatar root and the ReFit question
  of an item they added to views that are not their own, such as Mixer's Hierarchy.
- `VRChatLogo.Create()`: VRChat's logo (36 × 18 points, rasterized from VRChat's SVG at 1× and 2×, so it stays smooth
  where vectors or a shrunk image were jagged), to mark VRChat avatars.
- `ModelThumbnails.Get(root, key, transparent: true)`: pictures without a background, the model's alpha worked out from
  a render over black and one over white (avatar shaders' own alpha is never read). `keepOnDisk: false` keeps a picture
  for the session only (keys made of instance ids), `Release` frees one whose key changed, `HasFailed` tells a picture
  that cannot be made from one still waiting. Pictures are freed before script reloads, and those on the disk unused for
  30 days are deleted. A picture no longer destroys a renderer's own in-memory mesh (Mixer's working mesh was), nor
  changes a mesh's bounds.
- `SafePaths.ReplaceFile`: writes a small text file through a temporary file replaced in one step, so a crash mid-write
  leaves the previous file whole.
- `AvatarMeshEdits.LiveEditing` / `IsLiveEditing(root)`: tools say when they edit an avatar's meshes live (Mixer's
  sculpt and paint modes), and work that reads those meshes and can wait (My Avatar's optimization estimate) waits.
  Asking allocates nothing.
- `MeshBvh` queries (rays, spheres, closest points) walk the tree with a stack on the call's frame: no garbage per
  pointer move.
- Polygon edges show on the surface that is seen only (depth-tested): the back of the mesh and hidden parts no longer
  show through.
- `IconGlyph` gains Target, Clock, Sort, UnfoldAll, FoldAll, Star and StarFilled (Mixer's Project window).
- `SearchPattern`: what a search field asks for, a piece of text or a .NET regular expression, with an optional match
  case, as the Logger's search does (an invalid expression matches everything and says why). Mixer's search fields use it.
  An expression that times out on one value (nested repeats such as `(a+)+`) matches nothing more and says so
  (`TooSlow`): a long list costs one timeout, not one per item.
- Avatar Gizmos sit at the right end of the Scene view's top toolbar by default (a Scene view that already placed them
  keeps its place).
- `MeshBvh.RefitVertices` and `RefitTriangles` mark the triangles and nodes they visit instead of filling sets, and
  refit the whole tree in one pass when a quarter of it moved: a sculpt step over tens of thousands of vertices refits
  in about a millisecond.
- The hand screen is where its owner put it for everyone. Until now each guest worked out again on their own how it was held, from their copy of the owner's wrists as each grab reached them: the wrists' turn, the least exact part of a remote pose and multiplied by the screen's width, left every guest a different screen, and each grab added to it. Now a handle in a hand follows a frame at the middle of the palm that faces the owner's head and never turns with the wrist: held in both hands, each handle sits on its palm (everyone sees the screen exactly between the owner's hands, a guest who came late too); carried in one hand, the screen keeps where it was taken from, facing its owner, and turning the wrist no longer tilts it. Held from behind (crossed) it shows its back. Hand screens added before this version must be added again (the gallery's next release).
- FBX export: `FbxExport.Write` writes Unity meshes, skinned or not, to a binary FBX that Unity's importer and Blender read back as they were (Y up, metres). The renderer, its bones and the objects above them are written under the export root (bones as LimbNodes, the objects above them as Nulls), with normals, every UV set, colours, a material per submesh with its main texture linked, a skin cluster per weighted bone and a bind pose that gives back the mesh's bind poses, and blendshapes with their weights and in-between frames. Vertices Unity split are welded again where their place, weights and shapes agree; the file is written through a temporary file. `FbxExportMesh.Baked` applies blendshapes at their weight, as the renderer shows them (Clamp BlendShapes included), and leaves them out. An export never writes over a file the exported meshes, their bones or the rest of their avatar come from (the avatar's model, an outfit's FBX, the original of a refit, `FbxExportMesh.Sources`): it asks for another name instead. What a file can't hold is said with the warnings: a UV set's third and fourth values, a submesh without faces (the material slots after it move up). **Export FBX…** on a SkinnedMeshRenderer's or MeshRenderer's context menu exports it as it shows; `FbxExportDialog` saves where the user picks (the last folder by default), then imports and pings a file inside Assets or reveals one elsewhere.
- `RefitFbxExport` exports refitted meshes as they look fitted: the fit applied at the weight the renderer shows, the body's blendshapes kept, several meshes in one file with their shared armature, written at rest with the posing preview paused. A refit record's Inspector has **Export FBX…**; MCB, My Avatar and ReFit use the same export.
- Mesh polygon edges are drawn by the GPU: the Scene view cameras draw the selected skinned meshes a second time with a wireframe shader, so the edges follow the mesh as it shows (pose, blendshapes, Mixer's live sculpts and edits). There is no copy of the mesh, no hidden object under the avatar and no CPU work, and the Game view and builds never see them. The edges come back when another tool clears a Scene view camera's buffers. GPUs without geometry shaders (Metal) draw Unity's wireframe of the mesh as it shows instead.
- `XRayBonePickHandlers` lets a tool take the armature overlay's plain bone clicks (Mixer's Weight Paint sub-selects the bone instead of selecting it); the tool's picked bone is highlighted like a selected one. A weight paint overlay pinned by a tool switches to another bone of the same mesh by recolouring in place, without copying the mesh again.
- Live link: a connection counts only once it has sent a frame with the session's token. Strangers are never sent frames, goodbyes or the token, and are closed after 10 s; at most 16 connections can wait to prove themselves, and one more closes the oldest of them that has not sent the token, so strangers holding every place no longer keep Blender or Painter out. A client can ask Unity to prove it holds the token before sending it (frame type 0: an HMAC of its nonce and the port; Mixer's Blender add-on and My Avatar's Painter plugin do). Frames of a replaced or closed connection are dropped, a connection whose frames wait unhandled past a cap is read no further until the editor catches up, a frame check that fails closes only its connection, and endpoint files are written under a unique temporary name, still updated while a reader holds them open; a file that can't be written is said in the Console instead of stopping the link. What a connection has waiting is counted as it was read, so an `accept` check may let go of the payload it decoded. On single-client links with a closing type, the connection a newer one replaces gets its goodbye after what was queued for it (with the payload given as `replacedGoodbye`, so an app tells another client taking the link from Unity going away), then is closed, at the latest after 2 s.
- FBX: both binary readers refuse damaged files (record ends pointing backward or past their parent, nesting deeper than 64, lengths past the end, arrays announcing more than they hold or over 512 MB) instead of looping, overflowing the stack or filling the memory, and decode arrays straight into their typed arrays (about half the peak memory). A material slot past the model's materials and polygons (a damaged file) puts its polygons in the first slot instead of making billions of submeshes. `FbxModel` builds each model once under the first parent the file gives it, frees its meshes when building fails, and loads a skin without bones as a plain mesh. Record names over 255 bytes are refused when writing. TGA sizes are checked against the data before pixels are allocated; 32-bit TGAs that declare no alpha bits are opaque.
- Blender: finding Blender runs no executable on Windows or macOS (version resource, Info.plist; Linux asks once per session), release builds come before alpha, beta and RC builds, and quoted PATH entries, Steam installs known only to the registry and Blender.app are handled. `BlenderCli` quotes arguments by Windows' rules, and a job cancelled before it starts or stopped by a script reload still reports. On macOS, bringing Painter or Blender to the front no longer launches them.
- `SceneReference`: in Prefab Mode the prefab's objects answer first; names may contain "/"; instance IDs honour the scenes given. `MeshAssets.Replace` refuses meshes a model importer made, `Save` copies a mesh that is already an asset, `Clean` never gives ".", ".." or device names. Account pictures are freed before script reloads, updated in place, and a damaged cached picture is downloaded again.
- Avatar gizmos: the bone gizmo's and weight paint's hidden meshes and materials are destroyed with their objects (rebuilds, a deleted avatar or renderer, a closed scene, script reloads); nothing runs while the gizmos are off; the Avatar Gizmos window updates in place (no rebuild under a drag or on hover). Weight paint: the root bone shows its own weights, a mesh swapped under the overlay is followed and so are its blendshape weights, every influence counts, rigid meshes get a fallback bone, a pin without bones shows no weights and ends with its renderer. Moving a child bone rebuilds the bone gizmo, bone picking reads segments cached with it, and its pinned object survives script reloads. Hidden avatar copies (Painter bakes, builds) leave the gizmos' helpers out. `legacyPackages: ["orbiters.xraygizmos"]` makes VCC replace the former XRay Gizmos package with the Toolkit.
- `MeshAssets.Replace` writes the new mesh into the asset part by part (vertices, normals, tangents, colours, every UV
  set at its size, skin weights, bind poses, submeshes, blendshape frames, bounds): Unity's `CopySerialized`, used
  before, leaves a skinned mesh's vertices as they were, so Mixer's in-place commits of skinned meshes kept the old shape.
  A copy that fails puts the old mesh back instead of leaving the asset empty, and submeshes keep their base vertex (a
  16-bit mesh reaching vertices past 65535 no longer fails).
- `MeshNeighbors` welds a vertex only into a group whose normals agree with it; `MeshBvh.Mirrored` makes front-face rays and face normals right on mirrored meshes; `MeshNormals` keeps hard edges and touching sheets apart, turns tangents to the new normals and evaluates in-between frames.
- Issue reporting for every tool: `OrbitersIssueReporter.Register(new IssueReporterOptions { ToolName, SettingsKey, Namespaces, TestNamespaces, Feed, Endpoint, CanSend })` gives a tool its opt-in diagnostics (off by default, kept for every project on the computer; `SharedByDefault` makes them sent until the person turns them off, for a tool that tells the person so first, `HasChoice` saying whether they chose), the text its opt-in shows (`ConsentText`) and `Submit` for a tool's own logger. One Console listener from the editor's start: a log is one tool's at most (the code that logged it; for an exception the first code outside .NET and Unity it was thrown from; the Toolkit's code counts as its caller's), never a test's. Each report is masked before it is cut, with the rules of the Logger's anonymized reports: any Orbiters token, sign-in headers and cookies, VRChat cookies, API and license keys, passwords, e-mails (%40 too), VRChat ids, names tools quote, the signed-in member's name, user and computer names, folders of paths (file and line kept), links other than Orbiters' own. The same problem goes once an hour (script reloads and Play mode remember what went), a warning repeating an exception is folded into it, at most one report every 10 s and 60 a session for each tool; exceptions are sent as errors. Sharing turned off in another project stops an open editor before its next report. A long log is cut before masking at a space, else at a character no token holds, else before the token, never inside one.
- Kept fits work: the build's "ReFit fit: name" shapes are the difference between a kept fit and the worn one as they rest with their fit shape applied (`RefitRecords.FitShape`); every kept fit was an empty shape before. A kept fit skinned to another armature is left out with a warning, `UseFit` drops the body shrink planned under the fit worn before, and `RefitRecords.ReplaceMesh` gives a refitted renderer its own copy of its mesh (the record and the worn kept fit follow).
- Body shrinks apply only to the body mesh they were planned on, checked when the build starts, before other steps copy meshes: a shrink planned on another version of the body, or on a mesh since deleted, is left out with a warning, and two shrinks on one body both apply (only the first did). Two pieces of the same name each keep their shrink, and a clip animating several objects above the clothing sets the shrink only where all of them show it.
- Refit cache: entries are kept per engine version (`Assets/Orbiters/ReFit/Cache/<engine>/`); the entries of the engine's earlier versions and of the former flat layout go once the new version loads or stores a result (the meshes they point to stay, and so does any other asset kept in the cache folder). An engine can say what else it reads (`IRefitInputs`; ReFit reports the body shapes the outfit's toggles set), so editing a toggle refits again instead of bringing back the old mesh.
- `OriginalArmature` keeps the 32 most recent custom bases in Library and reads one again after its model file was reimported; an original that could not be read is not tried again (half a minute each) until a custom base changes, script reloads and Play mode included, the order of use is saved with the entries, and a broken entry no longer leaves a hidden armature behind.
- A refit record's restore also shows again the objects the refit hid, such as an old armature of a prefab it could not remove (`RefitTransformState.activeCaptured`/`active`), so its PhysBones and contacts work after any tool's reset. The original base preview (`RefitGhost`) is made of hidden copies of the original's objects and renderers instead of an instance of it: the open scene is no longer marked changed, and none of the original's scripts run.

## 0.4.0 — 2026-10-19

- Avatar gizmos are part of the Toolkit: the bones, weight paint, mesh edges and avatar budget overlays, their Scene toolbar and the Avatar Gizmos window (Tools › Orbiters › Avatar Gizmos) moved here from their former package, which no longer exists. Namespaces `Orbiters.Toolkit.XRay` and `Orbiters.Toolkit.Editor.XRay`; settings and overlay ids unchanged.
- Mesh editing primitives for Mixer and the other tools: `MeshNeighbors` (vertices welded by position, or also only where their normals agree and caller keys match, their edges and triangles), `MeshBvh` (triangles and vertices in a sphere, rays, closest points, partial refits), `MeshAssets` (meshes saved as native assets: `Save` writes a new file and never takes the place of another mesh's file of the same name, `Replace` updates an existing asset in place so what points at it follows), `VirtualList` (the Logger's list of pooled fixed-height rows).
- `BlenderInstalls` finds the Blender executables (moved from MCB; the chosen one is EditorPrefs `Orbiters.Blender.Executable`) and `BlenderCli` runs Blender without its window on a thread of its own, with a log file and the result back on the main thread.
- `LiveLinkJson` and `LiveLinkEndpointFile` for live links' JSON payloads and endpoint files.
- `SceneReference.Resolve` names a scene object the way MCP tools take it: an instance ID, or a hierarchy path (`Root/Child`, `Scene:Root/Child`), refusing a path several objects answer to.
- Icons: Sculpt, Weights, Armature, Join, Render, Blender, Hierarchy, Eye, EyeOff, Link, Undo, Redo, Layers, Search, Trash, Settings, Minus.
- The live link server writes on a thread per connection (a peer that is busy rendering or stopped at a breakpoint no longer freezes the editor; one that stops reading for 512 MB is cut off), keeps collapsed frames in their place among the others (positions sent before a whole mesh are handled before it), and on single-client links lets a new connection replace the current one only once it sent a frame with the session's token, announcing the replaced one's departure first. A wrong token now ends a connection before its payload is read.
- Weight paint with only a mesh selected shows a bone's weights instead of nothing: the bone it showed last, else the one weighing most on the mesh (`XRayWeightPaintService.MostWeightedBone`), and its status says how to pick another.
- The weight paint overlay no longer leaves its hidden copy of the mesh behind each time it is rebuilt (every bone switch kept one in memory until Unity restarted).
- `XRayWeightPaintService.Pin` shows the weight overlay for a renderer and bones (or per-vertex weights of a tool's own) whatever the selection, `Repaint` recolours it in place, `Unpin` lets the selection drive it again.

## 0.3.24 — 2026-10-18

- Body shrinks for refitted clothing: a refit record can keep skin of the body to move in while the clothing is worn
  (ReFit plans it from its motion check). At upload the body gets it as a blendshape on a copy of its mesh, on while the
  clothing shows: every animation turning the clothing or an object above it on or off sets it too. A new fit drops it.
- Kept fits: a refitted renderer can keep several fits (`RefitRecords.KeepFit`, `UseFit`, `RemoveKeptFit`). At upload
  each kept fit other than the worn one becomes a blendshape of the worn mesh, and VRCFury toggles under "Fits/piece"
  pick one at a time (`RefitKeptFitsBuild`). Fits kept for another custom base are dropped with it.
- `orbiters_editor_window` captures a hidden window a script opened with `EditorWindowHiddenHost.Open` and set up (a
  page in a given state) as it is, by its window ID, and leaves it open for the script.
- The original base shown to line clothing up before a refit (`RefitGhost`) finds its hips by name when its model has no
  humanoid avatar (MCB's Masculine Canine imports as Generic: the line-up did nothing), and gives its root (`Root`) to fit
  the clothing's armature onto.
- Clothing fitted onto an avatar on a custom base (`AttachmentFit.Fit`, My Avatar and gallery installs) goes onto the
  original base's armature, placed over the avatar's body (`OriginalArmature`), instead of the custom base's: a custom
  base can move its bones on the same body, and the Rexouium FishingOutfit sat 8 cm high on the Ultipaw (its hips, spine
  and legs stand 8 cm above the Masculine Canine's). Clothing made for the original stays where it is, fitted all the
  same so the build keeps its offsets from the avatar's bones (a creator's VRCFury link put them on the bones); clothing
  that matches the custom base's own armature is left alone. The original's armature is read once per custom base
  version (resolving the original can import its model, half a minute for a body with hundreds of blendshapes) and kept
  in `Library/Orbiters/original-armatures.json`.
- A hidden copy of an avatar (`HiddenAvatarCopy`) made from an object that is never saved (a tool's own hidden copy, like
  the bodies ReFit's replays pose) stays in its preview scene: it landed in the open scene and stayed there.
- Garments named in one word are recognized for coverage (`ClothingCoverage`): a joined name is the thing its last word
  names, so `FashionSuitJacket` is a jacket and `ShirtButton` still a button. Vests and waistcoats count too, fitted
  between the shirt and the jacket. The FashionSuit's pieces were none of them: refitted onto the Ultipaw, its jacket
  and trousers were never covered and the arms and calves came through.
- A refit can say the clothing was made for another body and resized onto the avatar (`RefitJob.MadeForAnotherBody`,
  `RefitBatch.MadeForAnotherBody`, part of the cache key; `ClothingCoverage.Resized` tells it from the recorded fit).

## 0.3.23 — 2026-10-16

- Clothing dropped on an avatar (My Avatar) is placed on its skeleton and left as it is, clipping included, for ReFit to
  fit with a refit shape. It is no longer pushed out of the body by the volume of its bones, which made it blocky and
  was never asked for. Clothing a drop fitted that way keeps its record: cancelling its fit puts its own mesh back.

## 0.3.22 — 2026-10-13

- **Build-copy optimization** (`Orbiters.Toolkit.Editor.VRChat.Optimization`), shared by My Avatar's Optimization
  section. Each step changes a build copy only, never edits a source asset, and returns what it changed:
  - `AvatarUsage`: what a built avatar animates (playable layers, Animator components and legacy Animation components,
    each read from the object its clips' paths start at: shown objects, switched components, moved transforms, swapped
    materials), which components point at what, its humanoid bones and the parameters its animators read
    (`ReadsInPlayableLayers`: only the playable layers get VRChat's parameters). Editor-only components don't count,
    unless the caller says so for an avatar not built yet, or they belong to an optimizer that builds later (Avatar
    Optimizer, d4rk Avatar Optimizer: `AvatarOptimizers`); anything near those is left alone (`Pending`), and
    `BlendShapePruning.Used` keeps every shape of a renderer holding one. Shared by the steps: `AlwaysShown`, `Driven`
    (PhysBone chains and what constraints move, `PhysBoneChain`, `ConstraintTargets`), `Animators` and `Clips`.
  - `ComponentCleanup`: objects that start hidden and that no animation shows, components that start disabled and that
    no animation turns on, PhysBones that move nothing (the branches they ignore still follow them), PhysBone colliders
    no PhysBone lists, PhysBones that stop following animations nothing plays on their bones, and end bones that become
    a PhysBone's endpoint position (not on a chain two PhysBones share).
  - `MeshOptimization.PruneBones` drops unweighted bones from a skinned mesh's bone list (VRChat ranks every listed
    bone); `MergeSlots` drops empty submeshes and merges the ones sharing an opaque or cutout material (one that blends
    keeps its slot, whatever its queue), unless an animation swaps the renderer's materials. Both leave a mesh weighted
    to bones it doesn't list alone, and indices past 65535 get a 32-bit index buffer.
  - `MeshMerge.MergeStill` merges the skinned meshes always shown into the one animations use, per group drawn the same
    way; a mesh bound in the same rest pose moves into its mesh space and shares its bones. Static props (mesh
    renderers always shown) join too, skinned to their own transform. A mesh whose materials have a property the merged
    renderer's animations set stays apart, and every mesh does when they set its own settings (shadows, probes);
    renderers a particle system emits from, or a build tool still works on, stay as they are. `MergeTogether` merges the
    skinned meshes every animation shows and hides together (the same toggle keys in every clip, the same state at
    rest); their animated blendshapes join the merged mesh and the build's copies of the animations move their curves
    onto it. A part Unity drew mirrored otherwise than the merged renderer (a prop scaled -1) keeps its faces outwards
    and its normal maps; normals, tangents and their blendshape offsets come out of the bones as before; the culling box
    is measured from each part's own box (hidden renderers included).
  - `MaterialCleanup` gives renderers copies of their materials without the textures their shader doesn't declare (the
    main texture stays, for VRChat's fallback shader), and (`MergeDuplicateTextures`) pointing at one texture where two
    are the same file imported the same way, package cache files included.
  - `MenuIcons.Shrink` copies the expression menus holding an icon larger than 64 px and points them at copies of the
    icons at 64 px at most, compressed for the platform (BC7, sides a multiple of 4; ASTC 6x6 on Android).
  - `ShortNames.Rename` gives objects and the parameters only animators use the shortest names, rewriting the build's
    copies of the animations (paths, masks, conditions, blend trees, parameter drivers, audio from its own animator),
    PhysBones and contacts. The humanoid model's bones, the root's `Body`, VRChat's parameters and the menu's (VRChat's
    default menu's without custom expressions) keep their names; no new name lands on a binding left dangling, and a
    step that fails puts back the names it changed.
  - `MeshParts` takes a mesh apart and back together: `Subset` (the triangles chosen, with every attribute, weights,
    bind poses and the blendshapes asked for; lines and points stay out), `Replace` (part of a mesh swapped for another,
    blendshapes joined by name in one pass, lines and points kept), `Join` (blendshape frames at every weight either mesh
    has one at), `DropEmptySubmeshes`, `ShapeAt` (a blendshape's offsets at a weight), `Reach` (the vertices each
    blendshape moves) and `Within` (whether points lie on a surface within a distance, and shade the same).
  - `BodyCover.HideCovered` removes the body's triangles that opaque clothing worn all the time hides from every side
    (rays from each vertex through a grid of the clothing's triangles). Only clothing that moves with the body covers it
    and only skin that moves with the skeleton goes: what a PhysBone, a constraint or an animation swings (skirts, coat
    tails, long hair, a tail) is left out. Meshes at any scale are measured where they show.
  - `StaticBones.Fold` skins bones that never move against their parent through the nearest bone that can move, with
    bind poses that keep every vertex in place, so meshes list fewer bones.
- `Parameters.VrcParameters.Protected`: the parameters VRChat and VRCFaceTracking set by name, shared by every build
  step that changes or renames parameters; `PhysBoneSuffixes` and `DefaultExpressionParameters` too.
- `AttachmentAnimationBuild.Owned`, `OwnedByAnimator` and `Clips` give the build's copies of the avatar's animation data
  to other build steps. Legacy Animation components' clips are copied too, so they follow moved and renamed objects
  (`Animations.LegacyAnimationClips` reads and replaces them).
- `BlendShapePruning.Prune` also works on meshes imported without Read/Write, outside Play mode.
- `AvatarBounds.Unify` gives every skinned mesh that moves with the hips the same culling box: around all of them as
  they stand, with room for the limbs, the hips as root bone. Meshes on a bone a constraint moves (from anywhere: a
  VRChat constraint's target), or below one, keep their own. The room never takes a box that fits VRChat's Excellent
  bounds (2.5 m) out of it.
- **AlterMesh** (`Orbiters.AlterMesh`, editor only, needs Burst 1.8.7 and Collections 2.1.4, the VRChat SDK's own, and
  Mathematics 1.3.2, whose geometry types it uses): Orbiters' mesh simplifier, derived from Meshia Mesh Simplification
  3.2.0 (MIT, `Editor/AlterMesh/LICENSE-Meshia.md`). Fixed there: blendshape normal and tangent offsets are no longer
  normalized at each collapse, empty submeshes no longer crash the k-d tree, empty bit ranges are no longer counted
  (Collections throws). See `Editor/AlterMesh/README.md`.
- `HiddenAvatarBuild`: the avatar built as an upload builds it, without uploading: a copy in its own preview scene put
  through every SDK build step in order, one per editor frame (Poiyomi's lock, the build cache, VRCFury's blueprint hook
  and the caller's skips left out), released before scripts reload.
- **Checks** (`Orbiters.Toolkit.Editor.VRChat.Checks`), run on a built avatar, each returning `AvatarIssue`s (level,
  title, what happens in game and how to fix it, where): `MenuAudit` (pages over 8 controls, controls on missing or
  unread parameters, empty submenus, synced parameters no animator reads), `AnimatorFlow` (parameters a layer reads
  that its controller doesn't have, states nothing leads to), `BodyHoles` (shrink shapes left on while clothing can
  come off) and `QuestParity` (desktop shaders, components Quest removes, the Quest rank; `Compare` and `Counterparts`
  for the other platform's version of the same blueprint).
- `VrcFury.IsComponent` and `ModularAvatar.IsComponent` tell a build tool's components apart (Modular Avatar's check
  was repeated in two places). `VrcFury.Find` remembers the types it did not find too: without VRCFury, a budget no
  longer searches every assembly each time it asks. `AvatarParameterBudget.IsSynced` is public.
- The build cache (`AttachmentAnimationBuild.Keep`) stores textures in the binary asset with meshes.
- `BlendShapePruning.Keep`: blendshapes a caller needs on an avatar it is building (My Avatar's VRM export keeps the
  shapes its expressions set): every prune counts them as used. `Prune` also takes the names to keep.
- `HiddenAvatarBuild.Start` takes a step that changes the copy before the build (a setting the build reads).
- `SurfaceFollow` no longer throws on a mesh renderer without a mesh filter.
- `SafeArchive` stages into, and `SafePaths.ReplaceDirectory` sets the previous folder aside as, folders ending in "~"
  (`SafePaths.HiddenSibling`): one that cannot be deleted is never imported beside the folder it was for (duplicate
  GUIDs). `SafePaths.RequireLength` also refuses folders over the 247 characters Windows makes, and its message names
  the project only when the path is in it (with a shorter example only when one is shorter). `IsDeviceName` also knows
  COM0, LPT0, the superscript COM¹²³ and LPT¹²³, CONIN$, CONOUT$ and "NUL .txt".
- `OrbitersMenuIcons` writes each icon with the same GUID in every project, so menus and gallery packages made in one
  find them in another; a picture already there is never overwritten, and one written inside an asset-editing batch is
  set up when it imports.
- Props in one folder no longer overwrite each other's parameters, menu and sparkle (`HeldPropRig` numbers a taken name).
- `AnimatorControllerCopy.Tree` keeps a direct blend tree's normalized blend values.
- Window captures: a hidden copy whose Inspector could not be locked is closed, hidden copies are closed before scripts
  reload (and any a reload kept, after it), and a dialog a hidden window opens is shown, not hidden with it.
- `AssetPaths.FileName` is gone: `SafePaths.FileName` makes every file name from a display name (a device name gets a
  "_" in front, at most 64 characters).
- `ShortNames.Rename`: a step failing after the animations followed the new names moves them back with the objects.
- Tests: the prop and attachment tests remove the menu icons folder they made (`SharedFolders`); the optimization and
  blendshape tests build their avatars in preview scenes; `SafeArchiveTests` skips the path-length cases when the
  temporary folder's path is too long for them.
- `ProjectReferences.ReachableAsync` / `Reachable`: every project file some files use, directly or through other files,
  read a slice per editor tick and kept per file in Library (only changed files are read again); a file missing for a
  while counts again once it is back. `UnityPackageFiles.ReplaceAssets` swaps files inside a `.unitypackage`.
- `VrcFury.LeaveWriteDefaults` and `VrcFury.MobileAlignment`, shared by hidden builds and MCB's validation.
- A hidden build frees what its steps made for the copy (controllers, clips, menus, materials, meshes, textures)
  when it is released.
- `AuthenticationService.RegisterAuthForEnv` (clipboard Magic Sync) is gone: tools sign in through the browser login.

## 0.3.21 — 2026-10-11

- `SafeArchive.Extract` stages into `<folder>.building-<8 hex>` and `SafePaths.ReplaceDirectory` sets the previous
  folder aside as `<folder>.trash-<8 hex>`, both named by `SafePaths.Sibling` (they added a whole 32-digit GUID). Their
  files must fit the 259 characters Unity can use on Windows (`SafePaths.MaxPathLength`; Unity is not long-path aware,
  whatever the system setting): MCB downloads failed with "Could not find a part of the path" in ordinary project
  folders.
- `SafeArchive.RequireRoom` and `SafePaths.RequireLength`: an archive whose files would not fit is refused before
  anything is written, with a message saying how many characters shorter the project's folder path must be. Callers
  that know the files can check before downloading (MCB does).
- A staging folder that cannot be deleted no longer hides why the extraction failed.

## 0.3.20 — 2026-10-10

- `OrbitersMenuIcons`: Orbiters' default VRChat menu icons, written once as 64 × 64 PNGs into
  `Assets/Orbiters/Menu Icons/` (a white dot for toggles, a gauge for sliders, a folder for folders, an arrow for
  **Next** pages). The toggles `VrcFuryWriter` makes, and the held props' toggles, buttons, sliders and folders
  (`HeldPropRig`: drawing pen, hand screen), get them.
- `AvatarParameterBudget`: `BuildRemovedParameters` is also asked about the avatar's own expression parameters (with its
  `VRCAvatarDescriptor`; a Full Controller's global parameters left out there are left out too), and
  `BuildRemovedToggles` tells which VRCFury Toggles a build leaves out. My Avatar uses both for items left out of the
  upload. `VrcFury.IsGlobalParameter` reads a Full Controller's global parameter rules.
- `AnimatorControllerCopy.Tree`: a new blend tree with another's settings and children. Unity asserts when a blend tree
  holding other trees is instantiated; the controller copy and My Avatar's face tracking build copy trees this way.
- Refit coverage (`ClothingCoverage`) counts underwear, swimwear and one-piece garments as body clothing by name
  (jockstrap, briefs, boxers, thong, bra, speedo, trunks, lingerie, bikini, swimsuit, leotard, bodysuit, onesie,
  jumpsuit): underwear is fitted first, as the innermost layer, and one-pieces with shirts and trousers.
- `OrbitCamera` and `OffscreenPreview`: the 3D previews' camera (turn, move and zoom with the pointer, values gliding to
  their targets, view presets with `LookFrom`) and their render into UI Toolkit textures, which always restores the
  editor's lighting after `PreviewRenderUtility.Render`. MCB's version comparison and ReFit's stage use them.

## 0.3.19 — 2026-10-09

- **Hand screen** (`HandScreenInstaller.CreatePrefab`): the video the world is playing (its `_Udon_VideoTex` global
  texture, shared by ProTV 3 and other players), letterboxed on a 16:9 screen with a handle on each side. One hand
  carries it, both hands stretch it: each handle follows its own wrist and constraints work the screen's corners out
  from the two handles (no animator maths). Let go, it stays in the world. Only its owner moves it; 4 bits of
  parameters; needs VRCFury. Without a video in the world it shows a quiet play sign, as on its back. The prefab
  carries its own shader and no Orbiters script (Toolkit releases ship without .meta files, so their GUIDs differ in
  every project): a gallery copy works wherever it is installed, and Toolkit finds it by its left handle's grab.
- **Hand screen**: the second hand takes the other handle while the first hand still holds its own. The first hand's
  native grab used to have to end before the second hand counted, which on Touch only happens when the trigger is
  pulled into a full fist, so with grip alone only one handle at a time could be held. Each one-hand hold now knows
  which handle it holds and only the other handle's grab brings in the second hand.
- **Drawing pen**: ink stops as soon as the trigger eases off past half way (it starts above 0.5 and stops below 0.4
  of the fist's trigger pressure), instead of only once the trigger was almost released (below 0.2).
- `UnityPackageReader`: the one `.unitypackage` reader of every Orbiters tool. It streams the archive once, checking its
  structure as `UnityPackageIndex` did (tar checksums, record names, sizes, the expanded size and entry count, metadata
  GUIDs, one GUID per path), and hands each record to the caller. `UnityPackageIndex`, `UnityPackageFiles.AssetHashes`
  and `CopyEntries` (which now check the archive too, and copy long-name records as stored), MCB's source FBX extraction
  and the Unity Package Manager all read through it. `Options.FirstLinePathname` (and `UnityPackageIndex.Read`'s
  `firstLinePathname`) reads a pathname's first line, as Unity's importer does, for tools that only read a package.
  `UnityPackageIndex.ExpandedBytes` gives the archive's decompressed size: a package nested in a ZIP is checked in one
  pass instead of being decompressed twice.
- The About window's third-party cards show "Author’s terms" for a project whose notice says it publishes no license
  (GoGoLoco in My Avatar), instead of a "License" chip with nothing behind it.
- `OrbitersAccountElement` takes `confirmLogout` to ask before signing out of every tool (MCB's account row uses it).
- The Orbiters settings window names the development server `127.0.0.1:4100`, the address the tools use.
- `HeldPropRig`: the drawing pen's grab rig (PhysBone pickup, wrist hold measured where it was grabbed, world-fixed
  drop) and controller pieces, shared by the pen and the hand screen.
- **Drawing pen** (and the hand screen): follows the hand the moment it is grabbed (the frozen "catch" lasted a whole
  0.2 s clip, since an exit-time transition waits for the clip to loop), lets go as soon as the hand relaxes (Neutral or
  Open) instead of only fully open, waits in front of the face wherever the owner looks (its spawn point follows the
  head bone while it is off) and tells which hand took it from further away. Pens made before keep their behaviour
  until made again.
- **Drawing pen** carries no Orbiters script any more (the `OrbitersDrawingPen` marker stays only so older pens load
  without a missing script): a gallery pen is found by its grab and fitted in any project, where it used to arrive with
  a missing script and never follow the hands (Toolkit's script GUIDs differ in every project). `DrawingPenInstaller.Bind`
  takes the pen's transform; `Find` is replaced by the internal `FindAll`.
- `AttachmentHooks.Register(hook, claims)` and `AttachmentHooks.Fits`: a package of a prop a hook fits declares the
  Toolkit version it needs (My Avatar 0.9.7's gallery packager), even when it refers to none of Toolkit's files.
- Item pictures of props built from Unity's primitives (the drawing pen, the hand screen) no longer log "Destroying
  assets is not permitted": only the meshes baked for the picture are freed.

## 0.3.18 — 2026-10-08

- `AvatarParameterBudget` counts a face tracking template apart: objects an `AvatarParameterBudget.FaceTrackingOwners` hook claims (My Avatar's) have their parameters in `ParameterBudget.FaceTrackingBits`, taken out of `AvatarBits` and, when the custom base also owns them, out of `CustomBaseBits`. `BudgetCount` gets a `FaceTracking` share.
- `AnimatorControllerCopy`: a deep copy of an animator controller in memory (layers, state machines, states,
  transitions, behaviours, blend trees and clips, with an optional clip rewrite), freed with `Destroy()`.
- `BlendShapeLinkEngine` also applies links to in-memory controllers on the descriptor (build previews such as My
  Avatar's face tracking test), and only saves assets when an asset controller changed.
- `OrbitersVectorLogo` draws relative SVG path commands and H, V and S, reads the viewBox (also one not starting at 0)
  and fills each path with its own `fill` colour (white, or `Fill`, without one).
- `VrcAvatarCard` and `VrcCardStage`: VRChat's in-game avatar card (badges, two-line name, author) in its menu
  backdrop, moved here from My Avatar so other tools show the same card (Unit Git's upload releases). The host sets the
  platforms, the performance warning and the author; `VrcCardStage.SetAmbient` lights the backdrop with the thumbnail's
  colours. `VrcLinks.AvatarPage` gives an avatar's page on vrchat.com.
- `RefitRecords.Discard` takes a refit back for every tool: it removes the record and tells the custom base provider
  (`ICustomBaseFits`, implemented by MCB) to forget the fit it saved for the version. `RefitRunner.IsRunning` / `Hold`
  tell whether a refit is at work on an avatar. The temporary original-base import is shared by reference count.
- Mode-lock ordering: the clothing links (ReFit -8960, Follow Body Blendshapes -8950, accessories -8900) run after MCB
  locks its modes (-8970), so they copy the locked values.

## 0.3.17 — 2026-10-07

- **Drawing pen** held where it was grabbed: it no longer jumps into a set pose in the hand, but follows the hand from
  the position and rotation it had when grabbed, for the owner and for guests. Back in front of the chest, it sits on
  its grip again. Pens built before keep the old hold until rebuilt (a new gallery version for gallery pens).
- Item pictures show props hidden until their menu toggle turns them on (the drawing pen) instead of an empty square.
- `orbiters_editor_window` (MCP) captures everything in the background: inactive docked tabs, windows that are not open
  (`open_if_missing`) and long windows (`width`, `height`, `scroll_to`) are rendered in a hidden copy outside every
  display, and `inspect` captures any object's Inspector without selecting it. Unity is never brought forward; the
  `focus` option is gone.
- `MaterialSides`: whether a material shows the back of its faces and whether the mesh part it covers needs that (open
  surfaces such as fur cards and feathers). `MaterialSurfaceMaps.OriginalShader`, `StrippedTexture` and `EnableEmission`
  for locked (optimized) materials and emission maps.
- The clothing pose preview leaves a custom base's own objects alone (its `CustomBaseFootprint`, e.g. MCB's logic).
- `BoneFrameRetarget`: animations written for a skeleton whose bones rest in other orientations (a model re-exported with
  other bone rolls) turn each bone the same way from its rest pose on the current skeleton; clips already made for it
  stay. `AttachmentAnimationBuild.IsBuildData` tells build copies (in memory, the build cache, VRCFury's temporary
  builds) from source assets.
- `OrbitersAboutWindow`: the About window of the Orbiters tools (logo, version, license, then each third-party project
  with its license, read from the tool's notices file). MCB and My Avatar use it. It recognises the SIL Open Font License (OFL) and keeps
  a notice's list items on their own lines.
- The photoshoot uses two columns once it is wide enough (820 points): the shot and its framing on the left, its
  style beside them. A host can put its own content first in it (`PhotoshootPanel.SetLead`, e.g. My Avatar's card).
- Photoshoot **text**: a host that passes fonts (`PhotoshootOptions.TextFonts`) gets a line of text on the thumbnail
  (`PhotoshootState.Text`), edited on its previews (`PhotoshootTextLayer`: move, resize, write in place, while the rest
  of the preview still frames the avatar) and in a Text tab, and drawn into captured thumbnails by the same renderer
  that draws the preview (`PhotoshootTextRenderer`: glyphs from the font, then outline, shadow or glow).
- Photoshoot **poses of your own**: a + swatch on the Pose tab (or animations dropped on the poses) adds poses from
  humanoid animations in the project: an .anim, or a model's clips (a clip dragged from a model adds just that one).
  Each pose is kept for every project, also once the animation is gone, and can be removed like your own backgrounds;
  both share one store (`PhotoshootLibrary`).
- `AvatarParameterBudget.BuildRemovedParameters`: a build step that leaves parameters of a VRCFury component out (My
  Avatar's face tracking features others don't see) makes every budget count them as uploaded.

## 0.3.16 — 2026-10-07

- **Tools › Orbiters › Animation Extractor**: drop FBX files, from the Project window or your computer (copied into
  `Assets/Animations/Imported`, or a folder you choose), and save their animations as standalone .anim clips you can use
  anywhere: pick the clips and their names, keep or force Loop Time, and replace earlier extractions in place so
  controllers using them keep working (or keep both, or skip). Humanoid curves, events and clip settings come along.
- Photoshoot **ref sheet**: the avatar from the front, the back and the side, side by side at one scale on a 1920×1080
  sheet, each view named above it in italic grey on a dark background. Same pose, light and expression as the
  photoshoot; the side view faces left or right; drag, scroll or Fit the views; captured at full size. Hosts open it
  with their own button.
- Photoshoot **effects**, stackable, each with its strength: bloom, comic halftone (flat colours in 2 to 12 tones, ink
  outlines, and an optional print screen of dots whose size you choose), ambient occlusion, depth of field (sharp at
  the avatar's view position from its VRChat avatar descriptor), chromatic aberration, grain, lens distortion and
  vignette (below zero it brightens the edges). Bloom, occlusion, depth of field and chromatic aberration go up to 300%.
- Photoshoot **backgrounds of your own**: a + swatch (or pictures dropped on the backgrounds) adds PNG or JPEG pictures,
  kept for every project; each can be removed. Background pictures are now cropped to the frame instead of stretched.
- Photoshoot Light tab: an environment light slider (0 to 300% of the preset's).
- The photoshoot's Framing card folds under its header; it is open by default and stays as you leave it.
- Photoshoot pictures no longer show helpers other tools hang on the avatar without saving them, such as XRay Gizmos'
  armature.
- The photoshoot sphere's stylesheet no longer makes Unity warn about an unknown `outline-width` property on every import.

## 0.3.15 — 2026-10-06

- Photoshoot: changing where the avatar looks no longer zooms in when a framing preset is chosen; like turning, it keeps the zoom and placement.

## 0.3.14 — 2026-10-06

- Photoshoot: **Look at the camera** makes the avatar look straight at the camera; a dial splits the turn between the head and the eyes, from the head alone to the eyes alone. Eyes skinned partly to the head turn further, so what shows still meets the camera.
- Photoshoot: a sphere turns and tilts the avatar (`OrbitSphere`, also for other tools). The avatar turns around whichever of its hips, chest and head is nearest the middle of the view, and the camera is framed on the unturned avatar, so turning no longer slides it around or changes the zoom. Eyes are the humanoid eye bones, else the ones set in the VRChat Avatar Descriptor's eye look (`PhotoshootLook.EyeFallback`).

## 0.3.13 — 2026-10-05

- `AvatarBudget`: an avatar's parameters, bones, PhysBones and contacts against VRChat's PC limits, read from the SDK's performance levels, split between the avatar and its custom base. Custom base providers describe what they add and what their build changes with `CustomBaseFootprint`. XRay Gizmos shows it over the Scene view.
- Parameter estimates count the bits of the custom base's objects separately, and estimate what VRCFury's parameter compression leaves after build: which parameters it compresses, the bits they take and the time a full sync takes.
- Build copies: `AttachmentAnimationBuild.Keep` makes objects created during a build assets until it is released; `Moved` keeps the animations of bones a tool moved before the build.
- Uploads keep the meshes and materials a build step created in memory (twist splits, accessories following the body): the SDK saves the build copy as a prefab, which dropped them and uploaded those renderers empty. A last build step saves them with the build, meshes in a binary file (a body with its blendshapes is several GB as text).
- Drawing pen: a thumbs up (index down, thumb up) draws too, like a squeezed fist. Pens created before keep their controller until created again.
- `BlendShapePruning`: the blendshapes a built avatar uses on a renderer (its controllers' animations, visemes, jaw flap, eyelids, standard MMD morphs on Body), and a copy of the mesh without the others, baked at their weight.

## 0.3.12 — 2026-10-05

- Shared building blocks for asset galleries and versioned content, moved out of MCB: version records and the version timeline, gallery card styles, safe archive extraction with size budgets, `.unitypackage` hashing, copying and import previews, content trust prompts, and resumable transfers checked against their SHA-256.
- Recognise original avatar bases as well as custom ones from a model fingerprint.
- The drawing pen is an avatar-independent prefab (`DrawingPenInstaller.CreatePrefab`) that fits itself to the avatar it is attached to; `AttachmentHooks` lets props adapt when a tool attaches them.
- VPM dependency plans: the complete transitive plan, conflicts included, is shown before any package changes; VRChat SDK packages and unrelated tools are never upgraded silently.
- Other packages can add sections to the Orbiters settings window; add Key, External, Grid, Download, Broom and Plus icons.
- The local development API uses 127.0.0.1 (faster than localhost on Windows); Orbiters inspectors no longer cause a horizontal scrollbar; sizes under 1 MB read in KB.

## 0.3.11 — 2026-10-05

- Add the shared searchable dropdown field and the blendshape picker used by MCB and ReFit (labels, search tooltip, selection refresh).
- Add Check, Sparkle, Male and Female icons.
- Keep notice boxes and status hosts from shrinking under long content.

## 0.3.10 — 2026-10-03

- Preserve clothing pose, proportions and skinning across attachment, ReFit, previews and avatar builds; improve residual body coverage.
- Repair broken imported materials, map roughness and smoothness correctly, preserve authored packed maps, and default missing surface maps to matte.
- Add the shared drawing pen installer and Play Mode mirror overrides; capture thumbnails safely with trail and line renderers.
- Cache original-body preparation and reduce repeated fitting work.

Unity 2022.3 editor utilities for mirror posing and optional AI integration.
Mirror posing works without MCP. The screenshot adapter compiles separately when
MCP for Unity 9.7.1 or newer is installed; this package does not install the server.

## Shared editor services

From 0.2.1, MCB and My Avatar share account storage and Magic Sync through
`AuthenticationService`, environment/API URL handling through
`OrbitersEnvironment`, and authenticated requests through `OrbitersApi`.
The per-environment account in the Unity preferences folder is the common store, readable by the signed-in OS user only
(DPAPI on Windows, a `chmod 600` file elsewhere); disconnecting in either tool disconnects the shared account. A browser
login saves only if it is still the newest, uncancelled one and the tools are still on the server it started on.

`OrbitersAccountView`, `OrbitersSignInElement` and `OrbitersAccountElement` provide
common account controls. `OrbitersGlow` and `OrbitersGlowSurfaceElement` render
the animated background; `OrbitersVectorLogo` draws SVG paths (M, L, H, V, C, S, Z, absolute or relative) in their own fill colours.
These editor-guarded services live in `Orbiters.Toolkit`, allowing components with
editor-only helpers to reference them. Player builds contain none of this editor
logic. `Orbiters.Toolkit.Editor` continues to own posing and screenshot utilities.
The package also depends on Unity's Newtonsoft JSON package.

## Mesh comparison

`Orbiters.Toolkit.Editor.Meshes` compares versions of a model without importing them: `FbxReader` reads a binary FBX
(meshes placed in the file root's space with Unity's axes and scale, blendshape signatures, bones, material names; with
`FbxReadOptions.Render` UV-split vertices and one submesh per material slot, with `FbxReadOptions.ShapeOffsets` each
blendshape's offsets). `MeshComparison` measures how far each vertex moved, index by index or to the other version's
surface when the topology changed, and describes parts as moved, reshaped, re-materialed, added or removed. Mixer Git's 3D
view and MCB's version differences use it.

## Feature flags and optional packages

Tools register opt-in features with `OrbitersFeatures.Register` (key, product, label,
description, `FeatureStage`, default; stored per user in EditorPrefs). **Orbiters settings**
lists them by product with a `StageBadge` (beta, alpha, experimental) and a switch.

`Orbiters.Toolkit.Editor.Vpm` (compiled when the VRChat Package Resolver is present) reads a
package's VPM dependencies from its package.json: `vpmDependencies` plus an `"orbiters"` block
with `repositories`, `dependencyDisplayNames` and `optionalVpmDependencies` (`displayName`,
`version`, `reason`). `VpmDependencies.For("<package>")` reports status and installs, adding
missing repositories first; `DependencyPrompt` shows "this feature needs X" with an Install
button and hides once X is installed.

## Mirror posing

Select an avatar or one of its bones and enable **Mirror** in the Avatar Gizmos
Scene-view toolbar or the Avatar Gizmos window. Rotate or move one paired bone in
the Scene view or Inspector; Toolkit mirrors the edited channels to its partner
across the avatar root's **local X** plane. The mirror remains scoped to that rig
when selection changes. Toggle it off and on with another avatar selected to switch.
The window reports the active rig, pair count and selected partner.

Humanoid bone mappings take priority. Generic rigs use matching hierarchy paths
whose names differ only by a side word (`Left`/`Right` in any case, or a separate
`L`/`R`: `upper_arm.L`, `J_Bip_L_Hand`, `LeftArm`, `mixamorig:LeftHand`), see
`BoneNames.Mirror`. Ambiguous paths, unpaired bones and center bones are skipped.

The mesh bind pose supplies the reference frames, accounting for different local
bone axes. Pairs missing complete bind-pose data use the pose at enable time as a
relative reference, shown in the status. Enabling Mirror never changes the pose.
Editing one side subsequently replaces the opposite side's edited channels.
If both partners are edited in the same operation, both explicit edits are kept.
Mirrored changes join the source Undo operation and record prefab overrides.

Mirror is an edit-mode tool, pauses during animation preview/recording, and turns
off on play-mode changes, script reload or changes to the captured bone hierarchy.
It does not mirror scale, solve IK, bake animation or continuously drive bones.
Bone and ancestor scales must be positive and uniform. Turn Mirror off before
changing reference scale or rig structure, then enable it again.

Other editor tools can call `Orbiters.Toolkit.Editor.Posing.MirrorPoseService`
(`Enable(root, renderer)`, `Disable()`, `GetPartner(bone)`, `Changed`).
Its assembly is `Orbiters.Toolkit.Editor`; it has no XRayGizmos or MCP dependency.

## Bone matching

`Orbiters.Toolkit.Armature` (runtime assembly `Orbiters.Toolkit`) matches clothing and accessory armatures onto an
avatar. `BoneNames` reads bone names as words: `Normalize`, `Side`, `Mirror`, `IsArmatureContainer`, `IsEnd` and
`TryInferHumanoid`, which knows Unity/VRChat, Mixamo, Blender/Rigify, VRoid, Rexouium, Biped and Unreal names,
including fingers, eyes and jaw, and leaves props (`ArmBand.L`, `Chest Pin`), Blender copies (`Hips.001`) and `_end`
leaves alone. `AvatarBoneIndex.Build` indexes an avatar's bones by name and humanoid role; `BoneMatcher.MatchHierarchy`
matches parents first by exact name, name without the clothing's affix (`DetectAffixes`: `Hips_Shirt`), humanoid role,
then contained name, and reports ambiguous matches with their alternatives. `ArmatureRest` gives bind-pose rest frames.

`Orbiters.Toolkit.Meshes.BlendShapeEvaluation.Add` applies a blendshape to mesh data the way Unity's skinning does
(checked against `BakeMesh`), clamped or not as the project's "Clamp BlendShapes" Player Setting (`ClampWeights`) says, so
X-Ray and ReFit measure the shape the user sees.

## Attachments

`Orbiters.Toolkit.Editor.VRChat.Attachments` attaches a clothing or accessory object placed under an avatar root, with
Undo and without changing the avatar. `AttachmentPlanner.Analyze(accessory, avatarRoot)` returns an `AttachmentPlan`:

- **Configured**: the creator's VRCFury Armature Links, Modular Avatar merge/bone proxy components or wired constraints
  already attach everything it shows. It is kept as is. A VRCFury or Modular Avatar prop that links nothing (dropped in
  the world, driven by its own controller) counts as configured too. A constraint only attaches what it holds when it
  is enabled and active and its source follows the avatar (an avatar object, something already attached, or one of the
  accessory's skin bones); one held by a locator of the accessory alone does not.
- **Clothing**: skinned to an armature of its own. When one recursive VRCFury Armature Link reproduces the bone matcher's
  result exactly (VRCFury only merges children by exact name, after its derived suffix), the plan uses one; otherwise
  each matched bone gets a link of the tool's own. Extra bones (hood strings, physics chains) follow their parent. A bone
  several avatar bones fit equally, and a bone below it whose match only followed that guess, is not linked:
  `AttachmentPlan.Ambiguous` keeps it with its candidates (named in a note) for AI or the user.
- **Rigid**: follows one avatar bone, chosen from its name (hat, hair, ears: head; necklace, pin: chest; bracelet,
  glove: the hand its name or position says) or the closest humanoid bone (flagged as a guess). Modelled far from the
  bone, it is placed on it.

Empty parent, position and rotation constraints (Unity or VRChat) named after avatar bones (`Head`, `Left wrist`) get
that bone as source, keeping where the object stands. Unity ones become VRChat constraints, except those an animation of
the avatar drives: the SDK could only rebind those animations by editing the clip assets in place, so they stay working
Unity constraints. On an object the tool did not create (`AttachmentOptions.Created = false`) the user's Unity constraints
stay in the scene and are converted on the build copy only (claimed through the SDK's `IsUnityConstraintAutoConverted`, so
its build panel does not flag them). Empty aim, look-at and scale constraints, object names that give instructions (`(open me)`,
`Put me in armature`), unknown scripts, missing scripts and bones no avatar bone explains become `SetupNote`s.

`AttachmentInstaller.Install(plan, options)` adds `OrbitersAttachment` (runtime assembly `Orbiters.Toolkit.VRChat`,
`IEditorOnly`) to the accessory root, the VRCFury Armature Link when exact, a saved VRCFury toggle under
`Accessories/<name>` when the accessory has no toggle or controller of its own, and copies the body's blendshape
weights to same-named shapes. `Retarget`, `Link` (AI answers), `Remove` and `Installed` complete it. `Remove` deletes an
object the tool created; from one it did not create, it removes what it added and puts back what it changed (wired
constraints, the place it was moved to, blendshape weights copied from the body), recorded on the attachment, where
the user did not change it since. VRCFury components
are created through VRCFury's public API by the optional `Orbiters.Toolkit.Editor.VRCFury` assembly; `VrcFury` reads
VRCFury components (including links saved by older VRCFury versions) without referencing it.

At build (`AttachmentBuild`, VRChat preprocess callbacks): at -10100, just before VRCFury, linked bones are placed at
their rest offset from their avatar bone (from both meshes' bind poses, so the scene pose does not matter) and parented
props stay where they are. Both are then moved under their bone, without adding constraints. When VRCFury builds the
avatar (it has a VRCFury component), VRCFury keeps the accessory's animations working with the paths it recorded
earlier. Otherwise (`AttachmentAnimationBuild`) each one goes under an offset frame on its bone, the build copy's
animator controllers are copied and their paths remapped (with proxy frames keeping animated former parents' motion and
visibility), and the copies live in `Assets/OrbitersToolkitBuildCache` until the build ends; data left by an
interrupted build is deleted on the next script reload. At -8900
animations of body blendshapes also drive the same-named accessory shapes (`BlendShapeSync`, including meshes that moved
out with their bone; shapes a refit already links are left to it), and the components are removed. The scene is never
changed by a build.

`AttachmentFollow.Links(avatarRoot)` lists, for every accessory, which transform follows which avatar bone and at which
offset: My Avatar attachments, VRCFury Armature Links, and the bone matcher for clothing nothing links. The build and
the posing preview share it. Armature Links follow VRCFury's own rules: the first target that resolves on the avatar
(humanoid bone, object or avatar root, then its offset path), and position, rotation and scale aligned independently.

### Stick to the skin

`OrbitersAttachment.stickToSkin` (the **Stick to the skin** switch My Avatar shows on a small accessory's card, an
`AttachmentOption` registered by `SkinStick`) makes a small accessory on the skin follow the skin under it rather than
one bone. `SkinStick.Find(attachment)` measures where it sits: the accessory (a My Avatar prop on one bone, or a
creator's single non-recursive VRCFury Armature Link that leaves it where it stands; never clothing or something a
constraint holds) must be at most a tenth of the avatar's height across, and its closest vertex within 1.5 % of the
height from one of the avatar's own skins. The skin under the touching part (the mean of its vertices' closest skin
points, within 3 mm of the closest) gives a triangle; its corners' bone weights, blended by where the spot lies in it,
are the bones and shares a point of skin there moves by (up to 8, 1 % or more). Skins are baked at their current pose
and weights into a BVH, kept until a bone, a weight or the mesh changes.

At build (-8960, after VRCFury placed the accessories) each stuck accessory gets a locked VRChat Parent Constraint on
those bones, offsets measured from each bone's position and rotation without its scale (as the constraint applies them,
and as Haï's Skinned Mesh Constraint computes them, rather than its Activate), so it stays where it stands and then moves
as linear blend skinning moves the skin; and an `OrbitersSurfaceFollow` so the body's blendshapes there move it too.
`AttachmentFollow.Links` gives it a `FollowLink.Blend` of the same bones, which the posing preview, Substance Painter's
pose and ReFit's motion check apply. An accessory moved off the skin since keeps its switch and follows its bone, with a
warning in the build log.

## Follow body blendshapes (beta)

`OrbitersSurfaceFollow` (runtime assembly `Orbiters.Toolkit.VRChat`, `IEditorOnly`, menu **Orbiters › Follow Body
Blendshapes (beta)**) keeps rigid accessories on the skin when body blendshapes change: a piercing on a chest that grows
with "Muscles" moves and tilts with it. On an object it covers that object's meshes; on the avatar root in **Small
Accessories** mode, every small rigid accessory close to the skin (size and gap are settings). Rigid means a plain mesh
or a mesh on one or two bones; clothing skinned to more bones bends with the body on its own and is left alone.

`SurfaceFollow` (editor VRChat assembly) anchors each accessory to the closest triangle of the body at its current pose
and weights. For every body blendshape, the movement and tilt of that triangle (offsets through the same bone blend as
skinning, so exact at the scene pose) become a blendshape of the accessory with the same name; shapes that move the skin
there by less than 0.2 mm and 0.3° are left out. At build, after VRCFury and MCB's links (-8950), plain meshes become
single-bone skinned meshes (except renderers an animation drives, which stay as they are), the accessory's rest shape is
set so it stays where it is at the body's current weights, and `BlendShapeSync` copies the body's weights and animations
to the new shapes. The scene is not changed. The component's inspector has **Check**, a dry run listing what will follow
and which blendshapes move it. ReFit (**Keep rigid pieces on the body**) and MCB (**Keep Small Accessories On The Body**)
add it for you.

## Refits to a custom base

Clothing made for an avatar's original base does not follow the blendshapes a custom base adds (MCB versions: muscles,
flexing…). The Orbiters tools share one refit layer for it; ReFit (`orbiters.refit`) computes the geometry.

- **Engine** (`Orbiters.Toolkit.Editor.Refit`): `RefitEngine.Current` is the installed engine (`IRefitEngine`); ReFit
  registers itself when its editor code loads, so a tool never references it and only needs it once the user asks for a
  refit. A `RefitJob` is one mesh: `Fit` fits it from the original base body to this body and adds the body's shapes,
  `Shapes` only adds the shapes to a mesh that already fits. `RefitPreferences.Tightness` (0 loose … 1 tight, saved in
  `ProjectSettings/OrbitersRefit.json`) is shared by MCB's ReFit panel and My Avatar.
- **Custom bases**: `CustomBases.Describe(avatarRoot)` asks the registered `ICustomBaseProvider`s (MCB registers one) for
  the avatar's custom base: its body, its blendshapes (the declared ones on the body, then every body shape containing
  "flex") and, when the provider can, the original base to fit from (`ResolveOriginal`, disposable: it may be a temporary
  import). `CustomBaseFingerprint` recognises a custom base without a provider: the SHA-256 of the body's model file is
  looked up on the Orbiters server (`POST mcb/custom-bases/identify`), cached in `Library/Orbiters`. It cannot fit from
  the original. `CustomBaseDetection.DetectAsync(avatarRoot)` does both once per avatar in the background, then measures
  where each custom shape moves the body (`BodyShapeMap`, read a few shapes per editor update); it starts over when a
  provider calls `CustomBases.NotifyChanged` (a version applied) or the body mesh changes.
- **Fit check**: `FitCheck.CheckAsync(item, state)` says whether an item needs anything: only its skinned meshes lying
  within 5 cm of skin a custom shape moves count (`RefitRelevance`, on a worker thread), so rigid pieces and far away
  items are left alone. Shapes a mesh already has, under the same or a normalized name, are its creator's and are never
  replaced. `FitAdvice`: `AddShapes` (it fits, or its creator adapted part of it), `AskFit` (unknown: ask), `Refit`
  (`OrbitersFitInfo` says it was made for the original base). An item's creator adds **Orbiters › Fit Info**
  (`OrbitersFitInfo`) to say which base and custom base it was made for, and which body shapes it must never get.
- **Records**: `RefitRunner.Run`/`RunAsync(RefitBatch)` refits meshes and records each on its renderer
  (`OrbitersRefit`, runtime `Orbiters.Toolkit.VRChat`, `IEditorOnly`): the renderer's state before (mesh, bones, pose,
  weights), the generated mesh and the body shape each generated shape follows. Refitting a refitted mesh starts again
  from its original instead of stacking; adding shapes to it keeps its fit; a failed refit keeps the previous one. The
  same inputs (mesh, pose, body and its weights, the original body's pose and weights when fitting from it, shapes,
  tightness) reuse an earlier result from `Assets/Orbiters/ReFit/Cache`, with its warnings (a rough fit stays rough). `RefitRecords` restores (`Remove`, `RemoveAll`), lists and syncs them; the record's
  inspector shows what follows the body and restores the original mesh.
- **Build**: `RefitBuild` takes the applied records from the build copy at -10110, before attachments and VRCFury move
  or merge meshes, and at -8960 (after VRCFury and MCB's correctives, before Follow Body Blendshapes and attachments)
  makes every animation of a body shape also drive its generated shapes, whatever animates it (exact curve copies,
  `BlendShapeSync`). A generated shape removed during the build while its body shape is animated fails the build.
  Without VRCFury, the controllers are copied as for attachments. Attachments leave the shapes a refit links alone.
- `RefitGhost.Show(original, originalBody, avatarBody)` shows the original base see-through over the body, to line
  clothing up with it before a `Fit`; `RefitCandidates` lists the meshes a refit can adapt (never editor helpers such as
  X-Ray gizmos).

## Accessory posing preview

`Orbiters.Toolkit.Editor.VRChat.Posing.AccessoryPoseSync` (`Enable(avatarRoot)`, `Disable()`, `Sync()`, `Find`,
`Accessories`, `Changed`) keeps accessories in the avatar's pose as they will be attached once built, including props on
one bone. It is a preview: accessories go back where they were when it is switched off, before their scene is saved, on
script reload and on entering Play Mode. Bones driven by constraints are left to them; accessories Modular Avatar
attaches are shown by name match.

## N4N0

`N4N0Installer.CreatePrefab(folder, textSync = 8)` builds N4N0, the Orbiters companion, into a folder below Assets/ (the
gallery packages each version in a folder of its own): the prefab, its controller, menu (**N4N0** › Show N4N0, Talk) and
parameters, its two shaders and its glyph atlas (copied from the Toolkit's `N4N0.shader.txt`, `N4N0Text.shader.txt` and
`N4N0Text.png.bytes`, so the package refers to no Toolkit file), meshes and materials. VRCFury merges it (a Full
Controller whose parameters are global); `Bind`, run by `AttachmentHooks` when it is attached, ties it to the avatar's
head bone, turns it with the avatar and sizes it by the avatar's eye height.

Its code (`N4N0Installer`, `N4N0State`, the `N4N0*` template files, `IsN4N0`) and everything it puts in a project or on
an avatar say N4N0: the prefab and its object, files and folders (`Assets/Orbiters/N4N0/…`), shaders (`Orbiters/N4N0`,
`Orbiters/N4N0 Text`, `Orbiters/N4N0 Screen (…)`), menu and parameters (`N4N0/…`) and contact tags (`N4N0PointerL`/`R`,
`N4N0Eye`, `N4N0Gaze`). The sphere on the tether's tip is `Ball`. Only names that are already in projects or on avatars
keep the companion's former name, each a single constant: the screen shader's revision tag
(`N4N0Installer.ScreenRevisionTag`) and the mobile N4N0's object (`N4N0Installer.MobileN4N0Name`). The avatar manifest's
key and tag (`AvatarManifestTags.N4N0Wire`), the preview file's first bytes (`PreviewFile`) and Orbiters - N4N0's menu
pages option (`--n4n0-menu`, `N4N0Installer.MenuPagesOption`) are `n4n0` now; Orbiters - N4N0 0.3.4-dev.9 and later
still read manifests and previews written under the former name.

What Orbiters - N4N0 sends is the contract in Orbiters contracts' Docs/n4n0.md: `N4N0/Visible` (saved, on by default),
`N4N0/State` (`N4N0State`: idle, listening, thinking, talking, sleeping, happy, annoyed, surprised), `N4N0/Text/Visible`,
`N4N0/Text/Pointer` and `N4N0/Text/Sync0`… (a block of 4, 8 or 16 of the panel's 128 cells per pointer; 255 clears), and
it reads `N4N0/Talk` (the menu's button) and `N4N0/Touch` (the owner's hands, local). Synced bits: 1 + 8 + 1 + 8 + 8 per
sync value.

- `Shown/Head` follows the head bone (position constraint) turned like the avatar (rotation constraint on the avatar
  root): N4N0 and its panel stay where its owner can look at them however the head turns or leans.
- `Shown/Head/Tether`: a two-link PhysBone (pull 0.15, momentum 0.8, no gravity, 20 % immobile) whose tip carries the
  ball (`…/Ball`, left out of the chain): it lags, overshoots and settles; anyone can grab it and let it spring back.
  N4N0 rests beside the head, 26 cm to the right of the eyes and 12 cm before them. `Ball/Hop` jumps when surprised;
  `Ball/Hop/Body` draws the core and its halo (two materials of `Orbiters/N4N0`: face, blinks and bob on the GPU; a
  ring while thinking); `Ball/Touch` is the contact.
- `Shown/Head/Panel`: one skinned mesh for the plate and the beam (`Orbiters/N4N0 Text`), its pivot the plate's corner
  nearest the face, 6 cm right, 18 cm below and 50 cm before the eyes, facing ahead. The shader shrinks the plate to the
  text, flips it for readers behind it and in mirrors, and grows it (up to 1.6 times, from 3 m) for viewers further than
  arm's length, away from the face.
- Layers: Base (N4N0/Visible), State (each state sets everything it shows; any other value is idle), Text visible, Text
  block (the pointer as a float) and Text: one direct blend tree (Write Defaults on, which VRCFury keeps) holding each
  cell in an animator parameter, so the cells stay whatever the avatar's Write Defaults.
- **Light** (the N4N0 card's option, `SetOptions(..., light: true)`): `…/Ball/Hop/Light`, a point light without shadows
  reaching 5 m at 1.6 m eye height (`Bind` scales it), off until `N4N0/Light` (synced) turns it on in the colour
  `N4N0/Light/Color` (synced, saved: White, Warm, Sunset, Pink, Violet, Blue, Cyan, Green) at `N4N0/Light/Level` (synced,
  saved, 0.6 by default: intensity 0.15 to 3); N4N0 takes the light's colour (no other layer animates `_Color`), and
  each of the Light layer's states sets everything it animates, off included, so any Write Defaults leave nothing
  behind. **N4N0 › Light** in the menu: the toggle, a Brightness radial and the eight colours. 17 synced bits; any light
  makes the avatar's PC performance rank Poor, and Quest leaves it out. Orbiters - N4N0 sets it from N4N0's menu too.
- **Screen version 3** (`N4N0/Screen/Version`, local, unsaved, 3 by default): the page pictures have 13 slices, for the
  six-tile Home (page 10), Music (11) and Light (12); Orbiters - N4N0 shows a screen without the parameter the four-tile
  Home. Changing N4N0's options swaps an older screen's material for the current files (`ScreenCurrent`: the shader
  for its thumbnail size and pages with this version's slices). Shared files in `N4N0/Screen 6`, options in `N4N0/Menu 10`.
- Seen from behind (by the people around, or in a mirror), N4N0's screen shows its back: N4N0 over "N4N0 menu" and "look
  at the other side", slice 0 of the pages, drawn by Orbiters - N4N0 as its SteamVR overlay's back. Which side the
  camera is on comes from its place, not from the face drawn (VRChat's mirrors turn that round). The shader carries its
  files' revision (tag `N4N0Screen`, 6): changing N4N0's options swaps a screen of an older one for these. Elements
  the desktop greys out (memory bytes 21 to 23: fast walk while VRChat runs in desktop mode, "Only in VR") fade into
  the card.
- A **Look** option on N4N0's card (`SetLook`, `RetroOf`): Orbiters' own, or **Retro**, a cassette-futurism terminal
  (contracts' Docs/n4n0.md, Retro look): its own page pictures (`N4N0ScreenPagesRetro.png.bytes`, cut corners, bracketed
  icons, monospace capitals, a dot grid, a double frame), the phosphor palette, hover outlines, pressed elements
  inverted, chosen ones in brackets, scanlines, and thumbnails as 96 × 54 green dots in four dithered steps, read from
  the same bytes as Orbiters' own look. Text arriving a block at a time reads as typed out. It is the screen's material
  alone ("N4N0 screen retro" beside each size's), kept through the other options: no parameter, no synced bit. The
  option shows a picture of each look (`AttachmentOption.ChoicePictures`, from `orbiters-desktop`'s menu pages option, `N4N0Installer.MenuPagesOption`), and
  Orbiters - N4N0's overlay has the same look as a setting of its own.
- **Controller input** (contracts' Docs/n4n0-input.md): each hand's touchpad and thumbstick as N4N0's local, unsaved
  parameters (`N4N0/Touchpad/Left/X`, `Y`, `Touch`, `Click`, `Force`, the same for `Right`; `N4N0/Stick/Left/X`, `Y`,
  `Touch`, `Click`, the same for `Right`), PC only. N4N0 uses none of them itself: Orbiters - N4N0 sets them over OSC
  while its SteamVR overlay runs, on change at most 30 times a second, and they go back to rest when it stops. An
  avatar's own controllers read them by adding Float (X, Y, Force) or Bool (Touch, Click) parameters of the same names,
  in any layer; an avatar without N4N0 can list them in its own Expression Parameters (sync off) to get them too. They
  are local, so only the wearer sees what they drive: to show it to everyone, copy the value into a synced parameter of
  your own with a VRC Avatar Parameter Driver (Copy) in a state only the wearer runs (`IsLocal`), for instance
  `N4N0/Touchpad/Right/X` into a synced Float (8 bits), and drive the effect from that one. Never mark N4N0's own
  declarations synced: a gallery update puts them back. Sticks are there because most controllers have no touchpad;
  VRChat still walks with them, so check `VelocityMagnitude`, `Seated` or `InStation` if that matters.
- **Pointing** (screen version 4, contracts' Docs/n4n0.md, Pointing; `AddPointing`): a VRChat raycast (`VRCRaycast`,
  "Hit Worlds And Players", 0.6 m scaled with N4N0) from each index fingertip along the finger meets a thin solid box
  on the screen's face, shown to its owner as a beam and a bead (N4N0's own mesh and material); the bead's local
  contact (tags `N4N0PointerL`/`N4N0PointerR`, radius 2 mm) on three touch points per hand tells Orbiters - N4N0 exactly
  where it is, and the fingertip within 2.1 cm along the ray presses (`N4N0/Screen/Ray/L`, `R`: `_Hit`, `_Ratio`, local).
  The pointers, the box and the raycasts exist only for the owner, in VR, while the screen is open (layers Pointing,
  Pointer L, Pointer R). `Bind` holds them to the index fingertips (the last finger bone's child, else as far past it as
  that bone is long); N4N0's options changing gives an older screen its pointers. Finger contacts no longer touch the
  screen. Shared files in `N4N0/Screen 6` (revision 6), options in `N4N0/Menu 10`.

## Hit by a prop (N4N0's receiver)

N4N0 carries the receiver of Orbiters contracts' `Docs/avatar-gun.md` (`N4N0Installer.AddPropHitReceiver`, on N4N0's
root, PC and phone builds): a local capsule 0.45 m wide and 2.3 m tall at 1.6 m eye height, fitted upright from the
avatar's feet and sized with its eye height (`HeldPropRig.FitToBody`), that refuses its own avatar's senders and raises
`AvatarGun/Hit` (local, no synced bit, declared by both of N4N0's controllers for OSC) while another player's prop
touches it with the tag `OrbitersAvatarGun`. The names stay the contract's: Orbiters - N4N0 reads them. `VrcParameters`
leaves `AvatarGun/` parameters to OSC apps. A prop that carries the same receiver declares it `keepOne` in its item
settings, so an upload keeps one of them. The props themselves (the avatar gun) are gallery items made outside the
Toolkit; the Toolkit ships nothing of them.

## Avatar manifests

`AvatarManifestExporter` (a VRChat build step at `int.MaxValue`, after VRCFury's parameter compressor, Modular Avatar /
NDMF and every Orbiters step) writes `%LOCALAPPDATA%\Orbiters\Avatars\<blueprint id>.json` while the SDK builds an
avatar for Windows: Orbiters contracts' Docs/avatar-manifest.md, read by Orbiters - N4N0 when VRChat loads that avatar.
`AvatarManifest.Read(builtAvatar, id)` takes the expression parameters as built (VRCFury's `VF##_` names included) and
every control of the menu by its labels (rich text removed, each submenu once at its first place), with what it sets and
its tags (`AvatarManifestTags`: words of the label, its folders and its parameters' names, in English, French, Spanish,
German and Japanese); N4N0's object (`text_sync`, `screen`, `version`, under `AvatarManifestTags.N4N0Wire`) when the
N4N0 prop is there. Build & Test also writes
`local_sdk_<avatar name>-<hash>.json` (`AvatarManifest.FileName`: characters other than letters, digits, _ and - become
_, and then the FNV-1a hash of the id follows, as Orbiters - N4N0 names it); an avatar given its id only at upload gets
its file when the upload succeeds. Problems are said in the Console and never
stop a build; Android and iOS builds, Play Mode and `HiddenAvatarBuild` write nothing.

## Install AI integration

Open **Tools > Orbiters > Toolkit**, select **Codex** and/or **Claude Code**, and
click **Install / update AI integration**. This adds the bundled screenshot skill
to this Unity project:

- Codex: `.agents/skills/orbiters-toolkit/SKILL.md`
- Claude Code: `.claude/skills/orbiters-toolkit/SKILL.md`

The window reports installation status for each client. It does not configure MCP
connections or personal settings. Start a new chat or reload skills if the client
has not discovered the new instructions. Updates replace only toolkit-installed,
unedited copies; custom edits are preserved and reported. A small ownership receipt
is stored beside each installed skill. Existing identical skills need no rewrite.

## Releases

Repository: https://github.com/Orbiters-cc/Toolkit

**Build Release** uses the same workflow as ReFit. It packages the editor tools and
bundled AI skill, validates the archive, and publishes the ZIP and `package.json`.
The repository variable `PACKAGE_NAME` is `Toolkit`. Push a new unused
`package.json` version to `master` for an automatic release, or run the workflow
manually. The first release is `0.1.0`.

### Check package dependencies

Run `dotnet run --project ci/ReleaseCheck~ -- dev path/to/package.json` with .NET 8.
Use `production` for a public release. The four package workflows check the manifest
inside the finished ZIP before creating a tag. My Avatar checks each gallery variant
in the editor and in batch mode. The server repeats the check for direct uploads.
All use the Toolkit installer planner with the selected server's approved catalog,
the current Orbiters tools and the candidate. A local checkout cannot supply a missing version.

Release dependencies first. Wait for the new version to appear in the target catalog
before publishing a dependent package or asset. If the listing cannot be verified,
retry after it recovers. When changing the planner, update the Toolkit revision pinned
in My Avatar, Mixer, MCB and the backend Dockerfile together.

## Editor window screenshots

Call `execute_custom_tool` with `tool_name: "orbiters_editor_window"`.

List open windows:

```json
{ "action": "list" }
```

Capture the existing ReFit window:

```json
{
  "action": "capture",
  "window_type": "Orbiters.ReFit.Editor.ReFitWizard",
  "max_resolution": 0
}
```

Use `window_id` from the list instead of `window_type` to distinguish multiple
instances. Everything happens in the background: Unity is never brought forward and
the user's layout, tabs, scroll positions, selection and focus are left alone. The
tool does not click any controls, change the scene, or capture pixels from the desktop.

- A shown window (the selected tab of its dock) is repainted and its framebuffer read.
- An inactive docked tab, a window that is not open (`"open_if_missing": true` with an
  exact `window_type`), or a capture with `width`, `height` (points, up to 8000) or
  `scroll_to` is rendered in a hidden copy: shown without focus outside every display,
  with the original window's serialized state, and closed after the capture
  (`captureMode: "hidden_copy_framebuffer"`). Opening a window type uses only its
  `CreateInstance`; windows that need a menu setup routine may show their empty state.
- `scroll_to` scrolls the hidden copy so the first element whose name, USS class or
  text matches is at the top.
- `delay_ms` (0..8000) waits that much longer before the capture: an animation settled,
  or a state reached a moment after the window opens.
- `"inspect": "<instance ID | Root/Child | Scene:Root/Child | Assets/... path>"`
  captures a hidden Inspector locked on that object, without selecting it:

```json
{ "action": "capture", "inspect": "Rexouium1.6 Default Setup", "height": 1400, "scroll_to": "Face tracking" }
```

The server polls pending captures automatically. Clients without polling support
can call `{ "action": "status", "job_id": "<returned job_id>" }`. Jobs are
in-memory and expire on domain reload; request a new capture after a reload.
Only one capture runs at a time; up to 16 recent results are retained.

The completed response includes `fullPath`, output/source dimensions, scale,
window identity, Unity version and project path. Open `fullPath` with the client's
image viewer to inspect the PNG. Files use unique names under
`Library/OrbitersToolkit/Screenshots/`; they are not imported as Unity assets and
are removed if the project's Library is cleared. `max_resolution` accepts 0 for
native pixels or 64–8192 for a downscaled image.

## Boundaries

The capture is the window's rendered content, not its operating-system title bar
or other popup windows. It uses Unity's internal `GUIView.GrabPixels` API and
fails explicitly if that API is unavailable. A visible graphical editor is
required; headless, minimized and hidden-window rendering are not guaranteed.
Capture failure, closed windows and inactive docked tabs produce errors. Inspect the
returned image before treating a successful pixel read as visual verification.

After importing this package, allow compilation and MCP tool discovery to finish.
If the tool list is stale, rescan tools in MCP for Unity or reconnect the MCP client.
