using System;
using UnityEngine;

namespace LumenBridge.Sleepwalker
{
    public enum SleepwalkState
    {
        Idle = 0,
        Walk = 1,
        Turn = 2,
        Fall = 3,
        HardLand = 4,
        Won = 5,
        WokeUp = 6
    }

    /// <summary>
    /// Custom non-allocating kinematic raycast controller for Nell.
    /// Runs in FixedUpdate (50 Hz) with Rigidbody2D interpolation for smooth 60 fps motion.
    /// Zero per-frame heap allocations.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D), typeof(CapsuleCollider2D))]
    public sealed class SleepwalkerMotor : MonoBehaviour
    {
        [SerializeField] private SleepwalkerTuning tuning;

        public event Action<SleepwalkState> StateChanged;
        public event Action<int> FacingChanged;
        public event Action SteppedOnBeam;
        public event Action HardLanded;
        public event Action SteepSlopeTurned;
        public event Action StarCollected;
        public event Action ReachedBed;
        public event Action FellBelowKillLine;

        private Rigidbody2D _rb;
        private CapsuleCollider2D _capsule;
        private readonly RaycastHit2D[] _hitBuffer = new RaycastHit2D[12];
        private readonly System.Collections.Generic.List<Vector2> _edgePointsScratch = new System.Collections.Generic.List<Vector2>(2);
        private ContactFilter2D _groundFilter;
        private ContactFilter2D _worldWallFilter;

        private int _worldLayer;
        private int _beamLayer;
        private Vector2 _pos;
        private Vector2 _startPos;
        private int _facing = 1;
        private float _verticalVel;
        private float _stateTimer;
        private float _fallStartY;
        private float _stepAudioCooldown;
        private bool _isGrounded;
        private bool _wasOnBeam;
        private SleepwalkState _state = SleepwalkState.Idle;

        public SleepwalkState State => _state;
        public int Facing => _facing;
        public bool IsGrounded => _isGrounded;
        public Vector2 Position => _pos;

        private void Awake()
        {
            _rb = GetComponent<Rigidbody2D>();
            _capsule = GetComponent<CapsuleCollider2D>();

            _rb.bodyType = RigidbodyType2D.Kinematic;
            _rb.interpolation = RigidbodyInterpolation2D.Interpolate;
            _rb.useFullKinematicContacts = false;
            _rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

            if (tuning == null)
            {
                tuning = ScriptableObject.CreateInstance<SleepwalkerTuning>();
            }

            _capsule.direction = CapsuleDirection2D.Vertical;
            _capsule.size = new Vector2(tuning.colliderWidth, tuning.colliderHeight);
            _capsule.offset = new Vector2(0f, tuning.colliderHeight * 0.5f);
            _capsule.isTrigger = true;

            _worldLayer = LayerMask.NameToLayer("World");
            _beamLayer = LayerMask.NameToLayer("Beam");

            int worldMask = _worldLayer >= 0 ? (1 << _worldLayer) : 1;
            int beamMask = _beamLayer >= 0 ? (1 << _beamLayer) : 0;

            _groundFilter = ContactFilter2D.noFilter;
            _groundFilter.useTriggers = false;
            _groundFilter.SetLayerMask(worldMask | beamMask);

            _worldWallFilter = ContactFilter2D.noFilter;
            _worldWallFilter.useTriggers = false;
            _worldWallFilter.SetLayerMask(worldMask);

            _startPos = transform.position;
            _pos = _startPos;
        }

        public void SetTuning(SleepwalkerTuning customTuning)
        {
            if (customTuning != null)
            {
                tuning = customTuning;
                if (_capsule != null)
                {
                    _capsule.size = new Vector2(tuning.colliderWidth, tuning.colliderHeight);
                    _capsule.offset = new Vector2(0f, tuning.colliderHeight * 0.5f);
                }
            }
        }

        public void SetStartPose(Vector2 startPos, int facingDir = 1)
        {
            _startPos = startPos;
            ResetToPlan(facingDir);
        }

        public void ResetToPlan(int facingDir = 1)
        {
            _pos = _startPos;
            _facing = facingDir >= 0 ? 1 : -1;
            _verticalVel = 0f;
            _stateTimer = 0f;
            _isGrounded = false;
            _wasOnBeam = false;
            _fallStartY = _pos.y;
            transform.position = _pos;
            if (_rb != null)
            {
                _rb.position = _pos;
            }
            SetState(SleepwalkState.Idle);
            FacingChanged?.Invoke(_facing);
        }

