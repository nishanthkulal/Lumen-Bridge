using System;
using System.IO;
using LumenBridge.Save;
using NUnit.Framework;

namespace LumenBridge.Tests.EditMode
{
    public sealed class ProgressServiceTests
    {
        private string _tempDir;

        [SetUp]
        public void SetUp()
        {
            _tempDir = Path.Combine(Path.GetTempPath(), "LumenBridgeTests_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tempDir);
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_tempDir))
            {
                Directory.Delete(_tempDir, true);
            }
        }

        [Test]
        public void UnlockOrder_AndBestStarsPreserved_And30StarsUnlocksGoldSkin()
        {
            var svc = new ProgressService(_tempDir);
            Assert.IsTrue(svc.IsLevelUnlocked(1));
            Assert.IsFalse(svc.IsLevelUnlocked(2));

            svc.RecordLevelWin(1, 3);
            Assert.IsTrue(svc.IsLevelUnlocked(2));
            Assert.AreEqual(3, svc.GetStars(1));

            // Replaying with 1 star keeps best (3)
            svc.RecordLevelWin(1, 1);
            Assert.AreEqual(3, svc.GetStars(1));

            for (int lvl = 2; lvl <= 10; lvl++)
            {
                svc.RecordLevelWin(lvl, 3);
            }
            Assert.AreEqual(30, svc.GetTotalStars());
            Assert.IsTrue(svc.Progress.goldenSkinUnlocked);

            // Reload from disk
            var reloaded = new ProgressService(_tempDir);
            Assert.AreEqual(30, reloaded.GetTotalStars());
            Assert.IsTrue(reloaded.Progress.goldenSkinUnlocked);
            Assert.AreEqual(10, reloaded.Progress.highestUnlockedLevel);
        }

        [Test]
        public void CorruptedFile_FallsBackToDefaults()
        {
            File.WriteAllText(Path.Combine(_tempDir, "lumen_progress.json"), "{ invalid json !!!");
            File.WriteAllText(Path.Combine(_tempDir, "lumen_settings.json"), "not json");

            var svc = new ProgressService(_tempDir);
            Assert.AreEqual(1, svc.Progress.highestUnlockedLevel);
            Assert.AreEqual(0, svc.GetTotalStars());
            Assert.IsTrue(svc.Settings.angleSnap);
        }
    }
}
