using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Orbiters.Toolkit.Editor.Tests;
using Orbiters.Toolkit.Editor.VRChat;
using Orbiters.Toolkit.Editor.VRChat.Attachments;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using UnityEngine.SceneManagement;
using VRC.SDK3.Avatars.Components;
using VRC.SDK3.Avatars.ScriptableObjects;
using VRC.SDK3.Dynamics.Constraint.Components;
using Object = UnityEngine.Object;

// N4N0's capture kit and camera rig (contracts Docs/rig-frames.md, N4N0's capture kit): the rig and its cameras in the
// prefab, the controller and parameters Orbiters - N4N0 drives, the kit made for the avatar as it is built, the shaders
// as the contracts have them. What the kit draws into a camera's frames is checked in Mixer, which has the contracts'
// decoders (N4N0CaptureKitTests).
public class N4N0CaptureTests
{
    private TestUndoSandbox sandbox;
    private string folder;
    private Scene scene;
    private readonly List<Object> owned = new List<Object>();

    [SetUp]
    public void SetUp()
    {
        sandbox = TestUndoSandbox.Begin();
        folder = "Assets/__OrbitersN4N0CaptureTest-" + Guid.NewGuid().ToString("N");
        scene = EditorSceneManager.NewPreviewScene();
    }

    [TearDown]
    public void TearDown()
    {
        foreach (var o in owned) if (o != null) Object.DestroyImmediate(o);
        EditorSceneManager.ClosePreviewScene(scene);
        AssetDatabase.DeleteAsset(folder);
        sandbox.End();
    }

    [Test]
    public void N4N0CarriesTheRigAndTheKitsRenderer()
    {
        if (VrcFury.Writer == null) Assert.Ignore("Requires the VRCFury integration.");
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(N4N0Installer.CreatePrefab(folder, drone: true));
        var root = prefab.transform;
        Assert.IsTrue(N4N0Installer.HasCapture(root));
        Assert.AreEqual(root, root.Find(N4N0Installer.Capture).parent, "Beside Shown: hiding N4N0 leaves capture working");
        var rig = root.Find(N4N0Installer.CaptureRigPath);
        var constraint = rig.GetComponent<VRCParentConstraint>();
        Assert.AreEqual(1, constraint.Sources.Count, "the hips alone (VRChat leaves a source without a transform out of an upload)");
        Assert.AreEqual(1f, constraint.Sources[0].Weight);
        var renderer = root.Find(N4N0Installer.RigRendererPath).GetComponent<MeshRenderer>();
        Assert.IsFalse(renderer.enabled);
        Assert.AreEqual(N4N0Installer.RigShaderName, renderer.sharedMaterial.shader.name);
        Assert.IsTrue(renderer.sharedMaterial.shader.isSupported, "the rig's shader compiles");
        for (int face = 1; face <= 6; face++)
        {
            var camera = root.Find(N4N0Installer.RigFacePath(face)).GetComponent<Camera>();
            Assert.IsFalse(camera.enabled, "off until the rig layer");
            Assert.AreEqual((N4N0Installer.RigNear, N4N0Installer.RigFar, -100f), (camera.nearClipPlane, camera.farClipPlane, camera.depth));
            AssertFaceProjection(camera, face);
            Assert.Less(Vector3.Distance(camera.transform.localRotation * Vector3.forward, N4N0Installer.RigBases[face - 1, 2]), 1e-5f, "face " + face + " forward");
            Assert.Less(Vector3.Distance(camera.transform.localRotation * Vector3.up, N4N0Installer.RigBases[face - 1, 1]), 1e-5f, "face " + face + " up");
            Assert.AreSame(camera.targetTexture, renderer.sharedMaterial.GetTexture("_OrbitersRigFace" + face));
            Assert.AreEqual(RenderTextureFormat.ARGBHalf, camera.targetTexture.format, "HDR: the world's tonemapping treats the faces as the scene");
            StringAssert.StartsWith(folder + "/", AssetDatabase.GetAssetPath(camera.targetTexture));
        }
        var kit = root.Find(N4N0Installer.CaptureKitPath).GetComponent<SkinnedMeshRenderer>();
        Assert.IsFalse(kit.enabled);
        Assert.IsNull(kit.sharedMesh, "made for the avatar as it is built");
        Assert.AreEqual(N4N0Installer.KitShaderName, kit.sharedMaterial.shader.name);
        Assert.IsTrue(kit.sharedMaterial.shader.isSupported, "the kit's shader compiles");
        // Nothing from the Toolkit's package: a gallery package carries it all.
        Assert.IsFalse(AssetDatabase.GetDependencies(AssetDatabase.GetAssetPath(prefab), true).Any(p => p.StartsWith("Packages/orbiters.", StringComparison.Ordinal)));
    }

