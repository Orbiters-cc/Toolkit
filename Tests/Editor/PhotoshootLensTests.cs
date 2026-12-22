using Newtonsoft.Json;
using NUnit.Framework;
using Orbiters.Toolkit.Editor.Photoshoot;
using UnityEngine;

namespace Orbiters.Toolkit.Editor.Tests
{
    /// <summary>The depth of field's focus and lens: its settings, what N4N0 sends of them, and where the focus lies.</summary>
    public sealed class PhotoshootLensTests
    {
        [Test]
        public void SettingsStayInRangeAndReset()
        {
            var s = new PhotoshootEffectSettings();
            Assert.That((s.Focus, s.Lens, s.ForegroundBlur, s.BackgroundBlur), Is.EqualTo((PhotoshootFocus.Eyes, PhotoshootLens.Round, 1f, 1f)));
            s.Focus = PhotoshootFocus.Distance;
            s.FocusDistance = 900f;
            s.FocusPoint = new Vector2(-1f, 3f);
            s.Lens = PhotoshootLens.Star;
            s.Bokeh = 7f;
            Assert.That((s.FocusDistance, s.FocusPoint, s.Bokeh), Is.EqualTo((PhotoshootEffectSettings.MaxFocusDistance, new Vector2(0f, 1f), 1f)));
            s.Reset();
            Assert.That((s.Focus, s.Lens, s.FocusPoint, s.FocusDistance), Is.EqualTo((PhotoshootFocus.Eyes, PhotoshootLens.Round, new Vector2(0.5f, 0.5f), PhotoshootEffectSettings.DefaultFocusDistance)));
        }

        [Test]
        public void TheLensGoesToN4N0AndBackAndAnOlderN4N0LeavesItAsItIs()
        {
            var s = new PhotoshootEffectSettings
            {
                Focus = PhotoshootFocus.Point, FocusPoint = new Vector2(0.25f, 0.75f), FocusDistance = 3.5f, Lens = PhotoshootLens.Hexagon,
                ForegroundBlur = 0.5f, BackgroundBlur = 0.75f, Bokeh = 0.2f,
            };
            string json = JsonConvert.SerializeObject(PhotoshootRemoteProtocol.EffectsDto.From(s));
            var back = new PhotoshootEffectSettings();
            JsonConvert.DeserializeObject<PhotoshootRemoteProtocol.EffectsDto>(json).ApplyTo(back);
            Assert.That((back.Focus, back.FocusPoint, back.FocusDistance, back.Lens), Is.EqualTo((s.Focus, s.FocusPoint, s.FocusDistance, s.Lens)));
            Assert.That((back.ForegroundBlur, back.BackgroundBlur, back.Bokeh), Is.EqualTo((0.5f, 0.75f, 0.2f)));
            // An N4N0 that knows nothing of it sends no lens.
            JsonConvert.DeserializeObject<PhotoshootRemoteProtocol.EffectsDto>("{\"depthOfField\":{\"on\":true,\"amount\":1}}").ApplyTo(back);
            Assert.That((back.Focus, back.Lens, back.IsOn(PhotoshootEffect.DepthOfField)), Is.EqualTo((PhotoshootFocus.Point, PhotoshootLens.Hexagon, true)));
        }

        [Test]
        public void TheFocusIsTheEyesADistanceOrWhatLiesUnderThePoint()
        {
            // Depths: 2 m on the picture's top left, 5 m elsewhere, nothing at the bottom right.
            var depths = new Texture2D(4, 4, TextureFormat.RGBAFloat, false, true) { filterMode = FilterMode.Point };
            for (int y = 0; y < 4; y++)
            for (int x = 0; x < 4; x++) depths.SetPixel(x, y, new Color(0f, 0f, 1f, x < 2 && y >= 2 ? 2f : x >= 2 && y < 2 ? 0f : 5f));
            depths.Apply();
            var depth = new RenderTexture(4, 4, 0, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear);
            try
            {
                Graphics.Blit(depths, depth);
                var s = new PhotoshootEffectSettings { FocusDistance = 7f, FocusPoint = new Vector2(0.1f, 0.1f) };
                Assert.That(PhotoshootEffects.LensFocus(s, depth, 1.5f, true), Is.EqualTo(1.5f));
                s.Focus = PhotoshootFocus.Distance;
                Assert.That(PhotoshootEffects.LensFocus(s, depth, 1.5f, true), Is.EqualTo(7f));
                Assert.That(PhotoshootEffects.LensFocus(s, depth, 1.5f, false), Is.EqualTo(1.5f), "a reference sheet's cameras stand elsewhere");
                s.Focus = PhotoshootFocus.Point;
                Assert.That(PhotoshootEffects.LensFocus(s, depth, 1.5f, true), Is.EqualTo(2f).Within(0.01f));
                Assert.That(PhotoshootEffects.LensFocus(s, depth, 1.5f, false), Is.EqualTo(1.5f), "a reference sheet's views have no such point");
                s.FocusPoint = new Vector2(0.9f, 0.1f);
                Assert.That(PhotoshootEffects.LensFocus(s, depth, 1.5f, true), Is.EqualTo(5f).Within(0.01f));
                s.FocusPoint = new Vector2(0.9f, 0.9f);
                Assert.That(PhotoshootEffects.LensFocus(s, depth, 1.5f, true), Is.EqualTo(PhotoshootEffectSettings.MaxFocusDistance), "nothing there");
            }
            finally
            {
                depth.Release();
                Object.DestroyImmediate(depth);
                Object.DestroyImmediate(depths);
            }
        }
    }
}
