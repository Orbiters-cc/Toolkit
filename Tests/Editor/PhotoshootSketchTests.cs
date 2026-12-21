using System;
using System.IO;
using NUnit.Framework;
using Orbiters.Toolkit.Editor.Photoshoot;
using UnityEngine;

namespace Orbiters.Toolkit.Editor.Tests
{
    /// <summary>Ink bleed and Pencil: the noise tables, the blur, the settings, and the look drawn on the GPU.</summary>
    public sealed class PhotoshootSketchTests
    {
        // Values of SVG's feTurbulence tables (the specification's init), as Chrome draws them and N4N0 makes them.
        [TestCase(7, new[] { 250, 41, 203, 214, 171, 141 }, 97, 0.809942f, -0.58651f, -0.940668f, 0.339328f)]
        [TestCase(3, new[] { 153, 245, 237, 129, 190, 122 }, 210, -0.237453f, -0.971399f, -0.115881f, 0.993263f)]
        [TestCase(11, new[] { 147, 46, 223, 84, 51, 191 }, 87, -0.789554f, -0.613682f, 0.9769f, -0.213697f)]
        [TestCase(5, new[] { 232, 162, 198, 183, 154, 49 }, 170, -0.929491f, -0.368846f, 0.722873f, 0.690981f)]
        public void TurbulenceTablesAreTheSpecifications(int seed, int[] first, int at255, float g0x, float g0y, float g3x, float g3y)
        {
            var rows = PhotoshootSketch.Turbulence(seed);
            const int L = PhotoshootSketch.Lattice;
            for (int i = 0; i < first.Length; i++) Assert.That(rows[i], Is.EqualTo(first[i]));
            Assert.That(rows[255], Is.EqualTo(at255));
            Assert.That(rows[256], Is.EqualTo(rows[0]), "the lattice repeats");
            // Channel 0's gradient 0, channel 3's gradient 100.
            Assert.That(rows[1 * L + 0], Is.EqualTo(g0x).Within(1e-5f));
            Assert.That(rows[2 * L + 0], Is.EqualTo(g0y).Within(1e-5f));
            Assert.That(rows[7 * L + 100], Is.EqualTo(g3x).Within(1e-5f));
            Assert.That(rows[8 * L + 100], Is.EqualTo(g3y).Within(1e-5f));
        }

        [Test]
        public void BlursAreN4N0s()
        {
            var k = PhotoshootSketch.GaussianKernel(1.3f);
            Assert.That(k.Length, Is.EqualTo(9));
            float sum = 0f;
            foreach (float v in k) sum += v;
            Assert.That(sum, Is.EqualTo(1f).Within(1e-5f));
            Assert.That(PhotoshootSketch.BoxWidths(5f, 3), Is.EqualTo(new[] { 9, 9, 11 }));
        }

        [Test]
        public void SettingsHaveTheEditorsDefaultsAndAreAllOrNothing()
        {
            var s = new PhotoshootEffectSettings();
            Assert.That(s.Amount(PhotoshootEffect.InkBleed), Is.EqualTo(0.5f));
            Assert.That(s.Amount(PhotoshootEffect.Pencil), Is.EqualTo(0.35f));
            Assert.That((s.InkThreshold, s.InkGrain, s.PencilOutline, s.PencilDarkness), Is.EqualTo((0.65f, 0.4f, 0.8f, 0.6f)));
            Assert.That(s.Strength(PhotoshootEffect.Pencil), Is.EqualTo(0f), "off");
            s.SetOn(PhotoshootEffect.Pencil, true);
            s.SetAmount(PhotoshootEffect.Pencil, 0f);
            Assert.That(s.Strength(PhotoshootEffect.Pencil), Is.EqualTo(1f), "smooth shading is still the look");
            s.InkThreshold = 5f;
            s.InkColors = 9;
            Assert.That((s.InkThreshold, s.InkColors), Is.EqualTo((0.9f, 3)));
            Assert.That(PhotoshootEffectSettings.Listed, Is.EquivalentTo(PhotoshootEffectSettings.All));
            Assert.That(Array.IndexOf(PhotoshootEffectSettings.Listed, PhotoshootEffect.InkBleed),
                Is.EqualTo(Array.IndexOf(PhotoshootEffectSettings.Listed, PhotoshootEffect.Halftone) + 1));
            s.Reset();
            Assert.That((s.IsOn(PhotoshootEffect.Pencil), s.Amount(PhotoshootEffect.Pencil), s.InkThreshold, s.InkColors), Is.EqualTo((false, 0.35f, 0.65f, 0)));
        }