        public void BeginWalk()
        {
            if (_state == SleepwalkState.Won || _state == SleepwalkState.WokeUp)
            {
                return;
            }
            _verticalVel = 0f;
            _fallStartY = _pos.y;
            if (TryFindGround(_pos, tuning.stepHeight + 0.05f + tuning.groundSnapDistance, false, out RaycastHit2D groundHit, out bool onBeam))
            {
                _pos.y = groundHit.point.y;
                _isGrounded = true;
                _wasOnBeam = onBeam;
                SetState(SleepwalkState.Walk);
            }
            else
            {
                _isGrounded = false;
                _wasOnBeam = false;
                SetState(SleepwalkState.Fall);
            }
        }

        public void ForceWin()
        {
            if (_state == SleepwalkState.Won || _state == SleepwalkState.WokeUp) return;
            _verticalVel = 0f;
            SetState(SleepwalkState.Won);
            ReachedBed?.Invoke();
        }

        public void ForceWakeUp()
        {
            if (_state == SleepwalkState.Won || _state == SleepwalkState.WokeUp) return;
            _verticalVel = 0f;
            SetState(SleepwalkState.WokeUp);
            FellBelowKillLine?.Invoke();
        }

        public void NotifyStarCollected()
        {
            StarCollected?.Invoke();
        }

        private void FixedUpdate()
        {
            if (_state == SleepwalkState.Idle || _state == SleepwalkState.Won || _state == SleepwalkState.WokeUp)
            {
                return;
            }

            float dt = Time.fixedDeltaTime;
            if (_stepAudioCooldown > 0f) _stepAudioCooldown -= dt;

            switch (_state)
            {
                case SleepwalkState.Turn:
                    _stateTimer -= dt;
                    if (_stateTimer <= 0f)
                    {
                        _facing = -_facing;
                        FacingChanged?.Invoke(_facing);
                        SetState(SleepwalkState.Walk);
                    }
                    break;

                case SleepwalkState.HardLand:
                    _stateTimer -= dt;
                    if (_stateTimer <= 0f)
                    {
                        SetState(SleepwalkState.Walk);
                    }
                    break;

                case SleepwalkState.Walk:
                    StepWalk(dt);
                    break;

                case SleepwalkState.Fall:
                    StepFall(dt);
                    break;
            }

            _rb.MovePosition(_pos);
        }

        private void StepWalk(float dt)
        {
            float dx = _facing * tuning.walkSpeed * dt;
            float halfW = tuning.colliderWidth * 0.5f;

            // 1. Check solid World wall ahead above stepHeight
            if (HasWorldWallAhead(_pos, _facing, halfW + Mathf.Abs(dx) + 0.04f))
            {
                StartTurn(false);
                return;
            }

            // 2. Check forward ground / ramp / steep beam ahead
            float probeX = _pos.x + _facing * (halfW * 0.65f + Mathf.Abs(dx));
            Vector2 probeOrigin = new Vector2(probeX, _pos.y + tuning.stepHeight + 0.15f);
            float probeDist = tuning.stepHeight + 0.15f + tuning.groundSnapDistance + 0.1f;

            if (TryRaycastSupport(probeOrigin, probeDist, _pos.y + tuning.stepHeight + 0.03f, out RaycastHit2D aheadHit, out bool aheadOnBeam))
            {
                float slopeDeg = GetEffectiveSlopeDegrees(aheadHit, aheadOnBeam, out bool uphillInFacing);
                if (slopeDeg > tuning.maxWalkableSlopeDeg && uphillInFacing)
                {
                    StartTurn(true);
                    return;
                }
            }

            // 3. Advance horizontally
            Vector2 candidate = new Vector2(_pos.x + dx, _pos.y);

            // 4. Ground snap / follow slope / step up up to stepHeight (0.2) or snap down up to groundSnapDistance (0.15)
            float castUp = tuning.stepHeight + 0.05f;
            float castDown = tuning.groundSnapDistance;
            if (TryFindGround(candidate, castUp + castDown, true, out RaycastHit2D groundHit, out bool onBeam))
            {
                float deltaY = groundHit.point.y - _pos.y;
                float slopeDeg = GetEffectiveSlopeDegrees(groundHit, onBeam, out bool uphillInFacing);

                if (slopeDeg > tuning.maxWalkableSlopeDeg && (uphillInFacing || deltaY > 0.03f))
                {
                    StartTurn(true);
                    return;
                }

                // If beam dropped away faster than groundSnapDistance (0.15), fall!
                if (deltaY < -tuning.groundSnapDistance)
                {
                    BeginFallFromWalk();
                    return;
                }

                _pos.x = candidate.x;
                _pos.y = groundHit.point.y;
                _isGrounded = true;

                if (onBeam && (!_wasOnBeam || _stepAudioCooldown <= 0f))
                {
                    if (!_wasOnBeam)
                    {
                        SteppedOnBeam?.Invoke();
                    }
                    _stepAudioCooldown = 0.42f;
                }
                _wasOnBeam = onBeam;
            }
            else
            {
                // Keep horizontal step over ledge and enter Fall
                _pos.x = candidate.x;
                BeginFallFromWalk();
            }
        }

