using System;
using System.Collections.Generic;
using UnityEngine;

namespace Orbiters.Toolkit.Editor.Photoshoot
{
    /// <summary>
    /// Ink bleed and Pencil over a shot: two looks of React Bits' "SVG Filter Pack" (its inkBleed and pencilShading
    /// filters, MIT + Commons Clause, notice in Runtime/Photoshoot/THIRD_PARTY_NOTICES.md), their maths ported from SVG filter primitives.
    /// N4N0's photo editor draws the same steps (orbiters-ui photo/sketch.rs), so the same settings give the same picture
    /// in both. The filters work on encoded sRGB values; their noise is SVG's <c>feTurbulence</c> (the specification's
    /// Perlin noise and seeded tables, <see cref="Tables"/>). Lengths are pixels of a picture <see cref="ReferenceHeight"/>
    /// high, scaled with the shot's height, so a preview and a 4K capture look alike.
    /// </summary>
    internal static class PhotoshootSketch
    {
        /// <summary>The height in pixels the filters' lengths are given for (the example's picture).</summary>
        internal const float ReferenceHeight = 720f;
        /// <summary>Entries of a lattice (<c>BSize + BSize + 2</c>) and rows of a seed's tables (lattice, then x and y of
        /// four channels' gradients).</summary>
        internal const int Lattice = 514, RowsPerSeed = 9;
        /// <summary>The ink's roughness, the paper's fibres, the pencil's two hatchings: rows 0, 9, 18 and 27.</summary>
        internal static readonly int[] Seeds = { 7, 3, 11, 5 };
        private const int InkRoughPass = 7, PencilGreyPass = 8, SoftenPass = 9, InkPass = 10, PencilPass = 11;
        private const int MaxTaps = 32;
        private static Texture2D tables;

        /// <summary>Sub-points a side for the fine noises (the paper's fibres, the hatching) of a shot under the reference's
        /// height: there they would change faster than its pixels and alias (a small preview or thumbnail streaked), so each
        /// pixel averages them over n x n points, as the shot drawn large and made smaller would. 1 from the reference up, at
        /// most 4 (N4N0's sketch::subsamples).</summary>
        internal static int SubSamples(float k) => k >= 1f ? 1 : Mathf.Clamp((int)Mathf.Ceil(1f / k), 1, 4);

        /// <summary>The pencil outline's Laplacian: its taps' distance in pixels (a pixel of the reference, but at least one of
        /// the shot's) and the gain that brings a wider one back to the reference's (a Laplacian grows with the square of
        /// its taps' distance). From the reference's height up, (k, 1) (N4N0's sketch::outline_taps).</summary>
        internal static (float taps, float gain) OutlineTaps(float k)
        {
            float taps = Mathf.Max(k, 1f);
            return (taps, (k / taps) * (k / taps));
        }

