using System;
using System.Collections.Generic;
using UnityEngine;

namespace LumenBridge.Light
{
    /// <summary>
    /// Single light simulation MonoBehaviour with an update loop.
    /// Retraces beams only when marked dirty (skipping every other frame during drags, max 20 Hz for clouds),
    /// updates pooled mesh + colliders, and calls Physics2D.SyncTransforms once after a retrace.
    /// Zero per-frame heap allocations.
    /// </summary>
    public sealed class BeamSystem : MonoBehaviour
    {
        public const int MaxLamps = 16;
        public const float CloudRetraceInterval = 0.05f; // 20 times/sec max

        [SerializeField] private BeamMeshRenderer meshRenderer;
        [SerializeField] private BeamColliderPool colliderPool;
        [SerializeField] private bool useGoldSkin;

        public event Action<OpticKind, BeamColor, Vector2> OpticNewlyLit;
        public event Action<CrystalSensor, bool> SensorStateChanged;

        private readonly BeamTracer _tracer = new BeamTracer();
        private readonly LampEmitInfo[] _lampInfos = new LampEmitInfo[MaxLamps];
        private readonly RaycastHit2D[] _raycastHits = new RaycastHit2D[16];
        private readonly Dictionary<int, IOptic> _opticLookup = new Dictionary<int, IOptic>(64);
        private readonly HashSet<int> _prevHitOpticIds = new HashSet<int>();
        private readonly HashSet<int> _currHitOpticIds = new HashSet<int>();
        private readonly HashSet<int> _prevLitSensorIds = new HashSet<int>();
        private readonly HashSet<int> _currLitSensorIds = new HashSet<int>();

        private readonly List<Lamp> _lamps = new List<Lamp>(MaxLamps);
        private readonly List<CrystalSensor> _sensors = new List<CrystalSensor>(16);
        private readonly List<WaypointMover> _clouds = new List<WaypointMover>(8);
        private readonly List<RotatableOptic> _rotatables = new List<RotatableOptic>(16);

        private ContactFilter2D _rayFilter;
        private BeamRaycastDelegate _raycastDelegate;
        private bool _isDirty;
        private bool _skipNextTraceFrame;
        private float _cloudTimer;
        private bool _hasGhostHint;
        private Vector2 _ghostStart;
        private Vector2 _ghostDir;
        private float _ghostLength;
        private float _ghostTimer;

        public IReadOnlyList<RotatableOptic> Rotatables => _rotatables;
        public bool UseGoldSkin
        {
            get => useGoldSkin;
            set
            {
                if (useGoldSkin != value)
                {
                    useGoldSkin = value;
                    MarkDirty();
                }
            }
        }

        private void Awake()
        {
            if (meshRenderer == null) meshRenderer = GetComponentInChildren<BeamMeshRenderer>();
            if (colliderPool == null) colliderPool = GetComponentInChildren<BeamColliderPool>();

            int worldLayer = LayerMask.NameToLayer("World");
            int opticLayer = LayerMask.NameToLayer("Optic");
            int mask = 0;
            if (worldLayer >= 0) mask |= (1 << worldLayer);
            if (opticLayer >= 0) mask |= (1 << opticLayer);
            if (mask == 0) mask = ~0;

            _rayFilter = ContactFilter2D.noFilter;
            _rayFilter.useTriggers = false;
            _rayFilter.SetLayerMask(mask);

            _raycastDelegate = RaycastPhysics;
        }

        public void RegisterLevelRoot(Transform levelRoot)
        {
            if (meshRenderer == null) meshRenderer = GetComponentInChildren<BeamMeshRenderer>(true);
            if (colliderPool == null) colliderPool = GetComponentInChildren<BeamColliderPool>(true);
            ClearRegistrations();
            if (levelRoot == null) return;

            levelRoot.GetComponentsInChildren(true, _lamps);
            levelRoot.GetComponentsInChildren(true, _sensors);
            levelRoot.GetComponentsInChildren(true, _clouds);
            levelRoot.GetComponentsInChildren(true, _rotatables);

            for (int i = 0; i < _rotatables.Count; i++)
            {
                _rotatables[i].Bind(this);
            }

            List<MonoBehaviour> tempMonos = new List<MonoBehaviour>(64);
            levelRoot.GetComponentsInChildren(true, tempMonos);
            for (int i = 0; i < tempMonos.Count; i++)
            {
                if (tempMonos[i] is IOptic optic)
                {
                    Collider2D col = tempMonos[i].GetComponent<Collider2D>();
                    if (col != null)
                    {
                        _opticLookup[col.GetInstanceID()] = optic;
                    }
                    _opticLookup[optic.OpticId] = optic;
                }
            }

            ForceRetraceNow();
        }

