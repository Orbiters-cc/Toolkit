using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Orbiters.Toolkit.Editor.Tests;
using Orbiters.Toolkit.Editor.VRChat;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using UnityEngine.SceneManagement;
using VRC.SDK3.Avatars.Components;
using VRC.SDK3.Avatars.ScriptableObjects;
using Object = UnityEngine.Object;

// N4N0's synced bits (screen version 18): what each set of options costs of VRChat's 256, a budget a later change cannot
// quietly grow, and the parts that make the smaller set behave as the old one did: State and the light's colour on 3 bits
// each, the screen's place and size for everyone else through the text channel.
public class N4N0SyncedBudgetTests
{
    // N4N0's synced bits per set of options before screen version 18 (Parameters.asset of N4N0 1.0.27, the gallery's), and
    // the hand player's 7 as its design asked for them.
    private const int OldDefault = 121, OldLight = 139, OldMinimal = 89, HandPlayerAsDesigned = 7;
    // The budget: N4N0 with the hand player's room may take no more than this.
    private const int BudgetDefault = 87, BudgetLight = 100, BudgetMinimal = 55;

    private TestUndoSandbox sandbox;
    private string folder;
    private Scene scene;
    private PlayableGraph graph;
    private AnimatorControllerPlayable playable;

    [SetUp]
    public void SetUp()
    {
        sandbox = TestUndoSandbox.Begin();
        folder = "Assets/__OrbitersN4N0BudgetTest-" + Guid.NewGuid().ToString("N");
        scene = EditorSceneManager.NewPreviewScene();
    }

    [TearDown]
    public void TearDown()
    {
        if (graph.IsValid()) graph.Destroy();
        EditorSceneManager.ClosePreviewScene(scene);
        AssetDatabase.DeleteAsset(folder);
        sandbox.End();
    }

    private static int Cost(VRCExpressionParameters parameters) => parameters.CalcTotalCost();

    // Every N4N0 the gallery and its card can give: the fewest text slots, the default, with the light, and everything on;
    // and without the drone, 11 bits fewer.
    [TestCase(4, false, false, false, 128, true, BudgetMinimal)]
    [TestCase(8, false, false, false, 72, true, BudgetDefault)]
    [TestCase(8, true, false, false, 72, true, BudgetLight)]
    [TestCase(8, true, true, true, 128, true, BudgetLight)]
    [TestCase(4, false, false, false, 72, false, BudgetMinimal - 11)]
    [TestCase(8, false, true, false, 72, false, BudgetDefault - 11)]
    [TestCase(8, true, true, false, 72, false, BudgetLight - 11)]
    public void EachSetStaysWithinItsBudgetWithTheHandPlayersRoom(int textSync, bool light, bool walkBoost, bool replace, int thumbnailBytes, bool drone, int budget)
    {
        if (VrcFury.Writer == null) Assert.Ignore("Requires the VRCFury integration.");
        if (!N4N0Installer.ScreenFits(textSync, thumbnailBytes)) thumbnailBytes = N4N0Installer.DefaultThumbnailBytes;
        var root = new GameObject("N4N0 budget");
        try
        {
            N4N0Installer.BuildController(root, AssetDatabase.IsValidFolder(folder) ? folder : Folder(), textSync, walkBoost, replace, thumbnailBytes, light, drone: drone);
        }
        finally { Object.DestroyImmediate(root); }
        var parameters = AssetDatabase.LoadAssetAtPath<VRCExpressionParameters>(folder + "/Parameters.asset");
        int bits = Cost(parameters);
        Assert.AreEqual(N4N0Installer.Bits(textSync) + (drone ? N4N0Installer.DroneBits : 0) + (light ? N4N0Installer.LightBits : 0), bits, "what N4N0's card says it costs");
        // The hand player is built in from screen version 19: its 4 bits are in N4N0's cost.
        int withPlayer = bits;
        CollectionAssert.IsSubsetOf(N4N0Installer.HandPlayerReserved.ToList(), parameters.parameters.Where(p => p.networkSynced).Select(p => p.name).ToList(), "the hand player's room is taken by it");
        Assert.LessOrEqual(withPlayer, budget, "N4N0 with the hand player's room within its budget");
        int old = (textSync == 4 ? OldMinimal : light ? OldLight : OldDefault) + HandPlayerAsDesigned;
        Assert.LessOrEqual(withPlayer * 1.45f, old, "a third less than before, the hand player included");
        // Everything synced is something everyone else's animator reads: a bool or a byte of the text channel.
        var synced = parameters.parameters.Where(p => p.networkSynced).Select(p => p.name).ToList();
        CollectionAssert.IsSubsetOf(synced, AllowedSynced(textSync).ToList(), "nothing new is synced without a budget change here");
    }