        /// <summary>The look over <paramref name="current"/>, into a temporary texture of the shot's size.</summary>
        internal static RenderTexture Draw(Material effects, Texture current, int width, int height, PhotoshootEffectSettings settings, bool ink,
            Func<int, int, RenderTextureFormat, RenderTexture> temporary)
        {
            float k = Mathf.Max(height / ReferenceHeight, 1e-3f);
            effects.SetTexture("_Turbulence", Tables());
            effects.SetFloat("_SketchSamples", SubSamples(k));
            var (taps, gain) = OutlineTaps(k);
            effects.SetVector("_SketchOutline", new Vector4(taps, gain, 0f, 0f));
            // The grey, premultiplied as (grey, alpha), kept in half floats and read texel by texel.
            var grey = Exact(temporary(width, height, RenderTextureFormat.ARGBHalf));
            float sigma;
            if (ink)
            {
                float bleed = Mathf.Clamp01(settings.Amount(PhotoshootEffect.InkBleed));
                effects.SetVector("_Sketch", new Vector4((2f + bleed * 12f) * k, k, settings.InkThreshold, settings.InkGrain));
                Graphics.Blit(current, grey, effects, InkRoughPass);
                sigma = (0.3f + bleed * 1.6f) * k;
            }
            else
            {
                effects.SetVector("_Sketch", new Vector4(Mathf.Clamp01(settings.Amount(PhotoshootEffect.Pencil)), settings.PencilOutline, settings.PencilDarkness, k));
                Graphics.Blit(current, grey, effects, PencilGreyPass);
                sigma = 1.3f * k;
            }

            effects.SetTexture("_SketchTex", Soften(effects, grey, sigma, width, height, temporary));
            var (inkColor, paper) = PhotoshootEffectSettings.InkColorPair(ink ? settings.InkColors : settings.PencilColors);
            // Encoded values as they are (SetColor would turn them linear in a linear project).
            effects.SetVector("_InkColor", new Vector4(inkColor.r / 255f, inkColor.g / 255f, inkColor.b / 255f, 0f));
            effects.SetVector("_PaperColor", new Vector4(paper.r / 255f, paper.g / 255f, paper.b / 255f, 0f));
            var next = temporary(width, height, RenderTextureFormat.ARGB32);
            Graphics.Blit(current, next, effects, ink ? InkPass : PencilPass);
            return next;
        }

        private static RenderTexture Exact(RenderTexture texture)
        {
            texture.filterMode = FilterMode.Point;
            texture.wrapMode = TextureWrapMode.Clamp;
            return texture;
        }

        // A gaussian of deviation sigma pixels as N4N0's blur::gaussian: its exact kernel up to 3, else three box blurs
        // closest to it; along the rows, then down the columns. Nothing under 0.3 pixels.
        private static Texture Soften(Material effects, RenderTexture grey, float sigma, int width, int height,
            Func<int, int, RenderTextureFormat, RenderTexture> temporary)
        {
            if (sigma < 0.3f) return grey;
            var passes = new List<(bool down, float[] weights)>();
            if (sigma <= 3f)
            {
                var kernel = GaussianKernel(sigma);
                passes.Add((false, kernel));
                passes.Add((true, kernel));
            }
            else
            {
                var widths = BoxWidths(sigma, 3);
                foreach (bool down in new[] { false, true })
                {
                    foreach (int w in widths)
                    {
                        var box = new float[w];
                        for (int i = 0; i < w; i++) box[i] = 1f / w;
                        passes.Add((down, box));
                    }
                }
            }

            RenderTexture from = grey;
            RenderTexture[] turns = { Exact(temporary(width, height, RenderTextureFormat.ARGBHalf)), Exact(temporary(width, height, RenderTextureFormat.ARGBHalf)) };
            var padded = new float[MaxTaps];
            for (int p = 0; p < passes.Count; p++)
            {
                var (down, weights) = passes[p];
                Array.Clear(padded, 0, MaxTaps);
                Array.Copy(weights, padded, Mathf.Min(weights.Length, MaxTaps));
                effects.SetFloatArray("_Kernel", padded);
                effects.SetVector("_Soften", new Vector4(weights.Length / 2, down ? 0f : 1f, down ? 1f : 0f, 0f));
                var to = turns[p % 2];
                Graphics.Blit(from, to, effects, SoftenPass);
                from = to;
            }
            return from;
        }

        /// <summary>The weights of a gaussian of deviation <paramref name="sigma"/>, out to three deviations, summing to one
        /// (N4N0's blur::gaussian_kernel).</summary>
        internal static float[] GaussianKernel(float sigma)
        {
            int r = (int)Mathf.Max(Mathf.Ceil(sigma * 3f), 1f);
            var k = new float[2 * r + 1];
            float sum = 0f;
            for (int i = -r; i <= r; i++)
            {
                k[i + r] = Mathf.Exp(-(i * i) / (2f * sigma * sigma));
                sum += k[i + r];
            }
            for (int i = 0; i < k.Length; i++) k[i] /= sum;
            return k;
        }