    /// <summary>
    /// A face's camera projects as the contracts say (their <c>rig::PROJECTION</c>, the strip's words and what training's
    /// cameras are made from), through Unity's own matrix on the render texture, not a formula of ours.
    /// </summary>
    private static void AssertFaceProjection(Camera camera, int face)
    {
        Assert.AreEqual((N4N0Installer.RigFaceWidth, N4N0Installer.RigFaceHeight), (camera.targetTexture.width, camera.targetTexture.height), "face " + face);
        Assert.IsTrue(camera.usePhysicalProperties && camera.gateFit == Camera.GateFitMode.None, "face " + face + " stretches its sensor onto the texture");
        Assert.AreEqual(0.990625f, camera.projectionMatrix[0, 0], 2e-5f, "face " + face + " P00");
        Assert.AreEqual(0.96f, camera.projectionMatrix[1, 1], 2e-5f, "face " + face + " P11");
        Assert.AreEqual(0f, camera.projectionMatrix[0, 2], 1e-6f, "face " + face + " P02");
        Assert.AreEqual(0f, camera.projectionMatrix[1, 2], 1e-6f, "face " + face + " P12");
    }

    /// <summary>
    /// An N4N0 of an older release carries 512 px square faces at 90°, an older shader in its folder. An upload with this
    /// Toolkit gives its build copy the frame-filling layout, and the placed N4N0's own files stay as they are.
    /// </summary>
    [Test]
    public void AnUploadBringsAnOlderN4N0sRigToTheFillingLayout()
    {
        if (VrcFury.Writer == null) Assert.Ignore("Requires the VRCFury integration.");
        var (avatar, n4n0) = Placed();
        // As N4N0 up to 1.0.x was built.
        var old = new RenderTexture(512, 512, 24, RenderTextureFormat.ARGBHalf);
        AssetDatabase.CreateAsset(old, folder + "/old face.renderTexture");
        for (int face = 1; face <= 6; face++)
        {
            var camera = n4n0.Find(N4N0Installer.RigFacePath(face)).GetComponent<Camera>();
            camera.usePhysicalProperties = false;
            camera.fieldOfView = 90f;
            camera.targetTexture = old;
        }
        var copy = Object.Instantiate(avatar.gameObject);
        SceneManager.MoveGameObjectToScene(copy, scene);
        var built = copy.transform.Find(n4n0.name);
        var before = built.Find(N4N0Installer.RigRendererPath).GetComponent<MeshRenderer>().sharedMaterial;
        N4N0Installer.BuildCaptureKit(built, copy.GetComponent<Animator>(), "Older N4N0 avatar", folder + "/Kits");
        var renderer = built.Find(N4N0Installer.RigRendererPath).GetComponent<MeshRenderer>();
        Assert.AreNotSame(before, renderer.sharedMaterial, "the upload's own material");
        Assert.AreEqual(N4N0Installer.RigShaderName, renderer.sharedMaterial.shader.name);
        Assert.IsTrue(renderer.sharedMaterial.shader.isSupported, "the copy of the shader compiles");
        for (int face = 1; face <= 6; face++)
        {
            var camera = built.Find(N4N0Installer.RigFacePath(face)).GetComponent<Camera>();
            AssertFaceProjection(camera, face);
            Assert.AreSame(camera.targetTexture, renderer.sharedMaterial.GetTexture("_OrbitersRigFace" + face));
            StringAssert.StartsWith(folder + "/Kits/Older N4N0 avatar/", AssetDatabase.GetAssetPath(camera.targetTexture));
            // The placed one is untouched: this is a build copy's business.
            Assert.AreEqual(512, n4n0.Find(N4N0Installer.RigFacePath(face)).GetComponent<Camera>().targetTexture.width);
        }
        // Built again (another upload): the same files.
        var first = renderer.sharedMaterial;
        N4N0Installer.BuildCaptureKit(built, copy.GetComponent<Animator>(), "Older N4N0 avatar", folder + "/Kits");
        Assert.AreSame(first, renderer.sharedMaterial);
    }

