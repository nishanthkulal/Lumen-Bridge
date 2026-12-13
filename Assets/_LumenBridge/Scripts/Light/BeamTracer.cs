using System;
using UnityEngine;

namespace LumenBridge.Light
{
    public struct LampEmitInfo
    {
        public int SourceId;
        public Vector2 Origin;
        public Vector2 Direction;
        public BeamColor Color;
    }

    public struct BeamRaycastResult
    {
        public bool Hit;
        public float Distance;
        public Vector2 Point;
        public Vector2 Normal;
        public int OpticId;
        public OpticKind Kind;
        public BeamColor OpticColor;
        public Vector2 MirrorReflectiveDir;
        public bool HasExitAnchor;
        public Vector2 ExitAnchor;
    }

    public struct BeamSegment
    {
        public Vector2 Start;
        public Vector2 End;
        public BeamColor Color;
        public int BounceDepth;
    }

    public struct OpticHitEvent
    {
        public int OpticId;
        public BeamColor Color;
        public Vector2 Point;
        public bool IsSensorActivated;
    }

    public delegate BeamRaycastResult BeamRaycastDelegate(Vector2 origin, Vector2 direction, float maxDistance, int ignoreOpticId);

    /// <summary>
    /// Pure C# ray tracer using pre-allocated buffers for 0-byte GC per trace.
    /// Enforces max beam travel length (20 units) and max bounce count (6).
    /// </summary>
    public sealed class BeamTracer
    {
        public const float MaxBeamLength = 20f;
        public const int MaxBounces = 6;
        public const int MaxSegmentsCapacity = 128;
        public const int MaxRayQueueCapacity = 128;
        public const int MaxHitEventsCapacity = 64;
        private const float MinStepDistance = 0.02f;

        private struct PendingRay
        {
            public Vector2 Origin;
            public Vector2 Direction;
            public BeamColor Color;
            public float RemainingLength;
            public int BouncesUsed;
            public int IgnoreOpticId;
        }

        private readonly PendingRay[] _rayQueue = new PendingRay[MaxRayQueueCapacity];
        private readonly BeamSegment[] _segments = new BeamSegment[MaxSegmentsCapacity];
        private readonly OpticHitEvent[] _hitEvents = new OpticHitEvent[MaxHitEventsCapacity];

        public int SegmentCount { get; private set; }
        public int HitEventCount { get; private set; }

        public BeamSegment[] Segments => _segments;
        public OpticHitEvent[] HitEvents => _hitEvents;