        // A picture of known parts: dark left, light right, a mid-grey band across, a black square.
        private static Texture2D Picture(int width, int height)
        {
            var t = new Texture2D(width, height, TextureFormat.RGBA32, false, false);
            var px = new Color32[width * height];
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                int top = height - 1 - y;
                byte v = top > height * 0.44f && top < height * 0.56f ? (byte)128 : x < width / 2 ? (byte)40 : (byte)230;
                if (x > width * 0.7f && x < width * 0.8f && top > height * 0.15f && top < height * 0.3f) v = 0;
                px[y * width + x] = new Color32(v, v, v, 255);
            }
            t.SetPixels32(px);
            t.Apply();
            return t;
        }

        // The look over a picture, as the photoshoot draws it, read back as RGBA8 rows from the bottom.
        private static Color32[] Draw(Texture source, int width, int height, PhotoshootEffectSettings settings)
        {
            var go = new GameObject("sketch camera") { hideFlags = HideFlags.HideAndDontSave };
            var destination = new RenderTexture(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Default);
            var read = new Texture2D(width, height, TextureFormat.RGBA32, false, false);
            try
            {
                var camera = go.AddComponent<Camera>();
                camera.enabled = false;
                PhotoshootEffects.Apply(source, destination, null, camera, 2f, settings, true);
                var previous = RenderTexture.active;
                RenderTexture.active = destination;
                read.ReadPixels(new Rect(0, 0, width, height), 0, 0, false);
                read.Apply();
                RenderTexture.active = previous;
                return read.GetPixels32();
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
                destination.Release();
                UnityEngine.Object.DestroyImmediate(destination);
                UnityEngine.Object.DestroyImmediate(read);
            }
        }

        private static float Mean(Color32[] px, int width, int x0, int x1, int top0, int top1, int height)
        {
            float sum = 0f;
            int n = 0;
            for (int top = top0; top < top1; top++)
            for (int x = x0; x < x1; x++)
            {
                sum += px[(height - 1 - top) * width + x].r;
                n++;
            }
            return sum / n;
        }

        [Test]
        public void InkBleedTurnsTheDarkToInkAndTheLightToPaper()
        {
            const int w = 192, h = 128;
            var picture = Picture(w, h);
            try
            {
                var s = new PhotoshootEffectSettings();
                s.SetOn(PhotoshootEffect.InkBleed, true);
                var px = Draw(picture, w, h, s);
                Assert.That(Mean(px, w, 8, 80, 8, 40, h), Is.LessThan(60f), "the dark side is ink");
                Assert.That(Mean(px, w, 110, 130, 90, 120, h), Is.EqualTo(0xf3).Within(3f), "the light side is paper");
                // The same settings draw the same picture.
                Assert.That(Draw(picture, w, h, s), Is.EqualTo(px));
                s.InkColors = 1;
                var blue = Draw(picture, w, h, s);
                var dark = blue[(h - 1 - 20) * w + 20];
                Assert.That(dark.b, Is.GreaterThan(dark.r), "blue ink");
            }
            finally { UnityEngine.Object.DestroyImmediate(picture); }
        }

        [Test]
        public void PencilShadesTheDarkAndDrawsTheEdges()
        {
            const int w = 192, h = 128;
            var picture = Picture(w, h);
            try
            {
                var s = new PhotoshootEffectSettings();
                s.SetOn(PhotoshootEffect.Pencil, true);
                var px = Draw(picture, w, h, s);
                float dark = Mean(px, w, 8, 80, 8, 40, h), light = Mean(px, w, 110, 130, 90, 120, h);
                Assert.That(dark + 60f, Is.LessThan(light), "the dark side is shaded");
                // The black square's edge is drawn darker than the paper around it.
                float edge = 255f;
                for (int x = 125; x < 160; x++) edge = Mathf.Min(edge, px[(h - 1 - 28) * w + x].r);
                Assert.That(edge, Is.LessThan(light - 80f), "an outline");
            }
            finally { UnityEngine.Object.DestroyImmediate(picture); }
        }