    /// <summary>
    /// What a real render does with the contracts' geometry: a marker placed where the contracts' projection says a
    /// tile pixel looks ends up on that pixel of the camera's render texture, on Unity's own rasteriser.
    /// </summary>
    [Test]
    public void AFaceCamerasRenderPutsAPointWhereTheContractsProjectionSays()
    {
        var holder = new GameObject("Face camera test");
        var marker = GameObject.CreatePrimitive(PrimitiveType.Cube);
        var target = new RenderTexture(N4N0Installer.RigFaceWidth, N4N0Installer.RigFaceHeight, 24, RenderTextureFormat.ARGB32);
        try
        {
            var camera = holder.AddComponent<Camera>();
            camera.targetTexture = target;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.black;
            camera.nearClipPlane = N4N0Installer.RigNear;
            camera.farClipPlane = N4N0Installer.RigFar;
            var shader = Shader.Find("Unlit/Color");
            Assume.That(shader, Is.Not.Null);
            marker.GetComponent<MeshRenderer>().sharedMaterial = new Material(shader) { color = Color.white };
            N4N0Installer.SetRigProjection(camera);
            const float p00 = 0.990625f, p11 = 0.96f;
            {
                // Pixel (500, 90) of the picture (top-down), 8 m along the camera's axis.
                float depth = 8f, x = 500f, y = 90f;
                float nx = 2f * (x + 0.5f) / target.width - 1f, ny = 1f - 2f * (y + 0.5f) / target.height;
                marker.transform.position = new Vector3(nx / p00 * depth, ny / p11 * depth, depth);
                marker.transform.localScale = Vector3.one * (depth * 6f / (target.height * 0.5f * p11));
                camera.Render();
                RenderTexture.active = target;
                var read = new Texture2D(target.width, target.height, TextureFormat.RGBA32, false);
                read.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                RenderTexture.active = null;
                float sumX = 0, sumY = 0, n = 0;
                for (int j = 0; j < target.height; j++)
                    for (int i = 0; i < target.width; i++)
                        if (read.GetPixel(i, j).r > 0.5f) { sumX += i; sumY += target.height - 1 - j; n++; }
                Object.DestroyImmediate(read);
                Assert.Greater(n, 4f, "the marker is in the picture");
                Assert.AreEqual(x, sumX / n, 1f, "column, P00 " + p00);
                Assert.AreEqual(y, sumY / n, 1f, "row, P11 " + p11);
            }
            // Stretched pixels: a large cube straight ahead, its front face seen square-on, is as much wider than high as fx over fy.
            marker.transform.position = new Vector3(0f, 0f, 8f);
            marker.transform.localScale = Vector3.one * 4f;
            camera.Render();
            RenderTexture.active = target;
            var whole = new Texture2D(target.width, target.height, TextureFormat.RGBA32, false);
            whole.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
            RenderTexture.active = null;
            int wide = 0, high = 0;
            for (int i = 0; i < target.width; i++) if (whole.GetPixel(i, target.height / 2).r > 0.5f) wide++;
            for (int j = 0; j < target.height; j++) if (whole.GetPixel(target.width / 2, j).r > 0.5f) high++;
            Object.DestroyImmediate(whole);
            Assert.AreEqual((0.5f * target.width * p00) / (0.5f * target.height * p11), (float)wide / high, 0.03f, "wider than high by fx over fy");
        }
        finally
        {
            RenderTexture.active = null;
            Object.DestroyImmediate(holder);
            Object.DestroyImmediate(marker);
            target.Release();
            Object.DestroyImmediate(target);
        }
    }

