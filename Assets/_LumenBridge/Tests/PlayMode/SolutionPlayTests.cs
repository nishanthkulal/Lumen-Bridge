using System.Collections;
using System.Collections.Generic;
using LumenBridge.Level;
using LumenBridge.Light;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace LumenBridge.Tests.PlayMode
{
    public sealed class SolutionPlayTests
    {
        private GameObject _harness;
        private BeamSystem _beamSystem;
        private LevelSession _session;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _harness = new GameObject("SolutionTestHarness");
            Object.DontDestroyOnLoad(_harness);

            var beamGo = new GameObject("BeamSystem");
            beamGo.transform.SetParent(_harness.transform);
            _beamSystem = beamGo.AddComponent<BeamSystem>();
            var poolGo = new GameObject("ColliderPool");
            poolGo.transform.SetParent(beamGo.transform);
            poolGo.AddComponent<BeamColliderPool>();

            _session = _harness.AddComponent<LevelSession>();
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.timeScale = 1f;
            if (_harness != null) Object.Destroy(_harness);
            yield return null;
        }

        [UnityTest]
        public IEnumerator AllTenLevels_FailUntouched_AndWinWithHintSolutions(
            [Values(1, 2, 3, 4, 5, 6, 7, 8, 9, 10)] int levelIndex)
        {
            string sceneName = $"L{levelIndex:00}";
            AsyncOperation loadOp = SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Single);
            while (!loadOp.isDone) yield return null;

            LevelRoot root = Object.FindAnyObjectByType<LevelRoot>();
            Assert.IsNotNull(root, $"LevelRoot missing in {sceneName}");
            Assert.IsNotNull(root.Definition, $"LevelDefinition missing in {sceneName}");

            _session.BindLevel(root, _beamSystem);
            yield return new WaitForFixedUpdate();

            // 1. Verify default starting angles fail safely (do not solve the level untouched)
            Time.timeScale = 6f;
            _session.StartDreamWalk();
            float elapsed = 0f;
            while (_session.Phase == LevelPhase.Walk && elapsed < 25f)
            {
                elapsed += Time.fixedDeltaTime;
                yield return new WaitForFixedUpdate();
            }
            Assert.AreEqual(LevelPhase.Failed, _session.Phase, $"{sceneName} must fail visibly if untouched.");

            // 2. Rewind and apply stored hint solutions (including timed mid-walk entries)
            _session.RewindToPlan();
            yield return new WaitForFixedUpdate();

            Dictionary<string, RotatableOptic> rotByName = new Dictionary<string, RotatableOptic>();
            foreach (RotatableOptic rot in root.GetComponentsInChildren<RotatableOptic>(true))
            {
                rotByName[rot.gameObject.name] = rot;
            }

            HintSolutionEntry[] hints = root.Definition.hintSolutions;
            bool[] applied = new bool[hints.Length];
            for (int i = 0; i < hints.Length; i++)
            {
                if (hints[i].triggerWalkSeconds <= 0.001f)
                {
                    Assert.IsTrue(rotByName.TryGetValue(hints[i].opticName, out RotatableOptic r),
                        $"{sceneName}: missing optic '{hints[i].opticName}'");
                    r.SetAngleImmediate(hints[i].solutionAngleDeg);
                    applied[i] = true;
                }
            }
            _beamSystem.ForceRetraceNow();
            yield return new WaitForFixedUpdate();

            _session.StartDreamWalk();
            float walkElapsed = 0f;
            float maxWalkSeconds = levelIndex == 10 ? 45f : 28f;
            while (_session.Phase == LevelPhase.Walk && walkElapsed < maxWalkSeconds)
            {
                walkElapsed += Time.fixedDeltaTime;
                for (int i = 0; i < hints.Length; i++)
                {
                    if (!applied[i] && walkElapsed >= hints[i].triggerWalkSeconds)
                    {
                        if (rotByName.TryGetValue(hints[i].opticName, out RotatableOptic r))
                        {
                            r.SetAngleImmediate(hints[i].solutionAngleDeg);
                            _beamSystem.ForceRetraceNow();
                        }
                        applied[i] = true;
                    }
                }
                yield return new WaitForFixedUpdate();
            }

            Time.timeScale = 1f;
            Assert.AreEqual(LevelPhase.Won, _session.Phase,
                $"{sceneName} did not reach Bed with hint solutions (stuck at {root.Sleepwalker.Position}, state={root.Sleepwalker.State}, elapsed={walkElapsed:F2}s).");
        }
    }
}
