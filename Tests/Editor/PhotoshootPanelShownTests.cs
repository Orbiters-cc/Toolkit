using NUnit.Framework;
using Orbiters.Toolkit.Editor.Photoshoot;
using UnityEngine;

namespace Orbiters.Toolkit.Editor.Tests
{
    public sealed class PhotoshootPanelShownTests
    {
        // A live banner of one-pixel black and white columns, the worst case for a shot shrunk to the panel.
        private static RenderTexture Stripes(int width, int height)
        {
            var px = new Color32[width * height];
            for (int i = 0; i < px.Length; i++) px[i] = (i % width) % 2 == 0 ? new Color32(0, 0, 0, 255) : new Color32(255, 255, 255, 255);
            var t = new Texture2D(width, height, TextureFormat.RGBA32, false, false);
            t.SetPixels32(px);
            t.Apply();
            var rt = new RenderTexture(width, height, 0, RenderTextureFormat.ARGB32) { useMipMap = false, autoGenerateMips = false };
            rt.Create();
            Graphics.Blit(t, rt);
            Object.DestroyImmediate(t);
            return rt;
        }

        private static Color32[] Read(RenderTexture rt, int mip)
        {
            int w = Mathf.Max(1, rt.width >> mip), h = Mathf.Max(1, rt.height >> mip);
            var level = new RenderTexture(w, h, 0, RenderTextureFormat.ARGB32);
            level.Create();
            Graphics.CopyTexture(rt, 0, mip, level, 0, 0);
            var previous = RenderTexture.active;
            RenderTexture.active = level;
            var read = new Texture2D(w, h, TextureFormat.RGBA32, false, false);
            read.ReadPixels(new Rect(0, 0, w, h), 0, 0, false);
            read.Apply();
            RenderTexture.active = previous;
            var px = read.GetPixels32();
            Object.DestroyImmediate(read);
            level.Release();
            Object.DestroyImmediate(level);
            return px;
        }

        [Test]
        public void TheLiveBannerIsShownFromACopyWithMipmapsAndLeftAsItIs()
        {
            var live = Stripes(64, 36);
            RenderTexture shown = null;
            try
            {
                var before = Read(live, 0);
                var texture = PhotoshootPanel.Shown(live, ref shown);
                Assert.That(texture, Is.SameAs(shown));
                Assert.That(shown.useMipMap && shown.filterMode == FilterMode.Trilinear, Is.True);
                Assert.That(Read(shown, 0), Is.EqualTo(before), "full size: the same pixels");
                Assert.That(Read(live, 0), Is.EqualTo(before), "the live texture is untouched");
                // Shrunk four times, the stripes are their average grey, not black or white columns.
                foreach (var p in Read(shown, 2)) Assert.That(p.r, Is.InRange(100, 200));
                // A next frame reuses the copy.
                Assert.That(PhotoshootPanel.Shown(live, ref shown), Is.SameAs(texture));
                // A captured picture is shown as it is.
                var captured = new Texture2D(4, 4);
                Assert.That(PhotoshootPanel.Shown(captured, ref shown), Is.SameAs(captured));
                Object.DestroyImmediate(captured);
            }
            finally
            {
                live.Release();
                Object.DestroyImmediate(live);
                if (shown != null) { shown.Release(); Object.DestroyImmediate(shown); }
            }
        }
    }
}
