using System;
using System.Linq;
using NUnit.Framework;
using Orbiters.Toolkit.Editor.VRChat.BlendShapes;

namespace Orbiters.Toolkit.Editor.Tests
{
    // The face's shape for each VRChat viseme, by name, whatever the creator's convention.
    public sealed class VisemeShapesTests
    {
        private static int V(string viseme) => Array.IndexOf(VisemeShapes.Visemes, viseme);

        // VRChat's own, the bare "v_", Rexouium 1.7's "Viseme_" (with its "E_Eh" and "IH_EE") and Ultirex's "AA_V_".
        [Test]
        public void TheCommonConventionsAreAllFound()
        {
            var rexouium17 = new[] { "Viseme_Sil", "Viseme_PP", "Viseme_FF", "Viseme_TH", "Viseme_DD", "Viseme_KK", "Viseme_CH", "Viseme_SS",
                "Viseme_NN", "Viseme_RR", "Viseme_AA", "Viseme_E_Eh", "Viseme_IH_EE", "Viseme_OH", "Viseme_OU", "Viseme_LT_AA", "Viseme_LT_E_Eh", "Visemes_Basic______" };
            var ultirex = new[] { "AA_V_Sil", "AA_V_PP", "AA_V_FF", "AA_V_TH", "AA_V_DD", "AA_V_KK", "AA_V_CH", "AA_V_SS", "AA_V_NN", "AA_V_RR",
                "AA_V_AA", "AA_V_EE", "AA_V_IH", "AA_V_OH", "AA_V_OU", "Viseme_LT_EE" };
            for (int v = 0; v < 15; v++)
            {
                Assert.AreEqual(rexouium17[v], VisemeShapes.Find(rexouium17, v), "Rexouium 1.7 " + VisemeShapes.Visemes[v]);
                Assert.AreEqual(ultirex[v], VisemeShapes.Find(ultirex, v), "Ultirex " + VisemeShapes.Visemes[v]);
                string vrchat = "vrc.v_" + VisemeShapes.Visemes[v].ToLowerInvariant();
                Assert.AreEqual(vrchat, VisemeShapes.Find(new[] { "Blink", vrchat }, v));
                string bare = "v_" + VisemeShapes.Visemes[v];
                Assert.AreEqual(bare, VisemeShapes.Find(new[] { bare, "Smile" }, v));
            }
            Assert.AreEqual("Viseme_E_Eh", VisemeShapes.Find(rexouium17, V("E")), "E/Eh is E");
            Assert.AreEqual("Viseme_IH_EE", VisemeShapes.Find(rexouium17, V("ih")), "IH/EE is ih, by its first spelling");
            Assert.IsNull(VisemeShapes.Find(new[] { "EarCurve", "Wave", "Viseme_LT_AA" }, V("aa")), "a word ending in v, a lip tracking variant");
        }

        // After the viseme word, the rest of the name is exactly one spelling: a side, another letter or word after it is
        // another shape, whichever side it is.
        [Test]
        public void ANameIsAVisemeOnlyWhenEverythingAfterItsVisemeWordIsOneSpelling()
        {
            var notVisemes = new[] { "Viseme_AA_R", "Viseme_AA_L", "V_A_R", "V_I_P", "A_V_O_I_D", "V_O_S", "V_A_N", "Body_V_S_R",
                "Tail_V_U_P", "V_D_R", "Viseme_E_P", "Viseme_E_IH", "Viseme_OH_OU", "Visemes", "VisemeA" };
            foreach (string name in notVisemes)
                for (int v = 0; v < 15; v++)
                    Assert.IsNull(VisemeShapes.Find(new[] { name }, v), name + " is not " + VisemeShapes.Visemes[v]);
            Assert.AreEqual("Tail_V_U", VisemeShapes.Find(new[] { "Tail_V_U" }, V("ou")), "a mesh's name before it is fine");
            Assert.AreEqual("VisemeAA", VisemeShapes.Find(new[] { "VisemeAA" }, V("aa")));
            Assert.AreEqual("Viseme_E_Eh", VisemeShapes.Find(new[] { "Viseme_E_Eh" }, V("E")));
            Assert.AreEqual("Viseme_IH_EE", VisemeShapes.Find(new[] { "Viseme_IH_EE" }, V("ih")));
            Assert.IsNull(VisemeShapes.Find(new[] { "Viseme_IH_EE" }, V("E")), "IH_EE is ih only");
        }

        // Several names for one viseme: VRChat's own first, then a name starting with its viseme word, then one with a prefix;
        // ties go the same way every time.
        [Test]
        public void TheMostExplicitNameWinsAndTiesAlwaysResolveTheSameWay()
        {
            Assert.AreEqual("vrc.v_e", VisemeShapes.Find(new[] { "V_E", "vrc.v_e" }, V("E")));
            Assert.AreEqual("vrc.v_aa", VisemeShapes.Find(new[] { "AA_V_AA", "vrc.v_aa" }, V("aa")));
            Assert.AreEqual("vrc.v_aa", VisemeShapes.Find(new[] { "Tail_v_aa", "v_aa", "vrc.v_aa" }, V("aa")));
            Assert.AreEqual("Viseme_E", VisemeShapes.Find(new[] { "Body_v_e", "Viseme_E" }, V("E")));
            Assert.AreEqual("Viseme_E", VisemeShapes.Find(new[] { "Viseme_E_Eh", "Viseme_E" }, V("E")), "the usual spelling over E_Eh");
            Assert.AreEqual("Viseme_E", VisemeShapes.Find(new[] { "V_E", "Viseme_E" }, V("E")), "viseme over v");
            Assert.AreEqual("v_e", VisemeShapes.Find(new[] { "v_ee", "v_e" }, V("E")), "the usual spelling");
            var tie = new[] { "Body_v_aa", "Head_v_aa" };
            Assert.AreEqual("Body_v_aa", VisemeShapes.Find(tie, V("aa")));
            Assert.AreEqual("Body_v_aa", VisemeShapes.Find(tie.Reverse(), V("aa")), "the same answer whatever the order");
        }
    }
}