        [Test]
        public void NothingOfThemIsDrawnWhileTheyAreOff()
        {
            const int w = 96, h = 64;
            var picture = Picture(w, h);
            try
            {
                var off = new PhotoshootEffectSettings();
                var plain = Draw(picture, w, h, off);
                // Their settings changed, still off: the same picture as with none (the shot as rendered).
                off.SetAmount(PhotoshootEffect.InkBleed, 1f);
                off.InkThreshold = 0.9f;
                off.PencilDarkness = 1f;
                Assert.That(Draw(picture, w, h, off), Is.EqualTo(plain));
                Assert.That(plain[(h - 1 - 10) * w + 80].r, Is.EqualTo(230).Within(1), "the shot as it was");
            }
            finally { UnityEngine.Object.DestroyImmediate(picture); }
        }

        /// <summary>
        /// For the same-look proof (not a check on its own): with ORBITERS_SKETCH_PICTURE set to a PNG and
        /// ORBITERS_SKETCH_OUT to a folder, draws each look of ORBITERS_SKETCH_LOOKS (name=effect,amount,a,b,colors;...)
        /// over it and saves the PNGs there, to be compared with N4N0's.
        /// </summary>
        [Test]
        public void SmallShotsAverageTheFineNoises()
        {
            Assert.That(PhotoshootSketch.SubSamples(1f), Is.EqualTo(1));
            Assert.That(PhotoshootSketch.SubSamples(1.5f), Is.EqualTo(1));
            Assert.That(PhotoshootSketch.SubSamples(0.5f), Is.EqualTo(2));
            Assert.That(PhotoshootSketch.SubSamples(240f / 720f), Is.EqualTo(3));
            Assert.That(PhotoshootSketch.SubSamples(0.01f), Is.EqualTo(4));
            Assert.That(PhotoshootSketch.OutlineTaps(1.5f), Is.EqualTo((1.5f, 1f)));
            Assert.That(PhotoshootSketch.OutlineTaps(0.5f), Is.EqualTo((1f, 0.25f)));
        }

        [Test]
        public void ASmallShotLooksLikeALargeOneMadeSmaller()
        {
            // A thumbnail under the reference's height: its outlines, ink, fibres and hatching agree with the shot drawn at
            // the reference's height and made smaller (box), instead of aliasing into specks and streaks. A snowy texture
            // (6-pixel flecks: detail the small shot still has, so only aliasing tells them apart; away from the ink's
            // threshold) with a dark disc and bar: N4N0's test picture.
            const int bigW = 240, bigH = 720, f = 3, smallW = bigW / f, smallH = bigH / f;
            var bigPx = new Color32[bigW * bigH];
            for (int top = 0; top < bigH; top++)
            for (int x = 0; x < bigW; x++)
            {
                uint hash = unchecked((((uint)(x / 6) * 73856093u) ^ ((uint)(top / 6) * 19349663u)) * 2654435761u) >> 24;
                float dx = x - 120f, dy = top - 300f;
                byte v = dx * dx + dy * dy < 70f * 70f || (x >= 180 && x < 200) ? (byte)40 : (byte)(200 + hash % 50);
                bigPx[(bigH - 1 - top) * bigW + x] = new Color32(v, v, v, 255);
            }
            var smallPx = new Color32[smallW * smallH];
            for (int y = 0; y < smallH; y++)
            for (int x = 0; x < smallW; x++)
            {
                int sum = 0;
                for (int j = 0; j < f; j++)
                for (int i = 0; i < f; i++)
                    sum += bigPx[(y * f + j) * bigW + x * f + i].r;
                byte v = (byte)((sum + f * f / 2) / (f * f));
                smallPx[y * smallW + x] = new Color32(v, v, v, 255);
            }
            Texture2D Make(int w, int h, Color32[] px)
            {
                var t = new Texture2D(w, h, TextureFormat.RGBA32, false, false);
                t.SetPixels32(px);
                t.Apply();
                return t;
            }
            var big = Make(bigW, bigH, bigPx);
            var small = Make(smallW, smallH, smallPx);
            try
            {
                var means = new float[2];
                var effects = new[] { PhotoshootEffect.InkBleed, PhotoshootEffect.Pencil };
                for (int e = 0; e < 2; e++)
                {
                    var s = new PhotoshootEffectSettings();
                    s.SetOn(effects[e], true);
                    var b = Draw(big, bigW, bigH, s);
                    var a = Draw(small, smallW, smallH, s);
                    float off = 0f;
                    for (int y = 0; y < smallH; y++)
                    for (int x = 0; x < smallW; x++)
                    {
                        float sum = 0f;
                        for (int j = 0; j < f; j++)
                        for (int i = 0; i < f; i++)
                            sum += b[(y * f + j) * bigW + x * f + i].r;
                        off += Mathf.Abs(a[y * smallW + x].r - sum / (f * f));
                    }
                    means[e] = off / (smallW * smallH);
                    Debug.Log($"[sketch] {effects[e]} small: {means[e]:F2} of 255 off the large shot made smaller");
                }
                // N4N0's limits: without the sub-points and the outline's wider taps 1.97 and 39.8, with them 1.38 and 4.0.
                Assert.That(means[0], Is.LessThan(1.6f), "ink bleed");
                Assert.That(means[1], Is.LessThan(5f), "pencil");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(big);
                UnityEngine.Object.DestroyImmediate(small);
            }
        }

