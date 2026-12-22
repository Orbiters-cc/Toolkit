using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Orbiters.Toolkit.Editor.Photoshoot
{
    /// <summary>
    /// A rendered frame as Orbiters - N4N0 receives it: read back to the CPU at a size, the text composited over it, and the
    /// shot's three strongest colours (for the text's colour swatches). Shared by the editor's remote and N4N0's studio player.
    /// </summary>
    internal static class PhotoshootFrames
    {
        /// <param name="upload">False when only its pixels are read afterwards: not sent back to the GPU.</param>
        internal static Texture2D ReadTexture2D(Texture source, int width, int height, bool upload = true)
        {
            var previous = RenderTexture.active;
            if (source is RenderTexture rt && rt.width == width && rt.height == height)
            {
                try
                {
                    RenderTexture.active = rt;
                    var tex = new Texture2D(width, height, TextureFormat.RGBA32, false, false);
                    tex.ReadPixels(new Rect(0, 0, width, height), 0, 0, false);
                    if (upload) tex.Apply(false, false);
                    return tex;
                }
                finally
                {
                    RenderTexture.active = previous;
                }
            }
            var temp = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Default);
            try
            {
                Graphics.Blit(source, temp);
                RenderTexture.active = temp;
                var tex = new Texture2D(width, height, TextureFormat.RGBA32, false, false);
                tex.ReadPixels(new Rect(0, 0, width, height), 0, 0, false);
                if (upload) tex.Apply(false, false);
                return tex;
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(temp);
            }
        }

        /// <summary>A picture's RGBA bytes, its top row first, as N4N0 shows them (Unity keeps the bottom one first).</summary>
        internal static byte[] RawRows(Texture2D picture)
        {
            int row = picture.width * 4, rows = picture.height;
            var source = picture.GetRawTextureData<byte>();
            var data = new byte[row * rows];
            for (int y = 0; y < rows; y++) Unity.Collections.NativeArray<byte>.Copy(source, (rows - 1 - y) * row, data, y * row, row);
            return data;
        }

        internal static void CompositePixels(Texture2D picture, Texture2D overlay, Rect bounds)
        {
            var source = overlay.GetPixels();
            int left = Mathf.RoundToInt(bounds.x);
            int bottom = Mathf.RoundToInt(picture.height - bounds.yMax);
            int x0 = Mathf.Max(0, left), y0 = Mathf.Max(0, bottom);
            int x1 = Mathf.Min(picture.width, left + overlay.width), y1 = Mathf.Min(picture.height, bottom + overlay.height);
            if (x1 <= x0 || y1 <= y0) return;
            var target = picture.GetPixels(x0, y0, x1 - x0, y1 - y0);
            for (int y = y0; y < y1; y++)
            {
                for (int x = x0; x < x1; x++)
                {
                    var s = source[(y - bottom) * overlay.width + (x - left)];
                    if (s.a <= 0f) continue;
                    int i = (y - y0) * (x1 - x0) + (x - x0);
                    var d = target[i];
                    float a = s.a + d.a * (1f - s.a);
                    target[i] = a <= 0f ? Color.clear : new Color(
                        (s.r * s.a + d.r * d.a * (1f - s.a)) / a,
                        (s.g * s.a + d.g * d.a * (1f - s.a)) / a,
                        (s.b * s.a + d.b * d.a * (1f - s.a)) / a, a);
                }
            }
            picture.SetPixels(x0, y0, x1 - x0, y1 - y0, target);
            picture.Apply(false, false);
        }

        internal static List<float[]> ExtractShotColors(Texture source)
        {
            const int w = 24, h = 18;
            var read = ReadTexture2D(source, w, h);
            try
            {
                var bins = new Dictionary<int, (float weight, Color sum)>();
                foreach (var pixel in read.GetPixels())
                {
                    Color.RGBToHSV(pixel, out float hue, out float sat, out float val);
                    if (sat < .35f || val < .3f) continue;
                    int bin = Mathf.FloorToInt(hue * 12f) % 12;
                    bins.TryGetValue(bin, out var entry);
                    bins[bin] = (entry.weight + sat * val, entry.sum + pixel * (sat * val));
                }
                return bins.OrderByDescending(b => b.Value.weight).Take(3).Select(b =>
                {
                    var mean = b.Value.sum / b.Value.weight;
                    Color.RGBToHSV(mean, out float hue, out float sat, out float val);
                    var c = Color.HSVToRGB(hue, Mathf.Max(sat, .55f), Mathf.Max(val, .85f));
                    return new[] { c.r, c.g, c.b };
                }).ToList();
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(read);
            }
        }
    }
}
