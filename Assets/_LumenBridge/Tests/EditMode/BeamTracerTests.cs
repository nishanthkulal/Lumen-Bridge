using System;
using LumenBridge.Light;
using NUnit.Framework;
using UnityEngine;

namespace LumenBridge.Tests.EditMode
{
    public sealed class BeamTracerTests
    {
        [Test]
        public void MaxLengthCap_Is20Units()
        {
            var tracer = new BeamTracer();
            var lamps = new[]
            {
                new LampEmitInfo { SourceId = 1, Origin = Vector2.zero, Direction = Vector2.right, Color = BeamColor.White }
            };

            tracer.TraceAll(lamps, 1, (origin, dir, maxDist, ignoreId) => default);
            Assert.AreEqual(1, tracer.SegmentCount);
            Assert.AreEqual(20f, Vector2.Distance(tracer.Segments[0].Start, tracer.Segments[0].End), 0.001f);
        }

        [Test]
        public void PrismSplit_EmitsEmberPlus20_Leaf0_SkyMinus20()
        {
            var tracer = new BeamTracer();
            var lamps = new[]
            {
                new LampEmitInfo { SourceId = 1, Origin = Vector2.zero, Direction = Vector2.right, Color = BeamColor.White }
            };

            tracer.TraceAll(lamps, 1, (origin, dir, maxDist, ignoreId) =>
            {
                if (ignoreId == 1 && origin.x < 2f)
                {
                    return new BeamRaycastResult
                    {
                        Hit = true,
                        Distance = 2f,
                        Point = new Vector2(2f, 0f),
                        Normal = Vector2.left,
                        OpticId = 99,
                        Kind = OpticKind.Prism,
                        HasExitAnchor = true,
                        ExitAnchor = new Vector2(2f, 0f)
                    };
                }
                return default;
            });

            Assert.AreEqual(4, tracer.SegmentCount);
            Assert.AreEqual(BeamColor.White, tracer.Segments[0].Color);
            Assert.AreEqual(BeamColor.Ember, tracer.Segments[1].Color);
            Assert.AreEqual(BeamColor.Leaf, tracer.Segments[2].Color);
            Assert.AreEqual(BeamColor.Sky, tracer.Segments[3].Color);

            Vector2 emberDir = (tracer.Segments[1].End - tracer.Segments[1].Start).normalized;
            Vector2 leafDir = (tracer.Segments[2].End - tracer.Segments[2].Start).normalized;
            Vector2 skyDir = (tracer.Segments[3].End - tracer.Segments[3].Start).normalized;

            Assert.AreEqual(20f, Vector2.SignedAngle(Vector2.right, emberDir), 0.1f);
            Assert.AreEqual(0f, Vector2.SignedAngle(Vector2.right, leafDir), 0.1f);
            Assert.AreEqual(-20f, Vector2.SignedAngle(Vector2.right, skyDir), 0.1f);
        }

        [Test]
        public void InfiniteMirrorLoop_TerminatesAt6Bounces()
        {
            var tracer = new BeamTracer();
            var lamps = new[]
            {
                new LampEmitInfo { SourceId = 1, Origin = Vector2.zero, Direction = Vector2.right, Color = BeamColor.White }
            };

            tracer.TraceAll(lamps, 1, (origin, dir, maxDist, ignoreId) =>
            {
                if (dir.x > 0f && ignoreId != 10)
                {
                    return new BeamRaycastResult
                    {
                        Hit = true,
                        Distance = 1f,
                        Point = new Vector2(1f, 0f),
                        Normal = Vector2.left,
                        OpticId = 10,
                        Kind = OpticKind.Mirror,
                        MirrorReflectiveDir = Vector2.left
                    };
                }
                if (dir.x < 0f && ignoreId != 20)
                {
                    return new BeamRaycastResult
                    {
                        Hit = true,
                        Distance = 1f,
                        Point = new Vector2(-1f, 0f),
                        Normal = Vector2.right,
                        OpticId = 20,
                        Kind = OpticKind.Mirror,
                        MirrorReflectiveDir = Vector2.right
                    };
                }
                return default;
            });

            // 1 initial segment + 6 bounce segments = 7 segments total
            Assert.AreEqual(7, tracer.SegmentCount);
        }

        [Test]
        public void TraceAll_AllocatesZeroBytesAfterWarmup()
        {
            var tracer = new BeamTracer();
            var lamps = new[]
            {
                new LampEmitInfo { SourceId = 1, Origin = Vector2.zero, Direction = Vector2.right, Color = BeamColor.White }
            };
            BeamRaycastDelegate fn = (origin, dir, maxDist, ignoreId) => default;

            // Warm-up
            tracer.TraceAll(lamps, 1, fn);

            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 50; i++)
            {
                tracer.TraceAll(lamps, 1, fn);
            }
            long after = GC.GetAllocatedBytesForCurrentThread();

            Assert.AreEqual(0, after - before);
        }
    }
}
