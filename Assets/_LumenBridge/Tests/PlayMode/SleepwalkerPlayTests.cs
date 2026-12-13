using System.Collections;
using LumenBridge.Light;
using LumenBridge.Sleepwalker;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace LumenBridge.Tests.PlayMode
{
    public sealed class SleepwalkerPlayTests
    {
        private GameObject _rigRoot;
        private BeamSystem _beamSystem;
        private SleepwalkerMotor _motor;
        private int _worldLayer;

        [SetUp]
        public void SetUp()
        {
            _worldLayer = LayerMask.NameToLayer("World");
            _rigRoot = new GameObject("TestRig");

            var beamGo = new GameObject("BeamSystem");
            beamGo.transform.SetParent(_rigRoot.transform);
            _beamSystem = beamGo.AddComponent<BeamSystem>();
            var colPoolGo = new GameObject("ColliderPool");
            colPoolGo.transform.SetParent(beamGo.transform);
            colPoolGo.AddComponent<BeamColliderPool>();

            var nellGo = new GameObject("Nell");
            nellGo.transform.SetParent(_rigRoot.transform);
            nellGo.layer = LayerMask.NameToLayer("Nell");
            _motor = nellGo.AddComponent<SleepwalkerMotor>();
            _motor.SetTuning(ScriptableObject.CreateInstance<SleepwalkerTuning>());
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
            if (_rigRoot != null) Object.Destroy(_rigRoot);
        }

        private Lamp CreateLamp(Vector2 pos, float angleDeg)
        {
            var go = new GameObject("Lamp");
            go.transform.SetParent(_rigRoot.transform);
            go.transform.position = pos;
            go.transform.localEulerAngles = new Vector3(0f, 0f, angleDeg);
            var lamp = go.AddComponent<Lamp>();
            lamp.Configure(go.transform, 0.1f);
            return lamp;
        }

        [UnityTest]
        public IEnumerator WalksFlatBeam_AndPassesUnderOverheadBeam()
        {
            CreateLamp(new Vector2(-2f, 0f), 0f);
            CreateLamp(new Vector2(-2f, 0.7f), 0f); // head-height beam should not block!
            _beamSystem.RegisterLevelRoot(_rigRoot.transform);

            _motor.SetStartPose(new Vector2(-1f, 0.06f), 1);
            _motor.BeginWalk();

            Time.timeScale = 4f;
            yield return new WaitForSeconds(4f);
            Time.timeScale = 1f;

            Assert.Greater(_motor.Position.x, 0.0f);
            Assert.AreEqual(SleepwalkState.Walk, _motor.State);
        }

        [UnityTest]
        public IEnumerator TurnsAtWall_AndClimbs30DegBeam()
        {
            // 30-degree upward beam starting at x=0,y=0
            CreateLamp(new Vector2(-2f, 0f), 0f);
            CreateLamp(new Vector2(0f, 0f), 30f);

            // Solid wall on World layer at x=3.5
            var wall = new GameObject("Wall");
            wall.transform.SetParent(_rigRoot.transform);
            wall.layer = _worldLayer;
            wall.transform.position = new Vector3(3.5f, 1.5f, 0f);
            var box = wall.AddComponent<BoxCollider2D>();
            box.size = new Vector2(1f, 5f);

            _beamSystem.RegisterLevelRoot(_rigRoot.transform);
            _motor.SetStartPose(new Vector2(-0.5f, 0.06f), 1);
            _motor.BeginWalk();

            Time.timeScale = 4f;
            float elapsed = 0f;
            bool climbed = false;
            bool turned = false;
            while (elapsed < 12f)
            {
                if (_motor.Position.y > 0.5f) climbed = true;
                if (_motor.Facing < 0)
                {
                    turned = true;
                    break;
                }
                elapsed += Time.fixedDeltaTime;
                yield return new WaitForFixedUpdate();
            }
            Time.timeScale = 1f;

            Assert.IsTrue(climbed, "Nell should climb a 30 degree beam.");
            Assert.IsTrue(turned, "Nell should turn around at the wall.");
        }

        [UnityTest]
        public IEnumerator TurnsAt45DegreeSteepBeam()
        {
            CreateLamp(new Vector2(-3f, 0f), 0f);
            CreateLamp(new Vector2(0f, 0f), 45f);
            _beamSystem.RegisterLevelRoot(_rigRoot.transform);

            _motor.SetStartPose(new Vector2(-1.0f, 0.06f), 1);
            _motor.BeginWalk();

            Time.timeScale = 3f;
            bool turned = false;
            for (int i = 0; i < 200; i++)
            {
                if (_motor.Facing < 0)
                {
                    turned = true;
                    break;
                }
                yield return new WaitForFixedUpdate();
            }
            Time.timeScale = 1f;

            Assert.IsTrue(turned, "Nell must turn around on a 45 degree slope (> 40 deg).");
        }

        [UnityTest]
        public IEnumerator RidesSlowlyRotatingBeam_AndFallsWhenBeamLeaves()
        {
            var lamp = CreateLamp(new Vector2(-2f, 0f), 0f);
            var rot = lamp.gameObject.AddComponent<RotatableOptic>();
            rot.Configure(lamp.transform, null, 1f, false, -180f, 180f, 0f);
            _beamSystem.RegisterLevelRoot(_rigRoot.transform);

            _motor.SetStartPose(new Vector2(0.5f, 0.06f), 1);
            _motor.BeginWalk();

            // Slowly rotate beam down to -15 deg in small steps
            for (int step = 1; step <= 15; step++)
            {
                rot.SetAngleImmediate(-step);
                _beamSystem.ForceRetraceNow();
                yield return new WaitForFixedUpdate();
            }

            Assert.AreNotEqual(SleepwalkState.Fall, _motor.State, "Nell should ride a slowly rotating beam.");
            Assert.Less(_motor.Position.y, -0.1f);

            // Now snap the beam far away immediately (> 0.15 units in one frame) -> Nell falls
            rot.SetAngleImmediate(-80f);
            _beamSystem.ForceRetraceNow();
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();

            Assert.AreEqual(SleepwalkState.Fall, _motor.State, "Nell should fall when the beam leaves abruptly.");
        }
    }
}