    [Test]
    public void OrbitersN4N0DrivesItThroughLocalParameters()
    {
        if (VrcFury.Writer == null) Assert.Ignore("Requires the VRCFury integration.");
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(N4N0Installer.CreatePrefab(folder, drone: true));
        CollectionAssert.AreEqual(new[]
        {
            "N4N0/Capture/Record", "N4N0/Capture/Depth", "N4N0/Capture/Follow", "N4N0/Capture/Rig", "N4N0/Capture/RigX", "N4N0/Capture/RigY", "N4N0/Capture/RigZ",
            "N4N0/Capture/RigYaw",
        }, N4N0Installer.CaptureParameters, "the contracts' n4n0::params::CAPTURE");
        var parameters = AssetDatabase.LoadAssetAtPath<VRCExpressionParameters>(folder + "/Parameters.asset");
        var full = VrcFury.Features(prefab).Single(f => f.kind == "FullController").feature;
        foreach (string name in N4N0Installer.CaptureParameters)
        {
            var p = parameters.parameters.Single(q => q.name == name);
            Assert.IsFalse(p.networkSynced || p.saved, name + ": local and never saved");
            Assert.AreEqual(name.StartsWith("N4N0/Capture/Rig", StringComparison.Ordinal) && name != N4N0Installer.CaptureRig ? VRCExpressionParameters.ValueType.Float : VRCExpressionParameters.ValueType.Bool, p.valueType, name);
            Assert.IsTrue(VrcFury.IsGlobalParameter(full, name), name + " keeps its name for OSC");
        }
        // No parameter is also a folder (VRChat's OSCQuery leaves such a parameter out).
        var names = parameters.parameters.Select(p => p.name).ToList();
        Assert.IsFalse(names.Any(a => names.Any(b => b.StartsWith(a + "/", StringComparison.Ordinal))), "a parameter that is also a folder");
        // Under More, with the hand player's toggle (eight controls on the first page).
        var record = AssetDatabase.LoadAssetAtPath<VRCExpressionsMenu>(folder + "/Menu.asset").controls.Single().subMenu.controls.Single(c => c.name == "More").subMenu.controls.Single(c => c.name == "Record");
        Assert.AreEqual((VRCExpressionsMenu.Control.ControlType.Toggle, N4N0Installer.CaptureRecord), (record.type, record.parameter.name));

        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(folder + "/N4N0.controller");
        var layers = controller.layers.ToDictionary(l => l.name, l => l.stateMachine);
        foreach (string layer in new[] { "Capture", "Capture local", "Capture rig", "Capture rig pose" }) Assert.IsTrue(layers.ContainsKey(layer), layer);
        float Value(AnimatorState state, string path, Type type, string property)
        {
            var curve = AnimationUtility.GetEditorCurve((AnimationClip)state.motion, EditorCurveBinding.FloatCurve(path, type, property));
            Assert.IsNotNull(curve, state.name + ": " + path + " " + property);
            return curve.Evaluate(0);
        }
        AnimatorState In(string layer, string state) => layers[layer].states.Select(s => s.state).Single(s => s.name == state);
        // The kit: drawn while recording, depth frames one in four, the rig's renderer with the same cadence.
        Assert.AreEqual("Off", layers["Capture"].defaultState.name);
        Assert.AreEqual(0f, Value(In("Capture", "Off"), N4N0Installer.CaptureKitPath, typeof(SkinnedMeshRenderer), "m_Enabled"));
        Assert.AreEqual(1f, Value(In("Capture", "Recording"), N4N0Installer.CaptureKitPath, typeof(SkinnedMeshRenderer), "m_Enabled"));
        // Never culled while recording: VRChat's camera is inside its bounds wherever it looks; 4 m otherwise.
        foreach (string extent in N4N0Installer.KitExtents)
        {
            Assert.AreEqual(2f, Value(In("Capture", "Off"), N4N0Installer.CaptureKitPath, typeof(SkinnedMeshRenderer), extent), extent);
            foreach (string state in new[] { "Recording", "Recording with depth frames" })
                Assert.AreEqual(5000f, Value(In("Capture", state), N4N0Installer.CaptureKitPath, typeof(SkinnedMeshRenderer), extent), state + " " + extent);
        }
        var depth = In("Capture", "Recording with depth frames");
        Assert.AreEqual(4f, Value(depth, N4N0Installer.CaptureKitPath, typeof(SkinnedMeshRenderer), "material._OrbitersDepthEvery"));
        Assert.AreEqual(4f, Value(depth, N4N0Installer.RigRendererPath, typeof(MeshRenderer), "material._OrbitersDepthEvery"), "rig frames are never depth frames");
        // The wearer's client only.
        Assert.AreEqual(1f, Value(In("Capture local", "Local"), N4N0Installer.CaptureKitPath, typeof(SkinnedMeshRenderer), "material._OrbitersLocal"));
        Assert.AreEqual("Remote", layers["Capture local"].defaultState.name);
        var rigOn = In("Capture rig", "Rig on");
        for (int face = 1; face <= 6; face++) Assert.AreEqual(1f, Value(rigOn, N4N0Installer.RigFacePath(face), typeof(Camera), "m_Enabled"));
        Assert.IsTrue(layers["Capture rig"].states.Single(s => s.state.name == "Rig off").state.transitions.Single().conditions.Any(c => c.parameter == "IsLocal"),
            "on only on the wearer's client");
        // At the hips until asked to follow: the hips' offsets all zero.
        Assert.AreEqual("At the hips", layers["Capture rig pose"].defaultState.name);
        foreach (string offset in new[] { "ParentPositionOffset.x", "ParentPositionOffset.y", "ParentPositionOffset.z", "ParentRotationOffset.y" })
            Assert.AreEqual(0f, Value(In("Capture rig pose", "At the hips"), N4N0Installer.CaptureRigPath, typeof(VRCParentConstraint), "Sources.source0." + offset), offset);
        // Following: placed by the four values, linear from -1 to 1 over ±4096 m and ±180°, in a direct tree with Write Defaults on.
        var pose = In("Capture rig pose", "Following");
        Assert.IsTrue(pose.writeDefaultValues, "a direct blend tree needs Write Defaults");
        var tree = (BlendTree)pose.motion;
        Assert.AreEqual(BlendTreeType.Direct, tree.blendType);
        Assert.IsTrue(tree.children.All(c => c.directBlendParameter == "N4N0/One"));
        var x = (BlendTree)tree.children.Single(c => ((BlendTree)c.motion).blendParameter == N4N0Installer.CaptureRigX).motion;
        CollectionAssert.AreEqual(new[] { -1f, 1f }, x.children.Select(c => c.threshold));
        var end = (AnimationClip)x.children[1].motion;
        var binding = AnimationUtility.GetCurveBindings(end).Single();
        Assert.AreEqual((N4N0Installer.CaptureRigPath, typeof(VRCParentConstraint), "Sources.source0.ParentPositionOffset.x"), (binding.path, binding.type, binding.propertyName));
        Assert.AreEqual(4096f, AnimationUtility.GetEditorCurve(end, binding).keys[0].value);
        var yaw = (BlendTree)tree.children.Single(c => ((BlendTree)c.motion).blendParameter == N4N0Installer.CaptureRigYaw).motion;
        Assert.AreEqual(180f, AnimationUtility.GetEditorCurve((AnimationClip)yaw.children[1].motion, AnimationUtility.GetCurveBindings((AnimationClip)yaw.children[1].motion).Single()).keys[0].value);
    }

