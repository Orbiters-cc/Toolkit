using System;
using System.Collections.Generic;
using NUnit.Framework;
using Orbiters.Toolkit.Editor.Photoshoot;
using UnityEngine;

namespace Orbiters.Toolkit.Editor.Tests
{
    /// <summary>Ambient occlusion and depth of field drawn on known shapes: what is flat stays as it is, what is out of focus is
    /// blurred without noise.</summary>
    public sealed class PhotoshootDepthEffectsTests
    {
        private const int W = 480, H = 360, Layer = 31;
        private readonly List<UnityEngine.Object> made = new List<UnityEngine.Object>();

        [TearDown]
        public void Clean()
        {
            foreach (var o in made)
                if (o != null) UnityEngine.Object.DestroyImmediate(o);
            made.Clear();
        }

        private T Made<T>(T o) where T : UnityEngine.Object
        {
            made.Add(o);
            return o;
        }

        // A square of one colour, unlit, its normals towards its visible side (1), against it (-1) or missing (0).
        private void Square(Vector3 at, Quaternion turn, float size, Color color, int normals = 1)
        {
            var mesh = Made(new Mesh
            {
                vertices = new[] { new Vector3(-.5f, -.5f), new Vector3(.5f, -.5f), new Vector3(-.5f, .5f), new Vector3(.5f, .5f) },
                triangles = new[] { 0, 2, 1, 2, 3, 1 },
            });
            var n = Vector3.back * normals;
            mesh.normals = new[] { n, n, n, n };
            var go = Made(new GameObject("square", typeof(MeshFilter), typeof(MeshRenderer)) { layer = Layer });
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            go.GetComponent<MeshRenderer>().sharedMaterial = Made(new Material(Shader.Find("Unlit/Color")) { color = color });
            go.transform.SetPositionAndRotation(at, turn);
            go.transform.localScale = Vector3.one * size;
        }

        // The shot with these effects, from 3 m before the origin: green, 0 to 255, rows from the bottom.
        private Func<int, int, float> Shot(PhotoshootEffectSettings settings, float focus = 3f)
        {
            var camera = Made(new GameObject("camera")).AddComponent<Camera>();
            camera.enabled = false;
            camera.transform.position = new Vector3(0f, 0f, -3f);
            camera.fieldOfView = 26f;
            camera.aspect = (float)W / H;
            camera.nearClipPlane = 0.03f;
            camera.farClipPlane = 50f;
            camera.cullingMask = 1 << Layer;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.19f, 0.19f, 0.19f, 1f);
            var scene = Made(new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32));
            var after = Made(new RenderTexture(W, H, 0, RenderTextureFormat.ARGB32));
            RenderTexture depth = null;
            camera.targetTexture = scene;
            camera.Render();
            camera.targetTexture = null;
            PhotoshootEffects.RenderDepth(camera, settings, ref depth, W, H);
            PhotoshootEffects.Apply(scene, after, depth, camera, focus, settings, true);
            if (depth != null) Made(depth);
            var read = Made(new Texture2D(W, H, TextureFormat.RGBA32, false));
            RenderTexture.active = after;
            read.ReadPixels(new Rect(0, 0, W, H), 0, 0);
            RenderTexture.active = null;
            var px = read.GetPixels32();
            return (x, y) => px[y * W + x].g;
        }

        private static PhotoshootEffectSettings With(PhotoshootEffect effect, float amount)
        {
            var s = new PhotoshootEffectSettings();
            s.SetOn(effect, true);
            s.SetAmount(effect, amount);
            return s;
        }

        [Test]
        public void OcclusionLeavesAFlatSurfaceAsItIs([Values(1, -1, 0)] int normals, [Values(false, true)] bool turned)
        {
            Square(Vector3.zero, turned ? Quaternion.Euler(22f, 43f, 0f) : Quaternion.identity, 1.2f, new Color(0.6f, 0.6f, 0.6f), normals);
            var without = Shot(new PhotoshootEffectSettings());
            var with = Shot(With(PhotoshootEffect.AmbientOcclusion, 0.5f));
            for (int y = H * 2 / 5; y < H * 3 / 5; y += 7)
            for (int x = W * 2 / 5; x < W * 3 / 5; x += 7)
                Assert.That(with(x, y), Is.EqualTo(without(x, y)).Within(1f), $"at {x}, {y}");
        }

        [Test]
        public void OcclusionDarkensWhereSurfacesMeet()
        {
            // A corner: two squares at right angles, open towards the camera.
            Square(new Vector3(-0.35f, 0f, 0f), Quaternion.Euler(0f, -45f, 0f), 1f, new Color(0.6f, 0.6f, 0.6f));
            Square(new Vector3(0.35f, 0f, 0f), Quaternion.Euler(0f, 45f, 0f), 1f, new Color(0.6f, 0.6f, 0.6f));
            var with = Shot(With(PhotoshootEffect.AmbientOcclusion, 1f));
            Assert.That(with(W / 2 + 4, H / 2), Is.LessThan(with(W / 2 + 110, H / 2) - 15f));
        }

        [Test]
        public void ALightOutOfFocusSpreadsSmoothlyAndWhatIsInFocusStays()
        {
            Square(new Vector3(-0.3f, 0f, 0f), Quaternion.identity, 0.5f, new Color(0.6f, 0.6f, 0.6f));
            Square(new Vector3(0.8f, 0f, 3f), Quaternion.identity, 0.12f, Color.white);
            Square(new Vector3(0f, 0f, 6f), Quaternion.identity, 8f, new Color(0.1f, 0.1f, 0.1f));
            var without = Shot(new PhotoshootEffectSettings());
            var with = Shot(With(PhotoshootEffect.DepthOfField, 3f));
            int sharpX = W / 2 - 78;
            Assert.That(with(sharpX, H / 2), Is.EqualTo(without(sharpX, H / 2)).Within(1f), "in focus");
            int brightest = 0;
            for (int x = W / 2; x < W; x++) if (without(x, H / 2) > 250f) brightest = x;
            Assert.That(brightest, Is.GreaterThan(0));
            Assert.That(with(brightest - 2, H / 2), Is.LessThan(200f), "out of focus");
            // No noise: each pixel is close to what is around it.
            for (int y = H / 2 - 60; y < H / 2 + 60; y++)
            for (int x = brightest - 60; x < Mathf.Min(brightest + 60, W - 2); x++)
            {
                float around = (with(x - 1, y) + with(x + 1, y) + with(x, y - 1) + with(x, y + 1)) * 0.25f;
                Assert.That(with(x, y), Is.EqualTo(around).Within(6f), $"at {x}, {y}");
            }
        }
    }
}