        private void StepFall(float dt)
        {
            _verticalVel = Mathf.Max(-tuning.maxFallSpeed, _verticalVel - tuning.gravity * dt);
            float dy = _verticalVel * dt;
            float prevY = _pos.y;
            float nextY = prevY + dy;

            // Light forward drift? GDD: falls when there is nothing under her. Keep pure vertical drop or tiny inertia?
            // Pure vertical drop matches "falls when there is nothing under her" cleanly & predictably.
            float castStartY = prevY + 0.08f;
            float castDist = (castStartY - nextY) + 0.04f;

            if (TryFindLandingGround(new Vector2(_pos.x, castStartY), castDist, prevY + 0.06f, out RaycastHit2D hit, out bool onBeam))
            {
                float slopeDeg = Vector2.Angle(hit.normal, Vector2.up);
                _pos.y = hit.point.y;
                float fallDistance = _fallStartY - _pos.y;
                _verticalVel = 0f;
                _isGrounded = true;
                _wasOnBeam = onBeam;

                if (onBeam)
                {
                    SteppedOnBeam?.Invoke();
                }

                if (fallDistance > tuning.hardLandDistanceThreshold)
                {
                    _stateTimer = tuning.hardLandPauseDuration;
                    SetState(SleepwalkState.HardLand);
                    HardLanded?.Invoke();
                }
                else if (slopeDeg > tuning.maxWalkableSlopeDeg)
                {
                    StartTurn(true);
                }
                else
                {
                    SetState(SleepwalkState.Walk);
                }
            }
            else
            {
                _pos.y = nextY;
                _isGrounded = false;
            }
        }

        private void BeginFallFromWalk()
        {
            _isGrounded = false;
            _wasOnBeam = false;
            _verticalVel = 0f;
            _fallStartY = _pos.y;
            SetState(SleepwalkState.Fall);
        }

        private void StartTurn(bool steepSlope)
        {
            _stateTimer = tuning.turnDuration;
            SetState(SleepwalkState.Turn);
            if (steepSlope)
            {
                SteepSlopeTurned?.Invoke();
            }
        }

        private void SetState(SleepwalkState next)
        {
            if (_state == next) return;
            _state = next;
            StateChanged?.Invoke(next);
        }

