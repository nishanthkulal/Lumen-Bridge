using System.Collections;
using LumenBridge.Level;
using LumenBridge.Light;
using LumenBridge.Sleepwalker;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace LumenBridge.Tests.PlayMode
{
    public sealed class LevelFlowPlayTests
    {
        private GameObject _root;
        private BeamSystem _beamSystem;
        private LevelSession _session;
        private SleepwalkerMotor _motor;
        private RotatableOptic _rotLamp;
        private DreamStar _star;
        private Bed _bed;
        private KillLine _kill;

        [SetUp]
        public void SetUp()
        {
            _root = new GameObject("FlowTestRoot");

            var beamGo = new GameObject("BeamSystem");
            beamGo.transform.SetParent(_root.transform);
            _beamSystem = beamGo.AddComponent<BeamSystem>();
            var poolGo = new GameObject("ColliderPool");
            poolGo.transform.SetParent(beamGo.transform);
            poolGo.AddComponent<BeamColliderPool>();

            _session = _root.AddComponent<LevelSession>();

            var levelGo = new GameObject("LevelRoot");
            levelGo.transform.SetParent(_root.transform);
            var levelRoot = levelGo.AddComponent<LevelRoot>();

            var spawnGo = new GameObject("Spawn");
            spawnGo.transform.SetParent(levelGo.transform);
            spawnGo.transform.position = new Vector3(-2f, 0.06f, 0f);

            // Lamp with RotatableOptic
            var lampGo = new GameObject("Lamp_01");
            lampGo.transform.SetParent(levelGo.transform);
            lampGo.transform.position = new Vector3(-3f, 0f, 0f);
            var lamp = lampGo.AddComponent<Lamp>();
            lamp.Configure(lampGo.transform, 0.1f);
            _rotLamp = lampGo.AddComponent<RotatableOptic>();
            _rotLamp.Configure(lampGo.transform, null, 1f, false, -180f, 180f, 0f);

            // Nell
            var nellGo = new GameObject("Nell");
            nellGo.transform.SetParent(levelGo.transform);
            nellGo.layer = LayerMask.NameToLayer("Nell");
            _motor = nellGo.AddComponent<SleepwalkerMotor>();
            _motor.SetTuning(ScriptableObject.CreateInstance<SleepwalkerTuning>());

            // Star at x=-0.5
            var starGo = new GameObject("Star");
            starGo.transform.SetParent(levelGo.transform);
            starGo.layer = LayerMask.NameToLayer("Triggers");
            starGo.transform.position = new Vector3(-0.5f, 0.3f, 0f);
            var sCol = starGo.AddComponent<CircleCollider2D>();
            sCol.radius = 0.5f;
            _star = starGo.AddComponent<DreamStar>();

            // Bed at x=2.5
            var bedGo = new GameObject("Bed");
            bedGo.transform.SetParent(levelGo.transform);
            bedGo.layer = LayerMask.NameToLayer("Triggers");
            bedGo.transform.position = new Vector3(2.5f, 0.4f, 0f);
            var bCol = bedGo.AddComponent<BoxCollider2D>();
            bCol.size = new Vector2(1.2f, 1.2f);
            _bed = bedGo.AddComponent<Bed>();

            // KillLine at y=-3
            var killGo = new GameObject("KillLine");
            killGo.transform.SetParent(levelGo.transform);
            killGo.layer = LayerMask.NameToLayer("Triggers");
            killGo.transform.position = new Vector3(0f, -3f, 0f);
            var kCol = killGo.AddComponent<BoxCollider2D>();
            kCol.size = new Vector2(20f, 1f);
            _kill = killGo.AddComponent<KillLine>();

            levelRoot.Configure(null, _motor, spawnGo.transform, 1, _bed, new[] { _star });
            _session.BindLevel(levelRoot, _beamSystem);
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
            if (_root != null) Object.Destroy(_root);
        }

        [UnityTest]
        public IEnumerator BedTriggersWonOnce_AndRewindKeepsAnglesAndResetsStars()
        {
            int wonCount = 0;
            _session.PhaseChanged += p => { if (p == LevelPhase.Won) wonCount++; };

            _rotLamp.SetAngle(5f, true);
            _beamSystem.ForceRetraceNow();
            _session.StartDreamWalk();

            Time.timeScale = 4f;
            float t = 0f;
            while (_session.Phase == LevelPhase.Walk && t < 10f)
            {
                t += Time.fixedDeltaTime;
                yield return new WaitForFixedUpdate();
            }
            Time.timeScale = 1f;

            Assert.AreEqual(LevelPhase.Won, _session.Phase);
            Assert.AreEqual(1, wonCount);
            Assert.AreEqual(1, _session.StarsCollected);

            // Now rewind: angle 5 deg must be preserved, stars reset to 0!
            _session.RewindToPlan();
            Assert.AreEqual(LevelPhase.Plan, _session.Phase);
            Assert.AreEqual(5f, _rotLamp.CurrentAngleDeg, 0.01f);
            Assert.AreEqual(0, _session.StarsCollected);
            Assert.IsFalse(_star.IsCollected);
        }

        [UnityTest]
        public IEnumerator KillLineTriggersFailed()
        {
            _rotLamp.SetAngle(-70f, true); // aim beam down so Nell falls
            _beamSystem.ForceRetraceNow();
            _session.StartDreamWalk();

            Time.timeScale = 4f;
            float t = 0f;
            while (_session.Phase == LevelPhase.Walk && t < 8f)
            {
                t += Time.fixedDeltaTime;
                yield return new WaitForFixedUpdate();
            }
            Time.timeScale = 1f;

            Assert.AreEqual(LevelPhase.Failed, _session.Phase);
        }
    }
}