    /// <summary>
    /// The kit as a PC build makes it: a triangle per humanoid bone skinned to it, the strip's, the band fill's and three
    /// header triangles on the hips, its material carrying the bones and the avatar's identity, its bounds around the
    /// rig, the rig resting at the hips.
    /// </summary>
    [Test]
    public void AnAvatarsBuildMakesTheKitForItsArmature()
    {
        if (VrcFury.Writer == null) Assert.Ignore("Requires the VRCFury integration.");
        var (avatar, n4n0) = Placed();
        var copy = Object.Instantiate(avatar.gameObject);
        SceneManager.MoveGameObjectToScene(copy, scene);
        var built = copy.transform.Find(n4n0.name);
        var animator = copy.GetComponent<Animator>();
        var smr = N4N0Installer.BuildCaptureKit(built, animator, "Kit test avatar", folder + "/Kits");
        Assert.IsNotNull(smr);
        Assert.IsFalse(smr.enabled, "the animator turns it on");
        var present = Enumerable.Range(0, 55).Where(b => animator.GetBoneTransform((HumanBodyBones)b) != null).ToList();
        Assert.AreEqual(present.Count, smr.bones.Length);
        Assert.AreSame(animator.GetBoneTransform(HumanBodyBones.Hips), smr.bones[0]);
        var mesh = smr.sharedMesh;
        Assert.AreEqual(3 * (5 + present.Count), mesh.vertexCount);
        var uvs = new List<Vector2>();
        mesh.GetUVs(0, uvs);
        Assert.AreEqual(new Vector2(N4N0Installer.StripKind, 0), uvs[0]);
        Assert.AreEqual(new Vector2(N4N0Installer.FillKind, 0), uvs[3]);
        CollectionAssert.AreEqual(present.Select(b => (float)b), Enumerable.Range(5, present.Count).Select(t => uvs[3 * t].x));
        // Skinned through the bind poses, each bone's triangle sits at the bone with axes one metre long.
        for (int t = 5; t < mesh.vertexCount / 3; t++)
        {
            int index = mesh.boneWeights[3 * t].boneIndex0;
            var bone = smr.bones[index];
            var toWorld = bone.localToWorldMatrix * mesh.bindposes[index];
            Vector3 o = toWorld.MultiplyPoint3x4(mesh.vertices[3 * t]), xAxis = toWorld.MultiplyPoint3x4(mesh.vertices[3 * t + 1]);
            Assert.Less(Vector3.Distance(bone.position, o), 1e-4f);
            Assert.Less(Vector3.Distance(bone.right, xAxis - o), 1e-4f);
        }
        var material = smr.sharedMaterial;
        Assert.AreEqual(N4N0Installer.MaskWords(N4N0Installer.CaptureMask(animator)), material.GetVector("_OrbitersBoneMask"));
        Assert.AreEqual(N4N0Installer.CaptureIdentity("Kit test avatar"), Mathf.RoundToInt(material.GetFloat("_OrbitersAvatarId")));
        StringAssert.StartsWith(folder + "/Kits/Kit test avatar/", AssetDatabase.GetAssetPath(material));
        StringAssert.StartsWith(folder + "/Kits/Kit test avatar/", AssetDatabase.GetAssetPath(mesh));
        // The kit's shader is this Toolkit's, written for the upload (an older N4N0's own copy gets the newer kit).
        Assert.AreEqual(N4N0Installer.KitShaderName, material.shader.name);
        Assert.IsTrue(material.shader.isSupported, "the copy of the kit's shader compiles");
        Assert.AreEqual(folder + "/Kits/Kit test avatar/N4N0 capture kit.shader", AssetDatabase.GetAssetPath(material.shader));
        StringAssert.Contains("_OrbitersProbeCoarse", System.IO.File.ReadAllText(AssetDatabase.GetAssetPath(material.shader)), "with the depth probe");
        Assert.AreSame(built.Find(N4N0Installer.CaptureRigPath), smr.rootBone, "its bounds stand around the rig");
        Assert.AreEqual(4f, smr.localBounds.size.x * Mathf.Abs(smr.rootBone.lossyScale.x), 1e-3f, "4 m in the world");
        var constraint = built.Find(N4N0Installer.CaptureRigPath).GetComponent<VRCParentConstraint>();
        Assert.AreSame(smr.bones[0], constraint.Sources[0].SourceTransform, "hanging from the hips");
        // Built again (another upload): the same files. The mesh is written anew, its material in place.
        string meshPath = AssetDatabase.GetAssetPath(mesh);
        var again = N4N0Installer.BuildCaptureKit(built, animator, "Kit test avatar", folder + "/Kits");
        Assert.AreEqual(meshPath, AssetDatabase.GetAssetPath(again.sharedMesh));
        Assert.AreSame(material, again.sharedMaterial);
        // Over an older build's mesh of another size (the avatar's bones changed since): the whole new mesh in the file, never the
        // old vertices under the new triangles (2026-12-05: 90 indices over 84 vertices, and Unity drew none of the kit).
        AssetDatabase.DeleteAsset(meshPath);
        AssetDatabase.CreateAsset(new Mesh { name = "Capture kit mesh", vertices = new Vector3[6], triangles = new[] { 0, 1, 2, 3, 4, 5 } }, meshPath);
        AssetDatabase.SaveAssets();
        N4N0Installer.BuildCaptureKit(built, animator, "Kit test avatar", folder + "/Kits");
        AssetDatabase.SaveAssets();
        AssetDatabase.ImportAsset(meshPath, ImportAssetOptions.ForceUpdate);
        var saved = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
        Assert.AreEqual(3 * (5 + present.Count), saved.vertexCount);
        Assert.AreEqual(saved.vertexCount, saved.GetSubMesh(0).vertexCount);
        Assert.Less(saved.triangles.Max(), saved.vertexCount);
        string text = System.IO.File.ReadAllText(meshPath);
        var counts = System.Text.RegularExpressions.Regex.Matches(text, @"(?:m_VertexCount|vertexCount): (\d+)");
        foreach (System.Text.RegularExpressions.Match m in counts) Assert.AreEqual(saved.vertexCount, int.Parse(m.Groups[1].Value), "the file's vertex counts agree");
    }