    private string Folder()
    {
        System.IO.Directory.CreateDirectory(folder);
        AssetDatabase.ImportAsset(folder);
        return folder;
    }

    // The names allowed to be synced (screen version 18).
    private static IEnumerable<string> AllowedSynced(int textSync)
    {
        yield return N4N0Installer.Visible;
        foreach (var bit in Enumerable.Range(0, 3)) { yield return N4N0Installer.PackedBit(N4N0Installer.State, bit); yield return N4N0Installer.PackedBit(N4N0Installer.LightColor, bit); }
        yield return N4N0Installer.TextVisible;
        yield return N4N0Installer.TextPointer;
        for (int i = 0; i < textSync; i++) yield return N4N0Installer.TextSync(i);
        yield return N4N0Installer.ScreenPlaced; yield return N4N0Installer.ScreenHeldLeft; yield return N4N0Installer.ScreenHeldRight;
        yield return N4N0Installer.CardOut; yield return N4N0Installer.CardHeldLeft; yield return N4N0Installer.CardHeldRight;
        yield return N4N0Installer.Light; yield return N4N0Installer.LightLevel; yield return N4N0Installer.LightStay;
        foreach (var name in N4N0Installer.HandPlayerReserved) yield return name;
    }

    // The numbers stay expression parameters of their own, local, which OSC and the Action Menu set as before; their bits are
    // synced in their place, written by the owner's animator and read back by everyone else's, on the PC N4N0 and the mobile one.
    [Test]
    public void StateAndTheLightsColourGoOnThreeBitsAndComeBack()
    {
        if (VrcFury.Writer == null) Assert.Ignore("Requires the VRCFury integration.");
        var root = new GameObject("N4N0 packed");
        try { N4N0Installer.BuildController(root, Folder(), 8, light: true, drone: true); }
        finally { Object.DestroyImmediate(root); }
        var parameters = AssetDatabase.LoadAssetAtPath<VRCExpressionParameters>(folder + "/Parameters.asset").parameters;
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(folder + "/N4N0.controller");
        foreach (var name in new[] { N4N0Installer.State, N4N0Installer.LightColor })
        {
            var number = parameters.Single(p => p.name == name);
            Assert.AreEqual((VRCExpressionParameters.ValueType.Int, false), (number.valueType, number.networkSynced), name + ": an Int, local");
            for (int b = 0; b < 3; b++)
            {
                var bit = parameters.Single(p => p.name == N4N0Installer.PackedBit(name, b));
                Assert.AreEqual((VRCExpressionParameters.ValueType.Bool, true, false), (bit.valueType, bit.networkSynced, bit.saved), bit.name);
            }
            CheckPacked(controller, name);
        }
        Assert.IsTrue(parameters.Single(p => p.name == N4N0Installer.LightColor).saved, "the colour is still kept between sessions");
    }

    internal static void CheckPacked(AnimatorController controller, string name)
    {
        var sent = controller.layers.Single(l => l.name == name + " sent").stateMachine;
        var taken = controller.layers.Single(l => l.name == name + " taken").stateMachine;
        for (int v = 0; v < 8; v++)
        {
            // The owner's: entered on the number, it sets all three bits at once.
            var send = sent.states.Single(s => s.state.name == v.ToString()).state;
            var driver = send.behaviours.OfType<VRCAvatarParameterDriver>().Single();
            Assert.IsTrue(driver.localOnly, "only the owner writes the bits");
            for (int b = 0; b < 3; b++)
                Assert.AreEqual((v >> b) & 1, driver.parameters.Single(p => p.name == N4N0Installer.PackedBit(name, b)).value, name + " " + v + " bit " + b);
            var into = sent.anyStateTransitions.Where(t => t.destinationState == send).ToList();
            Assert.IsTrue(into.Any(t => t.conditions.Any(c => c.parameter == name && c.mode == AnimatorConditionMode.Equals && c.threshold == v)
                                         && t.conditions.Any(c => c.parameter == "IsLocal" && c.mode == AnimatorConditionMode.If)));
            Assert.IsTrue(into.All(t => !t.canTransitionToSelf));
            // Everyone else's: entered on the bits, it sets the number.
            var take = taken.states.Single(s => s.state.name == v.ToString()).state;
            var back = take.behaviours.OfType<VRCAvatarParameterDriver>().Single();
            Assert.IsFalse(back.localOnly, "everyone else's client runs it");
            Assert.AreEqual((name, (float)v), (back.parameters.Single().name, back.parameters.Single().value));
            var on = taken.anyStateTransitions.Single(t => t.destinationState == take);
            Assert.IsTrue(on.conditions.Any(c => c.parameter == "IsLocal" && c.mode == AnimatorConditionMode.IfNot));
            for (int b = 0; b < 3; b++)
                Assert.IsTrue(on.conditions.Any(c => c.parameter == N4N0Installer.PackedBit(name, b) && c.mode == (((v >> b) & 1) == 1 ? AnimatorConditionMode.If : AnimatorConditionMode.IfNot)));
        }
        // A value past 7 goes as 0, which every reader takes as the first (Idle, White).
        var zero = sent.states.Single(s => s.state.name == "0").state;
        Assert.IsTrue(sent.anyStateTransitions.Any(t => t.destinationState == zero && t.conditions.Any(c => c.parameter == name && c.mode == AnimatorConditionMode.Greater && c.threshold == 7)));
        // Each combination of bits has exactly one state: no two are entered at once.
        var combos = taken.anyStateTransitions.Select(t => string.Join(",", t.conditions.Where(c => c.parameter != "IsLocal").OrderBy(c => c.parameter).Select(c => c.mode))).ToList();
        Assert.AreEqual(8, combos.Distinct().Count());
    }