        private bool HasWorldWallAhead(Vector2 feetPos, int dir, float checkDist)
        {
            Vector2 dirVec = dir > 0 ? Vector2.right : Vector2.left;
            // Check chest and waist heights; ignore step-height obstacles <= 0.2u (no array: zero GC per step)
            for (int h = 0; h < 3; h++)
            {
                float height = h == 0 ? tuning.stepHeight + 0.08f : (h == 1 ? tuning.colliderHeight * 0.55f : tuning.colliderHeight * 0.88f);
                Vector2 origin = new Vector2(feetPos.x, feetPos.y + height);
                int count = Physics2D.Raycast(origin, dirVec, _worldWallFilter, _hitBuffer, checkDist);
                for (int i = 0; i < count; i++)
                {
                    RaycastHit2D hit = _hitBuffer[i];
                    if (hit.collider == null || hit.collider == _capsule) continue;
                    float slope = Vector2.Angle(hit.normal, Vector2.up);
                    if (slope > tuning.maxWalkableSlopeDeg)
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        private bool TryFindGround(Vector2 feetPos, float totalDistance, bool walking, out RaycastHit2D bestHit, out bool onBeam)
        {
            float halfFoot = tuning.colliderWidth * 0.35f;
            float startY = feetPos.y + tuning.stepHeight + 0.05f;
            float maxAcceptY = feetPos.y + tuning.stepHeight + 0.02f;

            // Cast center, front foot, and back foot so she stays supported cleanly across beam junctions
            if (TryRaycastSupport(new Vector2(feetPos.x, startY), totalDistance, maxAcceptY, out bestHit, out onBeam))
            {
                return true;
            }
            if (TryRaycastSupport(new Vector2(feetPos.x + _facing * halfFoot, startY), totalDistance, maxAcceptY, out bestHit, out onBeam))
            {
                return true;
            }
            if (walking && TryRaycastSupport(new Vector2(feetPos.x - _facing * halfFoot, startY), totalDistance, maxAcceptY, out bestHit, out onBeam))
            {
                return true;
            }
            return false;
        }

        private bool TryFindLandingGround(Vector2 castOrigin, float distance, float maxFeetY, out RaycastHit2D bestHit, out bool onBeam)
        {
            float halfFoot = tuning.colliderWidth * 0.3f;
            if (TryRaycastSupport(castOrigin, distance, maxFeetY, out bestHit, out onBeam))
            {
                return true;
            }
            if (TryRaycastSupport(new Vector2(castOrigin.x + halfFoot, castOrigin.y), distance, maxFeetY, out bestHit, out onBeam))
            {
                return true;
            }
            if (TryRaycastSupport(new Vector2(castOrigin.x - halfFoot, castOrigin.y), distance, maxFeetY, out bestHit, out onBeam))
            {
                return true;
            }
            return false;
        }

        private bool TryRaycastSupport(Vector2 origin, float distance, float maxValidSurfaceY, out RaycastHit2D bestHit, out bool onBeam)
        {
            int count = Physics2D.Raycast(origin, Vector2.down, _groundFilter, _hitBuffer, distance);
            bestHit = default;
            onBeam = false;
            float highestY = float.MinValue;
            bool found = false;

            for (int i = 0; i < count; i++)
            {
                RaycastHit2D hit = _hitBuffer[i];
                if (hit.collider == null || hit.collider == _capsule) continue;

                bool hitIsBeam = hit.collider.gameObject.layer == _beamLayer;
                if (hitIsBeam)
                {
                    // One-way: must hit from above and surface cannot be overhead
                    if (hit.normal.y < 0.15f) continue;
                    if (hit.point.y > maxValidSurfaceY) continue;
                    // Ignore unwalkably steep beams (>40 deg) during fall landing so she never bounces endlessly
                    if (!Mathf.Approximately(maxValidSurfaceY, _pos.y + tuning.stepHeight + 0.02f) &&
                        hit.collider is EdgeCollider2D edge && edge.pointCount >= 2)
                    {
                        edge.GetPoints(_edgePointsScratch);
                        if (_edgePointsScratch.Count >= 2)
                        {
                            Vector2 d = _edgePointsScratch[1] - _edgePointsScratch[0];
                            float beamSlope = Mathf.Atan2(Mathf.Abs(d.y), Mathf.Abs(d.x)) * Mathf.Rad2Deg;
                            if (beamSlope > tuning.maxWalkableSlopeDeg) continue;
                        }
                    }
                }
                else
                {
                    if (hit.normal.y < 0.1f) continue;
                    if (hit.point.y > maxValidSurfaceY) continue;
                }

                if (hit.point.y > highestY)
                {
                    highestY = hit.point.y;
                    bestHit = hit;
                    onBeam = hitIsBeam;
                    found = true;
                }
            }

            return found;
        }

        private float GetEffectiveSlopeDegrees(RaycastHit2D hit, bool isBeam, out bool uphillInFacing)
        {
            if (isBeam && hit.collider is EdgeCollider2D edge && edge.pointCount >= 2)
            {
                edge.GetPoints(_edgePointsScratch);
                if (_edgePointsScratch.Count >= 2)
                {
                    Vector2 delta = _edgePointsScratch[1] - _edgePointsScratch[0];
                    if (delta.sqrMagnitude > 1e-5f)
                    {
                        float absDx = Mathf.Abs(delta.x);
                        float slope = Mathf.Atan2(Mathf.Abs(delta.y), absDx) * Mathf.Rad2Deg;
                        // Determine whether moving in _facing direction goes uphill along this beam
                        float dyPerFacing = delta.x >= 0f ? delta.y * _facing : -delta.y * _facing;
                        uphillInFacing = dyPerFacing > 0.02f && absDx > 0.01f;
                        return slope;
                    }
                }
            }

            float normalSlope = Vector2.Angle(hit.normal, Vector2.up);
            uphillInFacing = (_facing * hit.normal.x) < -0.05f || hit.point.y > _pos.y + 0.02f;
            return normalSlope;
        }
    }
}
