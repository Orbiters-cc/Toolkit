using System;
using System.Text;
using NUnit.Framework;
using Orbiters.Toolkit.Editor.LiveLink;
using Orbiters.Toolkit.Editor.Photoshoot;
using UnityEngine;

namespace Orbiters.Toolkit.Editor.Tests
{
    public sealed class PhotoshootRemoteProtocolTests
    {
        [Test]
        public void BinaryPayloadPacksJsonLengthMetaAndImageBytes()
        {
            var meta = new PhotoshootRemoteProtocol.SwatchMetaPayload { kind = "light", index = 3, key = "Warm Sunset" };
            var img = new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A };
            var payload = PhotoshootRemoteProtocol.EncodeBinary(meta, img);

            int jsonLen = BitConverter.ToInt32(payload, 0);
            Assert.That(jsonLen, Is.GreaterThan(0));
            Assert.That(payload.Length, Is.EqualTo(4 + jsonLen + img.Length));

            var decoded = LiveLinkJson.Parse<PhotoshootRemoteProtocol.SwatchMetaPayload>(Encoding.UTF8.GetString(payload, 4, jsonLen));
            Assert.That(decoded.kind, Is.EqualTo("light"));
            Assert.That(decoded.index, Is.EqualTo(3));
            Assert.That(decoded.key, Is.EqualTo("Warm Sunset"));

            var tail = new byte[img.Length];
            Buffer.BlockCopy(payload, 4 + jsonLen, tail, 0, img.Length);
            Assert.That(tail, Is.EqualTo(img));
        }

        [Test]
        public void InboundFramesDecodeAndRejectUnknownTypes()
        {
            var hello = new LiveLinkFrame
            {
                Type = (byte)PhotoshootRemoteProtocol.FrameType.Hello,
                Payload = LiveLinkJson.Encode(new PhotoshootRemoteProtocol.HelloPayload { client = "N4N0", protocol = 1 }),
            };
            Assert.That(PhotoshootRemoteProtocol.DecodeInbound(hello), Is.True);
            Assert.That(hello.Decoded, Is.InstanceOf<PhotoshootRemoteProtocol.HelloPayload>());

            var bad = new LiveLinkFrame { Type = 250, Payload = Array.Empty<byte>() };
            Assert.That(PhotoshootRemoteProtocol.DecodeInbound(bad), Is.False);
        }

