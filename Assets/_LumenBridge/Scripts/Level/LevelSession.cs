using System;
using System.Collections.Generic;
using LumenBridge.Light;
using LumenBridge.Sleepwalker;
using UnityEngine;

namespace LumenBridge.Level
{
    public enum LevelPhase
    {
        Plan = 0,
        Walk = 1,
        Won = 2,
        Failed = 3
    }

    /// <summary>
    /// Manages the active level's phase (Plan, Walk, Won, Failed), collected stars,
    /// hint charges (3 per level), and angle preservation across Rewind.
    /// </summary>
    public sealed class LevelSession : MonoBehaviour
    {
        public const int MaxHintsPerLevel = 3;

        public event Action<LevelPhase> PhaseChanged;
        public event Action<int> StarsChanged;
        public event Action<int> HintsChanged;

        private LevelRoot _root;
        private BeamSystem _beamSystem;
        private SleepwalkerMotor _motor;
        private readonly List<RotatableOptic> _rotatables = new List<RotatableOptic>(16);
        private readonly Dictionary<string, RotatableOptic> _rotatableByName = new Dictionary<string, RotatableOptic>(16);

        private LevelPhase _phase = LevelPhase.Plan;
        private int _starsCollected;
        private int _hintsRemaining = MaxHintsPerLevel;
        private int _hintCursor;

        public LevelRoot Root => _root;
        public LevelPhase Phase => _phase;
        public int StarsCollected => _starsCollected;
        public int HintsRemaining => _hintsRemaining;

        public void BindLevel(LevelRoot root, BeamSystem beamSystem)
        {
            UnbindCurrent();

            _root = root;
            _beamSystem = beamSystem;
            if (_root == null) return;

            _motor = _root.Sleepwalker;
            if (_motor != null)
            {
                _motor.StarCollected += OnStarCollected;
                _motor.ReachedBed += OnReachedBed;
                _motor.FellBelowKillLine += OnFellBelowKillLine;

                Vector2 spawnPos = _root.NellSpawnPoint != null
                    ? (Vector2)_root.NellSpawnPoint.position
                    : (Vector2)_motor.transform.position;
                _motor.SetStartPose(spawnPos, _root.NellFacing);
            }

            _rotatables.Clear();
            _rotatableByName.Clear();
            _root.GetComponentsInChildren(true, _rotatables);
            for (int i = 0; i < _rotatables.Count; i++)
            {
                RotatableOptic opt = _rotatables[i];
                _rotatableByName[opt.gameObject.name] = opt;
                opt.ResetToInitial();
            }

            if (_beamSystem != null)
            {
                _beamSystem.RegisterLevelRoot(_root.transform);
            }

            _hintsRemaining = MaxHintsPerLevel;
            _hintCursor = 0;
            _starsCollected = 0;
            SetPhase(LevelPhase.Plan);
            StarsChanged?.Invoke(_starsCollected);
            HintsChanged?.Invoke(_hintsRemaining);
        }

        public void UnbindCurrent()
        {
            if (_motor != null)
            {
                _motor.StarCollected -= OnStarCollected;
                _motor.ReachedBed -= OnReachedBed;
                _motor.FellBelowKillLine -= OnFellBelowKillLine;
            }
            _motor = null;
            _root = null;
            _rotatables.Clear();
            _rotatableByName.Clear();
        }

        public void StartDreamWalk()
        {
            if (_phase != LevelPhase.Plan || _motor == null) return;
            SetPhase(LevelPhase.Walk);
            _motor.BeginWalk();
        }

        /// <summary>
        /// Rewinds to Plan keeping EVERY player-adjusted lamp/mirror angle,
        /// resetting Nell, collected stars, bed, clouds, and doors.
        /// </summary>
        public void RewindToPlan()
        {
            if (_root == null) return;

            _starsCollected = 0;
            StarsChanged?.Invoke(_starsCollected);

            DreamStar[] stars = _root.Stars;
            if (stars != null)
            {
                for (int i = 0; i < stars.Length; i++)
                {
                    if (stars[i] != null) stars[i].ResetStar();
                }
            }

            if (_root.Bed != null)
            {
                _root.Bed.ResetBed();
            }

            if (_motor != null)
            {
                _motor.ResetToPlan(_root.NellFacing);
            }

            if (_beamSystem != null)
            {
                _beamSystem.ResetClouds();
                _beamSystem.ForceRetraceNow();
            }

            SetPhase(LevelPhase.Plan);
        }

        /// <summary>
        /// Full restart: resets all lamp/mirror angles to their initial level defaults and rewinds.
        /// </summary>
        public void RestartLevelFull()
        {
            for (int i = 0; i < _rotatables.Count; i++)
            {
                _rotatables[i].ResetToInitial();
            }
            _hintsRemaining = MaxHintsPerLevel;
            _hintCursor = 0;
            HintsChanged?.Invoke(_hintsRemaining);
            RewindToPlan();
        }

        public bool TryUseHint()
        {
            if (_hintsRemaining <= 0 || _root == null || _root.Definition == null || _beamSystem == null)
            {
                return false;
            }

            HintSolutionEntry[] hints = _root.Definition.hintSolutions;
            if (hints == null || hints.Length == 0)
            {
                return false;
            }

            // Find the next optic whose angle differs from its hint solution, or cycle through hints.
            HintSolutionEntry chosen = hints[_hintCursor % hints.Length];
            for (int i = 0; i < hints.Length; i++)
            {
                int idx = (_hintCursor + i) % hints.Length;
                HintSolutionEntry entry = hints[idx];
                if (_rotatableByName.TryGetValue(entry.opticName, out RotatableOptic opt))
                {
                    if (Mathf.Abs(Mathf.DeltaAngle(opt.CurrentAngleDeg, entry.solutionAngleDeg)) > 3f)
                    {
                        chosen = entry;
                        _hintCursor = (idx + 1) % hints.Length;
                        break;
                    }
                }
            }

            if (_rotatableByName.TryGetValue(chosen.opticName, out RotatableOptic targetOptic))
            {
                Vector2 dir = new Vector2(
                    Mathf.Cos(chosen.solutionAngleDeg * Mathf.Deg2Rad),
                    Mathf.Sin(chosen.solutionAngleDeg * Mathf.Deg2Rad));
                _beamSystem.ShowGhostHint(targetOptic.PivotWorld, dir, 5f);
                _hintsRemaining--;
                HintsChanged?.Invoke(_hintsRemaining);
                return true;
            }

            return false;
        }

        private void Update()
        {
            if (_root == null || _root.Stars == null) return;
            float t = Time.time;
            DreamStar[] stars = _root.Stars;
            for (int i = 0; i < stars.Length; i++)
            {
                if (stars[i] != null && stars[i].gameObject.activeSelf)
                {
                    stars[i].StepVisual(t);
                }
            }
        }

        private void OnStarCollected()
        {
            if (_phase != LevelPhase.Walk) return;
            _starsCollected = Mathf.Min(3, _starsCollected + 1);
            StarsChanged?.Invoke(_starsCollected);
        }

        private void OnReachedBed()
        {
            if (_phase != LevelPhase.Walk) return;
            SetPhase(LevelPhase.Won);
        }

        private void OnFellBelowKillLine()
        {
            if (_phase != LevelPhase.Walk) return;
            SetPhase(LevelPhase.Failed);
        }

        private void SetPhase(LevelPhase next)
        {
            if (_phase == next) return;
            _phase = next;
            PhaseChanged?.Invoke(next);
        }
    }
}