    /// <summary>
    /// Where Orbiters - N4N0's four values put the rig, through N4N0's animator and VRChat's constraint solver: at the
    /// camera, from the hips wherever they are and however they lean (the contracts' <c>rig::follow_values</c>, as
    /// <see cref="FollowValues"/> here), and back at the hips when it stops following.
    /// </summary>
    [Test]
    public void TheRigStandsWhereOrbitersN4N0PutsItFromTheHips()
    {
        if (VrcFury.Writer == null) Assert.Ignore("Requires the VRCFury integration.");
        var (avatar, n4n0) = Placed();
        var copy = Object.Instantiate(avatar.gameObject);
        SceneManager.MoveGameObjectToScene(copy, scene);
        copy.transform.SetPositionAndRotation(new Vector3(15.08f, -4.1f, 6.8f), Quaternion.Euler(0, 81.8f, 0));
        var built = copy.transform.Find(n4n0.name);
        var animator = copy.GetComponent<Animator>();
        N4N0Installer.BuildCaptureKit(built, animator, "Kit test avatar", folder + "/Kits");
        var hips = animator.GetBoneTransform(HumanBodyBones.Hips);
        var rig = built.Find(N4N0Installer.CaptureRigPath);

        var graph = PlayableGraph.Create("N4N0 capture rig test");
        var solver = new ConstraintSolver();
        try
        {
            var playable = AnimatorControllerPlayable.Create(graph, AssetDatabase.LoadAssetAtPath<AnimatorController>(folder + "/N4N0.controller"));
            AnimationPlayableOutput.Create(graph, "N4N0", built.gameObject.AddComponent<Animator>()).SetSourcePlayable(playable);
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            graph.Play();
            solver.Track(built.gameObject);
            void Step() { for (int i = 0; i < 3; i++) { graph.Evaluate(.02f); solver.Solve(); } }
            Step();
            Assert.Less(Vector3.Distance(hips.position, rig.position), 1e-4f, "at the hips until asked to follow");

            foreach (var (lean, at, yaw) in new[]
                     {
                         (Quaternion.identity, new Vector3(41.5f, 1.75f, -18.25f), 143.2f),
                         (Quaternion.Euler(12f, -40f, 7f), new Vector3(6.95f, -1.66f, 13.68f), 10f),
                     })
            {
                hips.rotation = lean * hips.rotation;
                float[] values = FollowValues(hips.position, hips.rotation, at, yaw);
                playable.SetBool(N4N0Installer.CaptureFollow, true);
                playable.SetFloat(N4N0Installer.CaptureRigX, values[0]);
                playable.SetFloat(N4N0Installer.CaptureRigY, values[1]);
                playable.SetFloat(N4N0Installer.CaptureRigZ, values[2]);
                playable.SetFloat(N4N0Installer.CaptureRigYaw, values[3]);
                Step();
                Assert.Less(Vector3.Distance(at, rig.position), 2e-3f, "at the camera (" + lean.eulerAngles + ")");
                var expected = hips.rotation * Quaternion.Euler(0, values[3] * N4N0Installer.RigYawDegrees, 0);
                Assert.Less(Quaternion.Angle(expected, rig.rotation), .05f, "turned about the hips' up axis");
                if (lean == Quaternion.identity)
                {
                    Assert.Less(Vector3.Angle(Vector3.up, rig.up), .05f, "level on upright hips");
                    Assert.AreEqual(yaw, Quaternion.LookRotation(rig.forward).eulerAngles.y, .05f, "with the camera's heading");
                }
            }
            playable.SetBool(N4N0Installer.CaptureFollow, false);
            Step();
            Assert.Less(Vector3.Distance(hips.position, rig.position), 1e-4f, "back at the hips");
            Assert.Less(Quaternion.Angle(hips.rotation, rig.rotation), .05f);
        }
        finally
        {
            solver.Release();
            graph.Destroy();
        }
    }