        [Test]
        public void StateDtoRoundTripsAllPhotoshootFields()
        {
            using var state = new PhotoshootState();
            state.Zoom = 2.4f;
            state.Placement = new Vector2(0.25f, -0.4f);
            state.RotationDegrees = 35f;
            state.TiltDegrees = -12f;
            state.Pivot = PhotoshootService.TurnPivot.Head;
            state.LookAtCamera = true;
            state.LookWithEyes = 0.75f;
            state.AmbientIntensity = 1.8f;
            state.BackgroundColor = new Color(0.2f, 0.4f, 0.8f, 1f);
            state.Effects.SetOn(PhotoshootEffect.Bloom, true);
            state.Effects.SetAmount(PhotoshootEffect.Bloom, 1.5f);
            state.Effects.SetOn(PhotoshootEffect.Halftone, true);
            state.Effects.ComicColors = 6;
            state.Effects.ComicDots = true;
            state.Effects.ComicDotSize = 0.65f;
            state.Effects.SetOn(PhotoshootEffect.Vignette, true);
            state.Effects.SetAmount(PhotoshootEffect.Vignette, -0.4f);
            state.Effects.SetOn(PhotoshootEffect.InkBleed, true);
            state.Effects.SetAmount(PhotoshootEffect.InkBleed, 0.8f);
            state.Effects.InkThreshold = 0.4f;
            state.Effects.InkGrain = 0.9f;
            state.Effects.InkColors = 2;
            state.Effects.SetOn(PhotoshootEffect.Pencil, true);
            state.Effects.SetAmount(PhotoshootEffect.Pencil, 0.1f);
            state.Effects.PencilOutline = 0.3f;
            state.Effects.PencilDarkness = 0.95f;
            state.Effects.PencilColors = 3;
            state.Text = new PhotoshootText { value = "Hello!", font = "", center = new Vector2(0.4f, 0.7f), size = 0.2f, color = Color.yellow, style = PhotoshootTextStyle.Glow };
            state.RefSheetOpen = true;
            state.RefSheetSideFacesRight = true;
            state.RefSheetZoom = 1.6f;
            state.RefSheetLift = 0.2f;

            var dto = PhotoshootRemoteProtocol.StateDto.From(state);
            var json = LiveLinkJson.Text(dto);
            var restoredDto = LiveLinkJson.Parse<PhotoshootRemoteProtocol.StateDto>(json);

            Assert.That(restoredDto.zoom, Is.EqualTo(2.4f).Within(1e-4f));
            Assert.That(restoredDto.rotationDegrees, Is.EqualTo(35f).Within(1e-4f));
            Assert.That(restoredDto.tiltDegrees, Is.EqualTo(-12f).Within(1e-4f));
            Assert.That(restoredDto.pivot, Is.EqualTo("Head"));
            Assert.That(restoredDto.lookAtCamera, Is.True);
            Assert.That(restoredDto.lookWithEyes, Is.EqualTo(0.75f).Within(1e-4f));
            Assert.That(restoredDto.effects.bloom.on, Is.True);
            Assert.That(restoredDto.effects.bloom.amount, Is.EqualTo(1.5f).Within(1e-4f));
            Assert.That(restoredDto.effects.comicColors, Is.EqualTo(6));
            Assert.That(restoredDto.effects.comicDots, Is.True);
            Assert.That(restoredDto.effects.vignette.amount, Is.EqualTo(-0.4f).Within(1e-4f));
            Assert.That(restoredDto.effects.inkBleed.on && restoredDto.effects.pencil.on, Is.True);
            Assert.That(restoredDto.effects.inkBleed.amount, Is.EqualTo(0.8f).Within(1e-4f));
            Assert.That((restoredDto.effects.inkThreshold, restoredDto.effects.inkGrain, restoredDto.effects.inkColors), Is.EqualTo((0.4f, 0.9f, 2)));
            Assert.That(restoredDto.effects.pencil.amount, Is.EqualTo(0.1f).Within(1e-4f));
            Assert.That((restoredDto.effects.pencilOutline, restoredDto.effects.pencilDarkness, restoredDto.effects.pencilColors), Is.EqualTo((0.3f, 0.95f, 3)));
            using var applied = new PhotoshootState();
            restoredDto.effects.ApplyTo(applied.Effects);
            Assert.That((applied.Effects.IsOn(PhotoshootEffect.Pencil), applied.Effects.PencilColors, applied.Effects.InkThreshold), Is.EqualTo((true, 3, 0.4f)));
            Assert.That(restoredDto.text.value, Is.EqualTo("Hello!"));
            Assert.That(restoredDto.text.style, Is.EqualTo("Glow"));
            Assert.That(restoredDto.refSheetOpen, Is.True);
            Assert.That(restoredDto.refSheetSideFacesRight, Is.True);
        }

        [Test]
        public void TheAvatarAtItsPathWinsOverAnotherCopyWithItsBlueprintId()
        {
            // A Quest copy keeps the blueprint ID; once the SDK clears the ID of the PC copy, the ID alone names the wrong one.
            var pc = new GameObject("Low Poly Rex");
            var quest = new GameObject("Low Poly Rex Quest");
            try
            {
                quest.SetActive(false);
                var matches = new System.Collections.Generic.List<GameObject> { quest, pc };
                Func<GameObject, bool> idMatch = go => go == quest;
                Assert.That(PhotoshootRemote.PickBest(matches, "", "Low Poly Rex", "Low Poly Rex", idMatch), Is.SameAs(pc));
                // Without a path, the ID still decides.
                Assert.That(PhotoshootRemote.PickBest(matches, "", "", "", idMatch), Is.SameAs(quest));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(pc);
                UnityEngine.Object.DestroyImmediate(quest);
            }
        }
    }
}