        [Test]
        public void ReferencePicturesWhenAsked()
        {
            string picturePath = Environment.GetEnvironmentVariable("ORBITERS_SKETCH_PICTURE");
            string outDir = Environment.GetEnvironmentVariable("ORBITERS_SKETCH_OUT");
            string looks = Environment.GetEnvironmentVariable("ORBITERS_SKETCH_LOOKS");
            if (string.IsNullOrEmpty(picturePath) || string.IsNullOrEmpty(outDir) || string.IsNullOrEmpty(looks))
            {
                Assert.Pass("not asked");
                return;
            }
            var picture = new Texture2D(2, 2, TextureFormat.RGBA32, false, false);
            Assert.That(picture.LoadImage(File.ReadAllBytes(picturePath)), Is.True);
            Directory.CreateDirectory(outDir);
            try
            {
                foreach (string look in looks.Split(';'))
                {
                    if (string.IsNullOrWhiteSpace(look)) continue;
                    var parts = look.Split('=');
                    var v = parts[1].Split(',');
                    var s = new PhotoshootEffectSettings();
                    // "halftone" and "none" are only timed, as the nearest effect in weight and the cost of no effect.
                    bool ink = v[0] == "ink", pencil = v[0] == "pencil";
                    if (v[0] == "halftone") s.SetOn(PhotoshootEffect.Halftone, true);
                    if (ink || pencil)
                    {
                        var effect = ink ? PhotoshootEffect.InkBleed : PhotoshootEffect.Pencil;
                        s.SetOn(effect, true);
                        s.SetAmount(effect, float.Parse(v[1], System.Globalization.CultureInfo.InvariantCulture));
                        float a = float.Parse(v[2], System.Globalization.CultureInfo.InvariantCulture), b = float.Parse(v[3], System.Globalization.CultureInfo.InvariantCulture);
                        int colors = int.Parse(v[4]);
                        if (ink) { s.InkThreshold = a; s.InkGrain = b; s.InkColors = colors; }
                        else { s.PencilOutline = a; s.PencilDarkness = b; s.PencilColors = colors; }
                    }
                    int w = picture.width, h = picture.height;
                    Color32[] px = null;
                    double best = double.MaxValue;
                    for (int run = 0; run < 5; run++)
                    {
                        var stopwatch = System.Diagnostics.Stopwatch.StartNew();
                        px = Draw(picture, w, h, s);
                        stopwatch.Stop();
                        best = Math.Min(best, stopwatch.Elapsed.TotalMilliseconds);
                    }
                    if (!ink && !pencil)
                    {
                        Debug.Log($"[sketch] {parts[0]}: {best:F1} ms with read-back (best of 5)");
                        continue;
                    }
                    var outTexture = new Texture2D(w, h, TextureFormat.RGBA32, false, false);
                    outTexture.SetPixels32(px);
                    File.WriteAllBytes(Path.Combine(outDir, "unity_" + parts[0] + ".png"), outTexture.EncodeToPNG());
                    UnityEngine.Object.DestroyImmediate(outTexture);
                    Debug.Log($"[sketch] {parts[0]}: {best:F1} ms with read-back (best of 5)");
                }
            }
            finally { UnityEngine.Object.DestroyImmediate(picture); }
        }
    }
}
