using NUnit.Framework;
using Orbiters.Toolkit.Editor;
using UnityEngine;

public sealed class SkinnedMeshBoundsTests
{
    // 2 mm in the world on each axis, whatever the scale on it: a bone at (100, 1, 0.5) pads 0.00002, 0.002 and 0.004 of
    // its own units.
    [Test]
    public void TheMarginIsTwoMillimetresInTheWorldOnEachAxis()
    {
        var toWorld = Matrix4x4.TRS(new Vector3(3, 1, 2), Quaternion.Euler(20, 40, 60), new Vector3(100, 1, .5f));
        var margin = SkinnedMeshBounds.Margin(toWorld, 0f);
        for (int axis = 0; axis < 3; axis++)
        {
            float world = margin[axis] * ((Vector3)toWorld.GetColumn(axis)).magnitude;
            Assert.That(world, Is.EqualTo(0.002f).Within(1e-8f), "axis " + axis);
        }
        Assert.That(SkinnedMeshBounds.Margin(toWorld, .01f), Is.EqualTo(new Vector3(.01f, .01f, .01f)), "at least the share of the mesh's size");
    }

    // An axis flattened to nothing has no world length to pad: the margin stays finite.
    [Test]
    public void AnAxisAtScaleZeroGetsAFiniteMargin()
    {
        var margin = SkinnedMeshBounds.Margin(Matrix4x4.Scale(new Vector3(1, 0, 2)), 0f);
        Assert.That(float.IsNaN(margin.y) || float.IsInfinity(margin.y), Is.False);
        Assert.That(margin.y, Is.EqualTo(0f));
        Assert.That(margin.x, Is.EqualTo(0.002f));
        Assert.That(margin.z, Is.EqualTo(0.001f));
        Assert.That(SkinnedMeshBounds.Margin(Matrix4x4.Scale(new Vector3(1, 0, 2)), .005f).y, Is.EqualTo(.005f));
    }

    // At scale 1 (float noise included) the bounds are bit for bit what they were with one margin for every axis.
    [Test]
    public void AtScaleOneTheBoundsAreBitIdenticalToTheEvenMargin()
    {
        var root = new GameObject("Bounds");
        var mesh = new Mesh { vertices = new[] { new Vector3(.1f, .2f, .3f), new Vector3(-.4f, .5f, .06f), new Vector3(.7f, -.08f, .9f) }, triangles = new[] { 0, 1, 2 } };
        try
        {
            var renderer = root.AddComponent<SkinnedMeshRenderer>();
            renderer.sharedMesh = mesh;
            // A turned space: its axes' lengths are 1 only within float noise.
            var noisy = Matrix4x4.TRS(Vector3.zero, Quaternion.Euler(10, 70, 33), Vector3.one);
            foreach (float least in new[] { 0f, .0001f, .002f, .05f })
                Assert.That(SkinnedMeshBounds.Margin(noisy, least).Equals(Vector3.one * Mathf.Max(0.002f, least)), Is.True, "least " + least);
            SkinnedMeshBounds.Refresh(renderer, mesh.vertices);
            var expected = new Bounds(mesh.vertices[0], Vector3.zero);
            expected.Encapsulate(mesh.vertices[1]); expected.Encapsulate(mesh.vertices[2]);
            expected.Expand(Mathf.Max(0.002f, expected.size.magnitude * 0.02f));
            Assert.That(renderer.localBounds.center.Equals(expected.center), Is.True, "center");
            Assert.That(renderer.localBounds.extents.Equals(expected.extents), Is.True, "extents");
        }
        finally
        {
            Object.DestroyImmediate(root);
            Object.DestroyImmediate(mesh);
        }
    }
}