    /// <summary>The contracts' <c>rig::follow_values</c>: the offsets from the hips that put the rig at <paramref name="at"/>
    /// heading <paramref name="yaw"/> (the turn about the hips' up axis nearest to it), over the parameters' reach.</summary>
    private static float[] FollowValues(Vector3 hips, Quaternion hipsRotation, Vector3 at, float yaw)
    {
        var offset = Quaternion.Inverse(hipsRotation) * (at - hips);
        var m = Matrix4x4.Rotate(Quaternion.Inverse(hipsRotation) * Quaternion.Euler(0, yaw, 0));
        float turn = Mathf.Atan2(m.m02 - m.m20, m.m00 + m.m22) * Mathf.Rad2Deg;
        float r = N4N0Installer.RigReachMetres;
        return new[] { offset.x / r, offset.y / r, offset.z / r, turn / N4N0Installer.RigYawDegrees };
    }

    [Test]
    public void APhoneBuildHasNoCapturePart()
    {
        if (VrcFury.Writer == null) Assert.Ignore("Requires the VRCFury integration.");
        var (avatar, n4n0) = Placed();
        var copy = Object.Instantiate(avatar.gameObject);
        SceneManager.MoveGameObjectToScene(copy, scene);
        N4N0Installer.KeepPlatformPart(copy, mobile: true);
        Assert.IsNull(copy.transform.Find(n4n0.name).Find(N4N0Installer.Capture), "no avatar cameras nor custom shaders on phones");
        Assert.IsNotNull(n4n0.Find(N4N0Installer.Capture), "the avatar in the scene keeps it");
    }

    [Test]
    public void TheHookRunsAfterThePlatformPartAndBeforeVRCFury()
    {
        int order = new N4N0CaptureHook().callbackOrder;
        Assert.Greater(order, -10200, "after the platform's N4N0 is kept");
        Assert.Less(order, -10110, "before the refit and attachment steps and VRCFury");
    }

    [Test]
    public void TheIdentityIsTheContractsCrc16()
    {
        // CRC-16/CCITT-FALSE's check value.
        Assert.AreEqual(0x29B1, N4N0Installer.CaptureIdentity("123456789"));
        Assert.AreEqual(0xFFFF, N4N0Installer.CaptureIdentity(""));
    }

    [Test]
    public void CopiedShadersHaveTheirIncludesAndTheirOwnNames()
    {
        string text = N4N0Installer.CaptureShaderText("// head\r\nShader \"Hidden/Orbiters/CaptureKit\"\r\n{\r\n    #include \"UnityCG.cginc\"\r\n    #include \"OrbitersCapture.cginc\"\r\n}\r\n",
            "Hidden/Orbiters/N4N0 Capture Kit", include => include == "OrbitersCapture.cginc" ? "// capture\nfloat x;" : throw new AssertionException(include));
        Assert.AreEqual("// head\nShader \"Hidden/Orbiters/N4N0 Capture Kit\"\n{\n    #include \"UnityCG.cginc\"\n// capture\nfloat x;\n}\n\n", text);
    }