        public void ClearRegistrations()
        {
            _lamps.Clear();
            _sensors.Clear();
            _clouds.Clear();
            _rotatables.Clear();
            _opticLookup.Clear();
            _prevHitOpticIds.Clear();
            _currHitOpticIds.Clear();
            _prevLitSensorIds.Clear();
            _currLitSensorIds.Clear();
            _hasGhostHint = false;
            if (colliderPool != null) colliderPool.ClearAll();
            if (meshRenderer != null) meshRenderer.Rebuild(null, 0, useGoldSkin, false, Vector2.zero, Vector2.right, 0f);
        }

        public void MarkDirty()
        {
            _isDirty = true;
        }

        public void ShowGhostHint(Vector2 origin, Vector2 direction, float duration = 5f)
        {
            _hasGhostHint = true;
            _ghostStart = origin;
            _ghostDir = direction.normalized;
            _ghostLength = 8f;
            _ghostTimer = duration;
            RebuildVisualsOnly();
        }

        public void ClearGhostHint()
        {
            if (!_hasGhostHint) return;
            _hasGhostHint = false;
            _ghostTimer = 0f;
            RebuildVisualsOnly();
        }

        public void ResetClouds()
        {
            for (int i = 0; i < _clouds.Count; i++)
            {
                _clouds[i].ResetPosition();
            }
            ForceRetraceNow();
        }

        public void ForceRetraceNow()
        {
            Physics2D.SyncTransforms();
            RetraceInternal();
            _isDirty = false;
            _skipNextTraceFrame = false;
        }

        private void FixedUpdate()
        {
            if (_hasGhostHint)
            {
                _ghostTimer -= Time.fixedDeltaTime;
                if (_ghostTimer <= 0f)
                {
                    _hasGhostHint = false;
                    RebuildVisualsOnly();
                }
            }

            if (_clouds.Count > 0)
            {
                bool moved = false;
                for (int i = 0; i < _clouds.Count; i++)
                {
                    if (_clouds[i] == null) continue;
                    if (_clouds[i].Step(Time.fixedDeltaTime))
                    {
                        moved = true;
                    }
                }

                if (moved)
                {
                    _cloudTimer += Time.fixedDeltaTime;
                    if (_cloudTimer >= CloudRetraceInterval)
                    {
                        _cloudTimer = 0f;
                        _isDirty = true;
                    }
                }
            }

            if (!_isDirty)
            {
                return;
            }

            // Skip tracing on every other frame when continuously rotating, unless a door/sensor triggers immediate update.
            if (_skipNextTraceFrame)
            {
                _skipNextTraceFrame = false;
                return;
            }

            Physics2D.SyncTransforms();
            RetraceInternal();
            _isDirty = false;
            _skipNextTraceFrame = true;
        }

        private void RetraceInternal()
        {
            int lampCount = Mathf.Min(_lamps.Count, MaxLamps);
            for (int i = 0; i < lampCount; i++)
            {
                _lampInfos[i] = _lamps[i].GetEmitInfo();
                _lamps[i].SetGlowTint(BeamColorPalette.ToUnityColor(_lamps[i].Color, useGoldSkin));
            }

            bool prevQueriesStartInColliders = Physics2D.queriesStartInColliders;
            Physics2D.queriesStartInColliders = false;
            _tracer.TraceAll(_lampInfos, lampCount, _raycastDelegate);
            Physics2D.queriesStartInColliders = prevQueriesStartInColliders;

            ProcessHitEventsAndSensors();

            if (meshRenderer != null)
            {
                meshRenderer.Rebuild(
                    _tracer.Segments,
                    _tracer.SegmentCount,
                    useGoldSkin,
                    _hasGhostHint,
                    _ghostStart,
                    _ghostDir,
                    _ghostLength);
            }

            if (colliderPool != null)
            {
                colliderPool.SyncSegments(_tracer.Segments, _tracer.SegmentCount);
            }

            Physics2D.SyncTransforms();
        }

