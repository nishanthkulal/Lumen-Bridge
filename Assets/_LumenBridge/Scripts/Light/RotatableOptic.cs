using UnityEngine;

namespace LumenBridge.Light
{
    /// <summary>
    /// Passive rotatable controller attached to free lamps and rotatable mirrors.
    /// Driven exclusively by TouchInputRouter and LevelSession (rewind/hints); has no Update loop.
    /// </summary>
    public sealed class RotatableOptic : MonoBehaviour
    {
        public const float MinTouchRadius = 0.8f;
        public const float SnapStepDegrees = 5f;

        [SerializeField] private Transform targetTransform;
        [SerializeField] private SpriteRenderer goldRingRenderer;
        [SerializeField] private float touchRadius = 0.9f;
        [SerializeField] private bool useAngleLimits;
        [SerializeField] private float minAngleDeg = -90f;
        [SerializeField] private float maxAngleDeg = 90f;
        [SerializeField] private float initialAngleDeg;

        private BeamSystem _beamSystem;
        private Color _ringBaseColor = new Color(1f, 0.8235f, 0.4784f, 0.78f);
        private Color _ringActiveColor = new Color(1f, 0.88f, 0.58f, 1f);
        private Vector3 _ringBaseScale = Vector3.one;
        private float _currentAngleDeg;
        private bool _isSelected;

        public float TouchRadius => Mathf.Max(MinTouchRadius, touchRadius);
        public Vector2 PivotWorld => targetTransform != null ? (Vector2)targetTransform.position : (Vector2)transform.position;
        public float CurrentAngleDeg => _currentAngleDeg;
        public float InitialAngleDeg => initialAngleDeg;
        public bool UseAngleLimits => useAngleLimits;
        public float MinAngleDeg => minAngleDeg;
        public float MaxAngleDeg => maxAngleDeg;

        private void Awake()
        {
            if (targetTransform == null)
            {
                targetTransform = transform;
            }
            if (goldRingRenderer != null)
            {
                _ringBaseScale = goldRingRenderer.transform.localScale;
                _ringBaseColor = goldRingRenderer.color;
                _ringActiveColor = new Color(
                    Mathf.Min(1f, _ringBaseColor.r * 1.15f),
                    Mathf.Min(1f, _ringBaseColor.g * 1.15f),
                    Mathf.Min(1f, _ringBaseColor.b * 1.15f),
                    1f);
            }
            _currentAngleDeg = NormalizeAngle(targetTransform.localEulerAngles.z);
            if (Mathf.Approximately(initialAngleDeg, 0f) && !Mathf.Approximately(_currentAngleDeg, 0f))
            {
                initialAngleDeg = _currentAngleDeg;
            }
        }

        public void Bind(BeamSystem beamSystem)
        {
            _beamSystem = beamSystem;
        }

        public void Configure(Transform target, SpriteRenderer ring, float radius, bool limits, float minDeg, float maxDeg, float startDeg)
        {
            targetTransform = target != null ? target : transform;
            goldRingRenderer = ring;
            touchRadius = Mathf.Max(MinTouchRadius, radius);
            useAngleLimits = limits;
            minAngleDeg = minDeg;
            maxAngleDeg = maxDeg;
            initialAngleDeg = startDeg;
            if (goldRingRenderer != null)
            {
                _ringBaseScale = goldRingRenderer.transform.localScale;
                _ringBaseColor = goldRingRenderer.color;
            }
            SetAngleImmediate(startDeg);
        }

        public void SetSelected(bool selected)
        {
            if (_isSelected == selected) return;
            _isSelected = selected;
            if (goldRingRenderer != null)
            {
                goldRingRenderer.transform.localScale = selected ? _ringBaseScale * 1.1f : _ringBaseScale;
                goldRingRenderer.color = selected ? _ringActiveColor : _ringBaseColor;
            }
        }

        /// <summary>
        /// Gentle "you can turn me" pulse on the gold ring, driven by the HUD while planning.
        /// k = 0 is the resting look, 1 is the brightest/largest. Ignored while the player holds it.
        /// </summary>
        public void SetAttractPulse(float k, bool allowScale)
        {
            if (_isSelected || goldRingRenderer == null) return;
            goldRingRenderer.transform.localScale = allowScale ? _ringBaseScale * (1f + 0.12f * k) : _ringBaseScale;
            Color c = _ringBaseColor;
            c.a = Mathf.Lerp(_ringBaseColor.a * 0.75f, 1f, k);
            goldRingRenderer.color = c;
        }

        public void ClearAttractPulse()
        {
            if (_isSelected || goldRingRenderer == null) return;
            goldRingRenderer.transform.localScale = _ringBaseScale;
            goldRingRenderer.color = _ringBaseColor;
        }

        public bool SetAngle(float rawAngleDeg, bool snapEnabled)
        {
            float angle = ProcessAngle(rawAngleDeg, snapEnabled, useAngleLimits, minAngleDeg, maxAngleDeg);
            if (Mathf.Approximately(angle, _currentAngleDeg))
            {
                return false;
            }

            ApplyAngle(angle);
            _beamSystem?.MarkDirty();
            return true;
        }

        public void SetAngleImmediate(float angleDeg)
        {
            float angle = ProcessAngle(angleDeg, false, useAngleLimits, minAngleDeg, maxAngleDeg);
            ApplyAngle(angle);
            _beamSystem?.MarkDirty();
        }

        public void ResetToInitial()
        {
            SetAngleImmediate(initialAngleDeg);
        }

        private void ApplyAngle(float angle)
        {
            _currentAngleDeg = angle;
            if (targetTransform != null)
            {
                targetTransform.localEulerAngles = new Vector3(0f, 0f, angle);
            }
        }

        public static float ProcessAngle(float angleDeg, bool snap, bool useLimits, float minDeg, float maxDeg)
        {
            float a = useLimits ? Mathf.Clamp(angleDeg, minDeg, maxDeg) : NormalizeAngle(angleDeg);
            if (snap)
            {
                a = Mathf.Round(a / SnapStepDegrees) * SnapStepDegrees;
                a = useLimits ? Mathf.Clamp(a, minDeg, maxDeg) : NormalizeAngle(a);
            }
            return a;
        }

        public static float NormalizeAngle(float angleDeg)
        {
            float a = Mathf.Repeat(angleDeg + 180f, 360f) - 180f;
            return Mathf.Approximately(a, -180f) ? 180f : a;
        }
    }
}