    /// <summary>The Toolkit's copies of the contracts' shaders are the contracts' own (Mixer's Contracts, when in the project).</summary>
    [Test]
    public void TheShadersAreTheContracts()
    {
        var contracts = Directory.GetDirectories("Packages").Select(p => Path.Combine(p, "Contracts", "Shaders")).FirstOrDefault(p => File.Exists(Path.Combine(p, "OrbitersCaptureKit.shader")));
        if (contracts == null) Assert.Ignore("No Orbiters contracts in this project.");
        string Normal(string path) => File.ReadAllText(path).Replace("\r\n", "\n");
        const string toolkit = "Packages/orbiters.toolkit/Editor/VRChat/";
        foreach (var (mine, theirs) in new[]
                 {
                     ("N4N0CaptureKit.shader.txt", "OrbitersCaptureKit.shader"), ("N4N0CaptureRig.shader.txt", "OrbitersCaptureRig.shader"),
                     ("OrbitersCapture.cginc.txt", "OrbitersCapture.cginc"), ("OrbitersSkeletonBand.cginc.txt", "OrbitersSkeletonBand.cginc"),
                 })
            Assert.AreEqual(Normal(Path.Combine(contracts, theirs)), Normal(toolkit + mine), mine + " is " + theirs + " as the contracts have it: copy it again");
    }

    private (Transform avatar, Transform n4n0) Placed()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(N4N0Installer.CreatePrefab(folder, drone: true));
        var avatar = Humanoid();
        var n4n0 = ((GameObject)PrefabUtility.InstantiatePrefab(prefab, avatar)).transform;
        AttachmentHooks.Prepare(n4n0.gameObject, avatar);
        return (avatar, n4n0);
    }

    // A small humanoid in the preview scene.
    private Transform Humanoid()
    {
        var root = new GameObject("Kit test avatar");
        SceneManager.MoveGameObjectToScene(root, scene);
        var bones = new Dictionary<string, Transform>();
        void Add(string name, string parent, Vector3 position)
        {
            var bone = new GameObject(name).transform;
            bone.SetParent(parent == null ? root.transform : bones[parent], false);
            bone.localPosition = position;
            bones[name] = bone;
        }
        Add("Hips", null, new Vector3(0, 1, 0)); Add("Spine", "Hips", new Vector3(0, .1f, 0)); Add("Chest", "Spine", new Vector3(0, .15f, 0));
        Add("Neck", "Chest", new Vector3(0, .2f, 0)); Add("Head", "Neck", new Vector3(0, .07f, 0));
        foreach (var side in new[] { "L", "R" })
        {
            float x = side == "L" ? -1 : 1;
            Add("UpperArm" + side, "Chest", new Vector3(.15f * x, .15f, 0)); Add("LowerArm" + side, "UpperArm" + side, new Vector3(.25f * x, 0, 0));
            Add("Hand" + side, "LowerArm" + side, new Vector3(.25f * x, 0, 0));
            Add("UpperLeg" + side, "Hips", new Vector3(.1f * x, -.05f, 0)); Add("LowerLeg" + side, "UpperLeg" + side, new Vector3(0, -.45f, 0));
            Add("Foot" + side, "LowerLeg" + side, new Vector3(0, -.45f, 0));
        }
        var map = new Dictionary<string, string>
        {
            ["Hips"] = "Hips", ["Spine"] = "Spine", ["Chest"] = "Chest", ["Neck"] = "Neck", ["Head"] = "Head",
            ["LeftUpperArm"] = "UpperArmL", ["LeftLowerArm"] = "LowerArmL", ["LeftHand"] = "HandL", ["RightUpperArm"] = "UpperArmR", ["RightLowerArm"] = "LowerArmR",
            ["RightHand"] = "HandR", ["LeftUpperLeg"] = "UpperLegL", ["LeftLowerLeg"] = "LowerLegL", ["LeftFoot"] = "FootL", ["RightUpperLeg"] = "UpperLegR",
            ["RightLowerLeg"] = "LowerLegR", ["RightFoot"] = "FootR",
        };
        var description = new HumanDescription
        {
            human = map.Select(pair => new HumanBone { humanName = pair.Key, boneName = pair.Value, limit = new HumanLimit { useDefaultValues = true } }).ToArray(),
            skeleton = root.GetComponentsInChildren<Transform>(true).Select(t => new SkeletonBone { name = t.name, position = t.localPosition, rotation = t.localRotation, scale = t.localScale }).ToArray(),
            upperArmTwist = .5f, lowerArmTwist = .5f, upperLegTwist = .5f, lowerLegTwist = .5f, armStretch = .05f, legStretch = .05f,
        };
        var avatar = AvatarBuilder.BuildHumanAvatar(root, description);
        owned.Add(avatar);
        root.AddComponent<Animator>().avatar = avatar;
        root.AddComponent<VRCAvatarDescriptor>().ViewPosition = new Vector3(0, 1.6f, .06f);
        return root.transform;
    }
}