    [Test]
    public void TheMobileN4N0TakesTheBitsBackToo()
    {
        if (VrcFury.Writer == null) Assert.Ignore("Requires the VRCFury integration.");
        N4N0Installer.CreatePrefab(Folder(), drone: true);
        var mobile = AssetDatabase.LoadAssetAtPath<AnimatorController>(folder + "/N4N0 mobile.controller");
        Assert.IsNotNull(mobile);
        CheckPacked(mobile, N4N0Installer.State);
        CheckPacked(mobile, N4N0Installer.LightColor);
    }

    // The place block: on everyone else's client, a place pointer's values are taken once they have arrived, never the bytes
    // of the block before; the settling pointer then settles there; the quiet one never does; the size follows the block.
    // The owner's client takes nothing: its size is its own.
    [TestCase(8)]
    [TestCase(4)]
    public void EveryoneElseTakesThePlaceAndSizeFromTheTextChannel(int textSync)
    {
        if (VrcFury.Writer == null) Assert.Ignore("Requires the VRCFury integration.");
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(N4N0Installer.CreatePrefab(Folder(), textSync, drone: true));
        var root = Object.Instantiate(prefab);
        SceneManager.MoveGameObjectToScene(root, scene);
        graph = PlayableGraph.Create("N4N0 place block test");
        playable = AnimatorControllerPlayable.Create(graph, AssetDatabase.LoadAssetAtPath<AnimatorController>(folder + "/N4N0.controller"));
        AnimationPlayableOutput.Create(graph, "N4N0", root.AddComponent<Animator>()).SetSourcePlayable(playable);
        graph.SetTimeUpdateMode(DirectorUpdateMode.Manual); graph.Play();
        void Tick(int updates) { for (int i = 0; i < updates; i++) graph.Evaluate(.02f); }
        int ticksToTake = Mathf.CeilToInt(N4N0Installer.PlaceWait / .02f) + N4N0Installer.ValueLag + 3;
        var (quiet, settles) = N4N0Installer.PlacePointers(textSync);
        float Value(int b) => b <= 127 ? b / 127f : (b - 256) / 127f;
        void Send(int pointer, params int[] bytes)
        {
            // The values first, the pointer after (the desktop's three steps), as everyone else's client gets them.
            playable.SetInteger(N4N0Installer.TextPointer, 0);
            Tick(2);
            for (int i = 0; i < textSync; i++) playable.SetFloat(N4N0Installer.TextSync(i), Value(i < bytes.Length ? bytes[i] : 0));
            Tick(2);
            playable.SetInteger(N4N0Installer.TextPointer, pointer);
        }
        void Seen(float x, float y, float z, float size)
        {
            Assert.AreEqual(x, playable.GetFloat(N4N0Installer.SeenX), 1e-4f, "x");
            Assert.AreEqual(y, playable.GetFloat(N4N0Installer.SeenY), 1e-4f, "y");
            Assert.AreEqual(z, playable.GetFloat(N4N0Installer.SeenZ), 1e-4f, "z");
            Assert.AreEqual(size, playable.GetFloat(N4N0Installer.SeenSize), 1e-4f, "size");
        }
        var screen = root.transform.Find(N4N0Installer.ScreenObject);
        playable.SetBool("IsLocal", false);
        Tick(3);
        float smallest = screen.localScale.x / Mathf.Lerp(N4N0Installer.SmallestScreen, N4N0Installer.LargestScreen, N4N0Installer.DefaultScreenSize) * N4N0Installer.SmallestScreen;
        Assert.AreEqual(N4N0Installer.DefaultScreenSize, playable.GetFloat(N4N0Installer.SeenSize), 1e-3f, "size 1 until a block says otherwise");

        // A text block first (other bytes in the values), then the place: 20 cm right, 10 cm down, 60 cm ahead, the smallest size.
        Send(1, 200, 201, 202, 203, 204, 205, 206, 207);
        Tick(10);
        Send(quiet, 20, 256 - 10, 60, 0);
        Tick(1);
        Assert.AreEqual(0, playable.GetFloat(N4N0Installer.SeenX), 1e-3f, "nothing taken before the values arrived");
        Tick(ticksToTake);
        Seen(20 / 127f, -10 / 127f, 60 / 127f, 0f);
        Assert.Less(playable.GetFloat(N4N0Installer.SeenSettle), .5f, "the quiet pointer never settles");
        Tick(20);
        Assert.AreEqual(smallest, screen.localScale.x, 1e-4f, "everyone else's screen at the size the block said");

        // The pointer moves on (to a screen block with other bytes): what was taken stays.
        Send(N4N0Installer.ScreenPointers(textSync, N4N0Installer.DefaultThumbnailBytes).first, 9, 9, 9, 9);
        Tick(ticksToTake + 10);
        Assert.AreEqual(20 / 127f, playable.GetFloat(N4N0Installer.SeenX), 1e-3f, "kept after its pointer left");
        Assert.AreEqual(0, playable.GetFloat(N4N0Installer.SeenSize), 1e-3f);

        // The settling pointer: taken, then settled there while it stays.
        Send(settles, 256 - 30, 5, 50, 127);
        Tick(ticksToTake);
        Assert.AreEqual(-30 / 127f, playable.GetFloat(N4N0Installer.SeenX), 1e-3f);
        Tick(Mathf.CeilToInt(N4N0Installer.PlaceWait / .02f) + 2);
        Assert.Greater(playable.GetFloat(N4N0Installer.SeenSettle), .5f, "settling");
        playable.SetInteger(N4N0Installer.TextPointer, 0);
        Tick(3);
        Assert.Less(playable.GetFloat(N4N0Installer.SeenSettle), .5f, "until the pointer moves on");
        Assert.AreEqual(1, playable.GetFloat(N4N0Installer.SeenSize), 1e-3f);

        // Its owner's client: the block does nothing, the size is its own parameter.
        playable.SetBool("IsLocal", true);
        playable.SetFloat(N4N0Installer.ScreenSize, 0);
        Tick(3);
        Send(settles, 1, 1, 1, 64);
        Tick(ticksToTake + 10);
        Assert.AreEqual(-30 / 127f, playable.GetFloat(N4N0Installer.SeenX), 1e-3f, "its owner takes nothing");
        Assert.Less(playable.GetFloat(N4N0Installer.SeenSettle), .5f);
        Assert.AreEqual(smallest, screen.localScale.x, 1e-4f, "its owner's size from N4N0/Screen/Size");
    }

