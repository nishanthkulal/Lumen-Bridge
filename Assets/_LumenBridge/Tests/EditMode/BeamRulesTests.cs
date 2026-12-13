using LumenBridge.Light;
using NUnit.Framework;
using UnityEngine;

namespace LumenBridge.Tests.EditMode
{
    public sealed class BeamRulesTests
    {
        private static readonly BeamColor[] AllColors = { BeamColor.White, BeamColor.Ember, BeamColor.Leaf, BeamColor.Sky };

        [Test]
        public void Opaque_StopsAllColors()
        {
            foreach (BeamColor c in AllColors)
            {
                var res = BeamRules.Evaluate(OpticKind.Opaque, BeamColor.White, c, Vector2.right, Vector2.left, Vector2.zero);
                Assert.AreEqual(BeamAction.Stop, res.Action);
            }
        }

        [Test]
        public void Mirror_FrontReflectsKeepingColor_BackStops()
        {
            Vector2 mirrorNormal = new Vector2(-1f, 1f).normalized; // facing up-left
            foreach (BeamColor c in AllColors)
            {
                // Front hit (incoming going right, hits mirror front facing up-left)
                var front = BeamRules.Evaluate(OpticKind.Mirror, BeamColor.White, c, Vector2.right, mirrorNormal, mirrorNormal);
                Assert.AreEqual(BeamAction.Reflect, front.Action);
                Assert.AreEqual(c, front.OutColor);
                Assert.Less(Vector2.Distance(Vector2.up, front.ReflectedDir), 0.001f);

                // Back hit (incoming going left, hits mirror back)
                var back = BeamRules.Evaluate(OpticKind.Mirror, BeamColor.White, c, Vector2.left, -mirrorNormal, mirrorNormal);
                Assert.AreEqual(BeamAction.Stop, back.Action);
            }
        }

        [Test]
        public void Prism_SplitsWhite_PassesColouredUnchanged()
        {
            var whiteRes = BeamRules.Evaluate(OpticKind.Prism, BeamColor.White, BeamColor.White, Vector2.right, Vector2.left, Vector2.zero);
            Assert.AreEqual(BeamAction.SplitPrism, whiteRes.Action);

            foreach (BeamColor c in new[] { BeamColor.Ember, BeamColor.Leaf, BeamColor.Sky })
            {
                var colRes = BeamRules.Evaluate(OpticKind.Prism, BeamColor.White, c, Vector2.right, Vector2.left, Vector2.zero);
                Assert.AreEqual(BeamAction.PassThrough, colRes.Action);
                Assert.AreEqual(c, colRes.OutColor);
            }
        }

        [Test]
        public void ColourFilter_RecoloursWhite_PassesMatching_StopsMismatch()
        {
            foreach (BeamColor filterCol in new[] { BeamColor.Ember, BeamColor.Leaf, BeamColor.Sky })
            {
                var fromWhite = BeamRules.Evaluate(OpticKind.ColourFilter, filterCol, BeamColor.White, Vector2.right, Vector2.left, Vector2.zero);
                Assert.AreEqual(BeamAction.PassThrough, fromWhite.Action);
                Assert.AreEqual(filterCol, fromWhite.OutColor);

                foreach (BeamColor inCol in new[] { BeamColor.Ember, BeamColor.Leaf, BeamColor.Sky })
                {
                    var fromCol = BeamRules.Evaluate(OpticKind.ColourFilter, filterCol, inCol, Vector2.right, Vector2.left, Vector2.zero);
                    if (inCol == filterCol)
                    {
                        Assert.AreEqual(BeamAction.PassThrough, fromCol.Action);
                        Assert.AreEqual(filterCol, fromCol.OutColor);
                    }
                    else
                    {
                        Assert.AreEqual(BeamAction.Stop, fromCol.Action);
                    }
                }
            }
        }

        [Test]
        public void ColourGlass_StopsWhite_PassesMatching_StopsMismatch()
        {
            foreach (BeamColor glassCol in new[] { BeamColor.Ember, BeamColor.Leaf, BeamColor.Sky })
            {
                var fromWhite = BeamRules.Evaluate(OpticKind.ColourGlass, glassCol, BeamColor.White, Vector2.right, Vector2.left, Vector2.zero);
                Assert.AreEqual(BeamAction.Stop, fromWhite.Action);

                foreach (BeamColor inCol in new[] { BeamColor.Ember, BeamColor.Leaf, BeamColor.Sky })
                {
                    var fromCol = BeamRules.Evaluate(OpticKind.ColourGlass, glassCol, inCol, Vector2.right, Vector2.left, Vector2.zero);
                    Assert.AreEqual(inCol == glassCol ? BeamAction.PassThrough : BeamAction.Stop, fromCol.Action);
                }
            }
        }

        [Test]
        public void CrystalSensor_StopsWhiteNoEffect_ActivatesOnlyOnMatchingColor()
        {
            foreach (BeamColor sensorCol in new[] { BeamColor.Ember, BeamColor.Leaf, BeamColor.Sky })
            {
                var fromWhite = BeamRules.Evaluate(OpticKind.CrystalSensor, sensorCol, BeamColor.White, Vector2.right, Vector2.left, Vector2.zero);
                Assert.AreEqual(BeamAction.Stop, fromWhite.Action);

                foreach (BeamColor inCol in new[] { BeamColor.Ember, BeamColor.Leaf, BeamColor.Sky })
                {
                    var fromCol = BeamRules.Evaluate(OpticKind.CrystalSensor, sensorCol, inCol, Vector2.right, Vector2.left, Vector2.zero);
                    Assert.AreEqual(inCol == sensorCol ? BeamAction.SensorMatch : BeamAction.Stop, fromCol.Action);
                }
            }
        }
    }
}