        public void TraceAll(LampEmitInfo[] lamps, int lampCount, BeamRaycastDelegate raycastFunc)
        {
            SegmentCount = 0;
            HitEventCount = 0;
            if (lamps == null || lampCount <= 0 || raycastFunc == null)
            {
                return;
            }

            int queueHead = 0;
            int queueTail = 0;

            for (int i = 0; i < lampCount && queueTail < MaxRayQueueCapacity; i++)
            {
                Vector2 dir = lamps[i].Direction;
                if (dir.sqrMagnitude < 1e-6f) continue;

                _rayQueue[queueTail++] = new PendingRay
                {
                    Origin = lamps[i].Origin,
                    Direction = dir.normalized,
                    Color = lamps[i].Color,
                    RemainingLength = MaxBeamLength,
                    BouncesUsed = 0,
                    IgnoreOpticId = lamps[i].SourceId
                };
            }

            int safetyIterations = 0;
            const int maxIterations = 256;

            while (queueHead < queueTail && safetyIterations < maxIterations)
            {
                safetyIterations++;
                PendingRay ray = _rayQueue[queueHead++];
                if (ray.RemainingLength <= MinStepDistance)
                {
                    continue;
                }

                BeamRaycastResult hit = raycastFunc(ray.Origin, ray.Direction, ray.RemainingLength, ray.IgnoreOpticId);
                if (!hit.Hit)
                {
                    Vector2 endPt = ray.Origin + ray.Direction * ray.RemainingLength;
                    AddSegment(ray.Origin, endPt, ray.Color, ray.BouncesUsed);
                    continue;
                }

                float traveled = Mathf.Clamp(hit.Distance, 0f, ray.RemainingLength);
                Vector2 segEnd = hit.HasExitAnchor && hit.Kind == OpticKind.Prism
                    ? hit.ExitAnchor
                    : hit.Point;

                if ((segEnd - ray.Origin).sqrMagnitude > 1e-6f)
                {
                    AddSegment(ray.Origin, segEnd, ray.Color, ray.BouncesUsed);
                }

                OpticEvalResult eval = BeamRules.Evaluate(
                    hit.Kind,
                    hit.OpticColor,
                    ray.Color,
                    ray.Direction,
                    hit.Normal,
                    hit.MirrorReflectiveDir);

                if (hit.OpticId != 0 && hit.Kind != OpticKind.Opaque)
                {
                    AddHitEvent(hit.OpticId, ray.Color, hit.Point, eval.Action == BeamAction.SensorMatch);
                }

                float nextRemaining = ray.RemainingLength - traveled;
                if (nextRemaining <= MinStepDistance)
                {
                    continue;
                }

                switch (eval.Action)
                {
                    case BeamAction.Stop:
                    case BeamAction.SensorMatch:
                        break;

                    case BeamAction.Reflect:
                        if (ray.BouncesUsed < MaxBounces && queueTail < MaxRayQueueCapacity)
                        {
                            _rayQueue[queueTail++] = new PendingRay
                            {
                                Origin = hit.Point + eval.ReflectedDir * 0.01f,
                                Direction = eval.ReflectedDir,
                                Color = eval.OutColor,
                                RemainingLength = nextRemaining,
                                BouncesUsed = ray.BouncesUsed + 1,
                                IgnoreOpticId = hit.OpticId
                            };
                        }
                        break;

                    case BeamAction.PassThrough:
                        if (queueTail < MaxRayQueueCapacity)
                        {
                            Vector2 passOrigin = hit.HasExitAnchor
                                ? hit.ExitAnchor
                                : hit.Point + ray.Direction * 0.02f;

                            _rayQueue[queueTail++] = new PendingRay
                            {
                                Origin = passOrigin,
                                Direction = ray.Direction,
                                Color = eval.OutColor,
                                RemainingLength = nextRemaining,
                                BouncesUsed = ray.BouncesUsed,
                                IgnoreOpticId = hit.OpticId
                            };
                        }
                        break;

                    case BeamAction.SplitPrism:
                        if (ray.BouncesUsed < MaxBounces)
                        {
                            Vector2 splitOrigin = hit.HasExitAnchor ? hit.ExitAnchor : hit.Point;
                            EnqueueSplitRay(ref queueTail, splitOrigin, BeamRules.RotateVector(ray.Direction, BeamRules.PrismUpperAngleDeg), BeamColor.Ember, nextRemaining, ray.BouncesUsed + 1, hit.OpticId);
                            EnqueueSplitRay(ref queueTail, splitOrigin, BeamRules.RotateVector(ray.Direction, BeamRules.PrismMiddleAngleDeg), BeamColor.Leaf, nextRemaining, ray.BouncesUsed + 1, hit.OpticId);
                            EnqueueSplitRay(ref queueTail, splitOrigin, BeamRules.RotateVector(ray.Direction, BeamRules.PrismLowerAngleDeg), BeamColor.Sky, nextRemaining, ray.BouncesUsed + 1, hit.OpticId);
                        }
                        break;
                }
            }
        }

        private void EnqueueSplitRay(ref int queueTail, Vector2 origin, Vector2 dir, BeamColor color, float remaining, int bounces, int ignoreOpticId)
        {
            if (queueTail >= MaxRayQueueCapacity) return;
            _rayQueue[queueTail++] = new PendingRay
            {
                Origin = origin,
                Direction = dir,
                Color = color,
                RemainingLength = remaining,
                BouncesUsed = bounces,
                IgnoreOpticId = ignoreOpticId
            };
        }

        private void AddSegment(Vector2 start, Vector2 end, BeamColor color, int bounceDepth)
        {
            if (SegmentCount >= MaxSegmentsCapacity) return;
            _segments[SegmentCount++] = new BeamSegment
            {
                Start = start,
                End = end,
                Color = color,
                BounceDepth = bounceDepth
            };
        }

        private void AddHitEvent(int opticId, BeamColor color, Vector2 point, bool sensorActivated)
        {
            if (HitEventCount >= MaxHitEventsCapacity) return;
            _hitEvents[HitEventCount++] = new OpticHitEvent
            {
                OpticId = opticId,
                Color = color,
                Point = point,
                IsSensorActivated = sensorActivated
            };
        }
    }
}