    // The place pointers are free with every set of options: no text, screen, card or picture block uses them.
    [TestCase(4, 72)]
    [TestCase(8, 72)]
    [TestCase(8, 128)]
    [TestCase(16, 128)]
    public void ThePlacePointersAreFree(int textSync, int thumbnailBytes)
    {
        var (quiet, settles) = N4N0Installer.PlacePointers(textSync);
        var (screenFirst, screenBlocks) = N4N0Installer.ScreenPointers(textSync, thumbnailBytes);
        bool picture = N4N0Installer.CardPictureFits(textSync, thumbnailBytes);
        var (cardFirst, cardBlocks) = N4N0Installer.CardPointers(textSync, thumbnailBytes, picture);
        bool pictures = N4N0Installer.PicturesReachEveryone(textSync, thumbnailBytes);
        foreach (int p in new[] { quiet, settles })
        {
            Assert.Greater(p, N4N0Installer.Cells / textSync, "past the text's");
            Assert.IsFalse(p >= screenFirst && p < screenFirst + screenBlocks, "not a screen block");
            Assert.IsFalse(p >= cardFirst && p < cardFirst + cardBlocks, "not a card block");
            Assert.Less(p, N4N0Installer.PointerCardClear, "below the reserved pointers");
            if (pictures) Assert.Less(p, N4N0Installer.PictureFirstPointer, "below the full pictures'");
        }
    }
}
