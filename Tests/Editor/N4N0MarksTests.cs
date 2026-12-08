using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Orbiters.Toolkit.Editor.VRChat;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using VRC.SDK3.Avatars.Components;
using VRC.SDK3.Avatars.ScriptableObjects;
using Object = UnityEngine.Object;

// The camera marks (contracts Docs/camera-marks.md): the layer the build adds, run on Unity's own Animator, the one VRChat
// runs. The marks show only while asked for on the wearer's client and never while the kit records; off, the kit is the
// capture layer's again.
public class N4N0MarksTests
{
    private const float Frame = 1f / 60;
    private string folder;
    private readonly List<Object> owned = new List<Object>();

    [SetUp]
    public void SetUp()
    {
        folder = "Assets/__OrbitersMarksTest-" + Guid.NewGuid().ToString("N");
        AssetDatabase.CreateFolder("Assets", folder.Substring("Assets/".Length));
    }

    [TearDown]
    public void TearDown()
    {
        foreach (var o in owned) if (o != null) Object.DestroyImmediate(o);
        owned.Clear();
        AssetDatabase.DeleteAsset(folder);
    }

    private static void Set(Animator animator, string name, bool value)
    {
        var parameter = animator.parameters.First(p => p.name == name);
        if (parameter.type == AnimatorControllerParameterType.Float) animator.SetFloat(name, value ? 1 : 0);
        else animator.SetBool(name, value);
    }

    private static void Step(Animator animator)
    {
        for (int i = 0; i < 6; i++) animator.Update(Frame);
    }

    private static float Marks(Renderer kit)
    {
        var block = new MaterialPropertyBlock();
        kit.GetPropertyBlock(block);
        return block.GetFloat("_OrbitersMarks");
    }

    [TestCase(false)]
    [TestCase(true)]
    public void MarksShowOnlyWhileAskedOnTheWearersClientAndNeverWhileRecording(bool floats)
    {
        var root = new GameObject("Marks test avatar"); owned.Add(root);
        var n4n0 = N4N0Installer.CreatePrefab(folder);
        var placed = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(n4n0));
        PrefabUtility.UnpackPrefabInstance(placed, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        placed.transform.SetParent(root.transform, false);
        var kit = (SkinnedMeshRenderer)placed.transform.Find(N4N0Installer.CaptureKitPath).GetComponent<Renderer>();
        string kitPath = AnimationUtility.CalculateTransformPath(kit.transform, root.transform);

        var animator = root.AddComponent<Animator>();
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        var descriptor = root.AddComponent<VRCAvatarDescriptor>();
        var controller = AnimatorController.CreateAnimatorControllerAtPath(folder + "/FX.controller");
        // VRCFury's build turns FX's bools into floats.
        foreach (string p in new[] { N4N0Installer.CaptureRecord, "IsLocal" }) controller.AddParameter(p, floats ? AnimatorControllerParameterType.Float : AnimatorControllerParameterType.Bool);
        // The capture layer as N4N0's controller has it: the kit off unless recording, every frame (Write Defaults off).
        controller.AddLayer("Capture");
        var layers = controller.layers; layers[1].defaultWeight = 1; controller.layers = layers;
        var machine = controller.layers[1].stateMachine;
        AnimatorState KitState(string name, float on)
        {
            var clip = new AnimationClip { name = name };
            AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(kitPath, typeof(SkinnedMeshRenderer), "m_Enabled"), AnimationCurve.Constant(0, Frame, on));
            AssetDatabase.AddObjectToAsset(clip, controller);
            var state = machine.AddState(name); state.motion = clip; state.writeDefaultValues = false; return state;
        }
        var off = KitState("Off", 0);
        var recording = KitState("Recording", 1);
        machine.defaultState = off;
        var t = off.AddTransition(recording); t.hasExitTime = false; t.duration = 0;
        t.AddCondition(floats ? AnimatorConditionMode.Greater : AnimatorConditionMode.If, 0.5f, N4N0Installer.CaptureRecord);
        t = recording.AddTransition(off); t.hasExitTime = false; t.duration = 0;
        t.AddCondition(floats ? AnimatorConditionMode.Less : AnimatorConditionMode.IfNot, 0.5f, N4N0Installer.CaptureRecord);
        descriptor.baseAnimationLayers = new[] { new VRCAvatarDescriptor.CustomAnimLayer { type = VRCAvatarDescriptor.AnimLayerType.FX, animatorController = controller, isDefault = false } };
        descriptor.specialAnimationLayers = new VRCAvatarDescriptor.CustomAnimLayer[0];
        var list = ScriptableObject.CreateInstance<VRCExpressionParameters>();
        list.parameters = new VRCExpressionParameters.Parameter[0];
        AssetDatabase.CreateAsset(list, folder + "/Parameters.asset");
        descriptor.expressionParameters = list;

        N4N0Installer.BuildMarks(root, false, folder + "/Kits");
        var marks = descriptor.expressionParameters.parameters.Single(p => p.name == N4N0Installer.CaptureMarks);
        Assert.IsFalse(marks.networkSynced || marks.saved, "local and never saved: no synced bit");
        Assert.AreEqual(0, list.parameters.Length, "the project's own list is left as it was");
        var fx = (AnimatorController)descriptor.baseAnimationLayers[0].animatorController;
        Assert.AreEqual(N4N0Installer.MarksLayer, fx.layers.Last().name, "the last layer");
        // Never culled while the marks show: the recording bounds (an animated extent, which edit mode's Animator does not apply to localBounds).
        var shownClip = (AnimationClip)fx.layers.Last().stateMachine.states.Single(s => s.state.name == "Marks").state.motion;
        foreach (string extent in N4N0Installer.KitExtents)
            Assert.Greater(AnimationUtility.GetEditorCurve(shownClip, EditorCurveBinding.FloatCurve(kitPath, typeof(SkinnedMeshRenderer), extent)).Evaluate(0), 1000f, extent);

        animator.runtimeAnimatorController = fx;
        animator.Rebind();
        Set(animator, "IsLocal", true);
        Step(animator);
        Assert.IsFalse(kit.enabled, "off at first");
        Assert.AreEqual(0f, Marks(kit));
        Set(animator, N4N0Installer.CaptureMarks, true);
        Step(animator);
        Assert.IsTrue(kit.enabled, "on with the marks");
        Assert.AreEqual(1f, Marks(kit), "the shader draws the marks alone");
        // Recording: the capture layer's kit, no marks.
        Set(animator, N4N0Installer.CaptureRecord, true);
        Step(animator);
        Assert.IsTrue(kit.enabled, "recording");
        Assert.AreEqual(0f, Marks(kit), "no marks in a recording");
        Set(animator, N4N0Installer.CaptureRecord, false);
        Step(animator);
        Assert.AreEqual(1f, Marks(kit), "back after the recording while still asked for");
        Set(animator, N4N0Installer.CaptureMarks, false);
        Step(animator);
        Assert.IsFalse(kit.enabled, "off again");
        Assert.AreEqual(0f, Marks(kit));
        // Another player's copy: never.
        Set(animator, "IsLocal", false);
        Set(animator, N4N0Installer.CaptureMarks, true);
        Step(animator);
        Assert.AreEqual(0f, Marks(kit), "never on a remote copy");
    }
}
