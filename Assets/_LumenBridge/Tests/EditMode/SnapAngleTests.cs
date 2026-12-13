using LumenBridge.Light;
using NUnit.Framework;

namespace LumenBridge.Tests.EditMode
{
    public sealed class SnapAngleTests
    {
        [Test]
        public void Snap_RoundsTo5DegreeSteps()
        {
            Assert.AreEqual(0f, RotatableOptic.ProcessAngle(2.4f, true, false, -180f, 180f), 0.001f);
            Assert.AreEqual(5f, RotatableOptic.ProcessAngle(2.6f, true, false, -180f, 180f), 0.001f);
            Assert.AreEqual(-15f, RotatableOptic.ProcessAngle(-14.2f, true, false, -180f, 180f), 0.001f);
            Assert.AreEqual(12.3f, RotatableOptic.ProcessAngle(12.3f, false, false, -180f, 180f), 0.001f);
        }

        [Test]
        public void AngleLimits_ClampBeforeAndAfterSnap()
        {
            Assert.AreEqual(45f, RotatableOptic.ProcessAngle(60f, true, true, -30f, 45f), 0.001f);
            Assert.AreEqual(-30f, RotatableOptic.ProcessAngle(-48f, true, true, -30f, 45f), 0.001f);
            Assert.AreEqual(20f, RotatableOptic.ProcessAngle(21f, true, true, -30f, 45f), 0.001f);
        }
    }
}