        private void RebuildVisualsOnly()
        {
            if (meshRenderer != null)
            {
                meshRenderer.Rebuild(
                    _tracer.Segments,
                    _tracer.SegmentCount,
                    useGoldSkin,
                    _hasGhostHint,
                    _ghostStart,
                    _ghostDir,
                    _ghostLength);
            }
        }

        private void ProcessHitEventsAndSensors()
        {
            _currHitOpticIds.Clear();
            _currLitSensorIds.Clear();

            OpticHitEvent[] events = _tracer.HitEvents;
            int count = _tracer.HitEventCount;

            for (int i = 0; i < count; i++)
            {
                OpticHitEvent ev = events[i];
                _currHitOpticIds.Add(ev.OpticId);
                bool isNew = !_prevHitOpticIds.Contains(ev.OpticId);

                if (_opticLookup.TryGetValue(ev.OpticId, out IOptic optic))
                {
                    optic.OnBeamHit(ev.Color, isNew);
                    if (isNew && optic.Kind != OpticKind.CrystalSensor)
                    {
                        OpticNewlyLit?.Invoke(optic.Kind, ev.Color, ev.Point);
                    }
                }

                if (ev.IsSensorActivated)
                {
                    _currLitSensorIds.Add(ev.OpticId);
                }
            }

            bool doorChanged = false;
            for (int i = 0; i < _sensors.Count; i++)
            {
                CrystalSensor sensor = _sensors[i];
                bool shouldBeLit = _currLitSensorIds.Contains(sensor.OpticId);
                if (sensor.IsLit != shouldBeLit)
                {
                    sensor.SetLit(shouldBeLit);
                    SensorStateChanged?.Invoke(sensor, shouldBeLit);
                    doorChanged = true;
                }
            }

            _prevHitOpticIds.Clear();
            foreach (int id in _currHitOpticIds) _prevHitOpticIds.Add(id);

            _prevLitSensorIds.Clear();
            foreach (int id in _currLitSensorIds) _prevLitSensorIds.Add(id);

            if (doorChanged)
            {
                // Door opened or closed; retrace immediately once so beams propagate/stop on the same tick.
                Physics2D.SyncTransforms();
                int lampCount = Mathf.Min(_lamps.Count, MaxLamps);
                bool prevQ = Physics2D.queriesStartInColliders;
                Physics2D.queriesStartInColliders = false;
                _tracer.TraceAll(_lampInfos, lampCount, _raycastDelegate);
                Physics2D.queriesStartInColliders = prevQ;
            }
        }

        private BeamRaycastResult RaycastPhysics(Vector2 origin, Vector2 direction, float maxDistance, int ignoreOpticId)
        {
            int hitCount = Physics2D.Raycast(origin, direction, _rayFilter, _raycastHits, maxDistance);
            for (int i = 0; i < hitCount; i++)
            {
                RaycastHit2D hit = _raycastHits[i];
                if (hit.collider == null) continue;

                int colId = hit.collider.GetInstanceID();
                if (_opticLookup.TryGetValue(colId, out IOptic optic))
                {
                    if (optic.OpticId == ignoreOpticId)
                    {
                        continue;
                    }

                    return new BeamRaycastResult
                    {
                        Hit = true,
                        Distance = hit.distance,
                        Point = hit.point,
                        Normal = hit.normal,
                        OpticId = optic.OpticId,
                        Kind = optic.Kind,
                        OpticColor = optic.OpticColor,
                        MirrorReflectiveDir = optic.MirrorReflectiveDir,
                        HasExitAnchor = optic.HasExitAnchor,
                        ExitAnchor = optic.ExitAnchor
                    };
                }

                return new BeamRaycastResult
                {
                    Hit = true,
                    Distance = hit.distance,
                    Point = hit.point,
                    Normal = hit.normal,
                    OpticId = colId,
                    Kind = OpticKind.Opaque,
                    OpticColor = BeamColor.White
                };
            }

            return default;
        }
    }
}
