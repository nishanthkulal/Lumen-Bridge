using System;
using System.Collections.Generic;
using LumenBridge.Light;
using LumenBridge.Platform;
using LumenBridge.Save;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using Touch = UnityEngine.InputSystem.EnhancedTouch.Touch;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;

namespace LumenBridge.Input
{
    /// <summary>
    /// Single-finger Enhanced Touch + Editor mouse input router.
    /// Finds the nearest RotatableOptic within its >= 0.8-unit touch circle,
    /// rotates smoothly around its pivot, and drives 5-degree snap feedback.
    /// Zero per-frame heap allocations.
    /// </summary>
    public sealed class TouchInputRouter : MonoBehaviour
    {
        public event Action<RotatableOptic> OpticGrabbed;
        public event Action<RotatableOptic, float> OpticRotatedStep;
        public event Action<RotatableOptic> OpticReleased;

        private Camera _mainCamera;
        private BeamSystem _beamSystem;
        private ProgressService _progress;
        private FrameRateService _frameRate;

        private bool _worldInputEnabled;
        private int _activeFingerId = -1;
        private bool _usingMouse;
        private RotatableOptic _selectedOptic;
        private float _startFingerAngle;
        private float _startOpticAngle;
        private float _lastReportedAngle;

        public bool WorldInputEnabled
        {
            get => _worldInputEnabled;
            set
            {
                _worldInputEnabled = value;
                if (!value)
                {
                    ReleaseActive();
                }
            }
        }

        public void Initialize(Camera cam, BeamSystem beamSystem, ProgressService progress, FrameRateService frameRate)
        {
            _mainCamera = cam;
            _beamSystem = beamSystem;
            _progress = progress;
            _frameRate = frameRate;
        }

        private void OnEnable()
        {
            EnhancedTouchSupport.Enable();
        }

        private void OnDisable()
        {
            ReleaseActive();
        }

        private void Update()
        {
            if (!_worldInputEnabled || _beamSystem == null || _mainCamera == null)
            {
                return;
            }

            var activeTouches = Touch.activeTouches;
            if (activeTouches.Count > 0)
            {
                HandleTouches(activeTouches);
                return;
            }

            if (_usingMouse || Touch.activeTouches.Count == 0)
            {
                HandleMouseFallback();
            }
        }

        private void HandleTouches(UnityEngine.InputSystem.Utilities.ReadOnlyArray<Touch> touches)
        {
            if (_activeFingerId < 0)
            {
                for (int i = 0; i < touches.Count; i++)
                {
                    Touch t = touches[i];
                    if (t.phase == TouchPhase.Began)
                    {
                        if (IsPointerOverUI(t.touchId)) continue;
                        TryBeginDrag(t.screenPosition, t.touchId, false);
                        break;
                    }
                }
            }
            else if (!_usingMouse)
            {
                for (int i = 0; i < touches.Count; i++)
                {
                    Touch t = touches[i];
                    if (t.touchId != _activeFingerId) continue;

                    if (t.phase == TouchPhase.Moved || t.phase == TouchPhase.Stationary)
                    {
                        UpdateDrag(t.screenPosition);
                    }
                    else if (t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled)
                    {
                        ReleaseActive();
                    }
                    break;
                }
            }
        }

        private void HandleMouseFallback()
        {
            Mouse mouse = Mouse.current;
            if (mouse == null) return;

            if (_activeFingerId < 0)
            {
                if (mouse.leftButton.wasPressedThisFrame)
                {
                    if (IsPointerOverUI(-1)) return;
                    Vector2 screenPos = mouse.position.ReadValue();
                    TryBeginDrag(screenPos, 0, true);
                }
            }
            else if (_usingMouse)
            {
                if (mouse.leftButton.isPressed)
                {
                    UpdateDrag(mouse.position.ReadValue());
                }
                else
                {
                    ReleaseActive();
                }
            }
        }

        private static bool IsPointerOverUI(int pointerId)
        {
            EventSystem es = EventSystem.current;
            return es != null && es.IsPointerOverGameObject(pointerId);
        }

        private void TryBeginDrag(Vector2 screenPos, int fingerId, bool isMouse)
        {
            _frameRate?.NotifyTouchActivity();

            Vector2 worldPos = ScreenToWorld(screenPos);
            RotatableOptic best = FindNearestRotatable(worldPos);
            if (best == null) return;

            _activeFingerId = fingerId;
            _usingMouse = isMouse;
            _selectedOptic = best;
            _selectedOptic.SetSelected(true);

            Vector2 pivot = _selectedOptic.PivotWorld;
            Vector2 delta = worldPos - pivot;
            _startFingerAngle = delta.sqrMagnitude > 0.0004f
                ? Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg
                : 0f;
            _startOpticAngle = _selectedOptic.CurrentAngleDeg;
            _lastReportedAngle = _startOpticAngle;

            OpticGrabbed?.Invoke(_selectedOptic);
        }

        private void UpdateDrag(Vector2 screenPos)
        {
            if (_selectedOptic == null) return;
            _frameRate?.NotifyTouchActivity();

            Vector2 worldPos = ScreenToWorld(screenPos);
            Vector2 pivot = _selectedOptic.PivotWorld;
            Vector2 delta = worldPos - pivot;
            if (delta.sqrMagnitude < 0.0025f) return;

            float currentFingerAngle = Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg;
            float angleDiff = Mathf.DeltaAngle(_startFingerAngle, currentFingerAngle);
            float targetAngle = _startOpticAngle + angleDiff;

            bool snap = _progress == null || _progress.Settings.angleSnap;
            if (_selectedOptic.SetAngle(targetAngle, snap))
            {
                float actualAngle = _selectedOptic.CurrentAngleDeg;
                if (Mathf.Abs(Mathf.DeltaAngle(_lastReportedAngle, actualAngle)) >= 4.5f || !snap)
                {
                    _lastReportedAngle = actualAngle;
                    OpticRotatedStep?.Invoke(_selectedOptic, actualAngle);
                }
            }
        }

        private void ReleaseActive()
        {
            if (_selectedOptic != null)
            {
                _selectedOptic.SetSelected(false);
                OpticReleased?.Invoke(_selectedOptic);
            }
            _selectedOptic = null;
            _activeFingerId = -1;
            _usingMouse = false;
        }

        private Vector2 ScreenToWorld(Vector2 screenPos)
        {
            Vector3 world = _mainCamera.ScreenToWorldPoint(new Vector3(screenPos.x, screenPos.y, -_mainCamera.transform.position.z));
            return new Vector2(world.x, world.y);
        }

        private RotatableOptic FindNearestRotatable(Vector2 worldPos)
        {
            IReadOnlyList<RotatableOptic> list = _beamSystem.Rotatables;
            RotatableOptic nearest = null;
            float bestDistSq = float.MaxValue;

            for (int i = 0; i < list.Count; i++)
            {
                RotatableOptic opt = list[i];
                if (opt == null || !opt.gameObject.activeInHierarchy) continue;

                float r = opt.TouchRadius;
                float distSq = (worldPos - opt.PivotWorld).sqrMagnitude;
                if (distSq <= r * r && distSq < bestDistSq)
                {
                    bestDistSq = distSq;
                    nearest = opt;
                }
            }
            return nearest;
        }
    }
}