        /// <summary>The odd widths of <paramref name="n"/> box blurs closest to a gaussian (N4N0's blur::box_widths).</summary>
        internal static int[] BoxWidths(float sigma, int n)
        {
            float ideal = Mathf.Sqrt(12f * sigma * sigma / n + 1f);
            int lower = (int)Mathf.Floor(ideal);
            if (lower % 2 == 0) lower -= 1;
            lower = Mathf.Max(lower, 1);
            int upper = lower + 2;
            float l = lower;
            float mIdeal = (12f * sigma * sigma - n * l * l - 4f * n * l - 3f * n) / (-4f * l - 4f);
            int m = (int)Mathf.Clamp((float)Math.Round(mIdeal, MidpointRounding.AwayFromZero), 0f, n);
            var widths = new int[n];
            for (int i = 0; i < n; i++) widths[i] = i < m ? lower : upper;
            return widths;
        }

        /// <summary>The four seeds' <c>feTurbulence</c> tables, one row each: a seed's lattice, then the x and y of each
        /// channel's gradients (exact floats, read texel by texel).</summary>
        internal static Texture2D Tables()
        {
            if (tables != null) return tables;
            tables = new Texture2D(Lattice, Seeds.Length * RowsPerSeed, TextureFormat.RFloat, false, true)
            {
                name = "Orbiters Photoshoot Turbulence", hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
            var values = new float[Lattice * Seeds.Length * RowsPerSeed];
            for (int s = 0; s < Seeds.Length; s++)
            {
                var rows = Turbulence(Seeds[s]);
                Array.Copy(rows, 0, values, s * RowsPerSeed * Lattice, rows.Length);
            }
            tables.SetPixelData(values, 0);
            tables.Apply(false, true);
            return tables;
        }

        /// <summary>SVG 1.1's <c>feTurbulence</c> init for a seed: the shuffled lattice and four channels' unit gradients,
        /// as rows of <see cref="Lattice"/> values (Chrome's and Firefox's code make the same ones).</summary>
        internal static float[] Turbulence(long seed)
        {
            const long M = 2147483647;
            const int B = 256;
            long Random(long s)
            {
                long r = 16807 * (s % 127773) - 2836 * (s / 127773);
                return r <= 0 ? r + M : r;
            }

            if (seed <= 0) seed = -(seed % (M - 1)) + 1;
            if (seed > M - 1) seed = M - 1;
            var selector = new int[Lattice];
            var gradient = new double[4, Lattice, 2];
            for (int c = 0; c < 4; c++)
            {
                for (int i = 0; i < B; i++)
                {
                    selector[i] = i;
                    for (int j = 0; j < 2; j++)
                    {
                        seed = Random(seed);
                        gradient[c, i, j] = (double)((seed % (B * 2)) - B) / B;
                    }
                    double n = Math.Sqrt(gradient[c, i, 0] * gradient[c, i, 0] + gradient[c, i, 1] * gradient[c, i, 1]);
                    gradient[c, i, 0] /= n;
                    gradient[c, i, 1] /= n;
                }
            }
            for (int i = B - 1; i > 0; i--)
            {
                int k = selector[i];
                seed = Random(seed);
                int j = (int)(seed % B);
                selector[i] = selector[j];
                selector[j] = k;
            }
            for (int i = 0; i < B + 2; i++)
            {
                selector[B + i] = selector[i];
                for (int c = 0; c < 4; c++)
                {
                    gradient[c, B + i, 0] = gradient[c, i, 0];
                    gradient[c, B + i, 1] = gradient[c, i, 1];
                }
            }

            var rows = new float[RowsPerSeed * Lattice];
            for (int i = 0; i < Lattice; i++)
            {
                rows[i] = selector[i];
                for (int c = 0; c < 4; c++)
                {
                    rows[(1 + 2 * c) * Lattice + i] = (float)gradient[c, i, 0];
                    rows[(2 + 2 * c) * Lattice + i] = (float)gradient[c, i, 1];
                }
            }
            return rows;
        }
    }
}
