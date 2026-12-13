using UnityEngine;

namespace LumenBridge.Light
{
    public enum OpticKind
    {
        Opaque = 0,
        Mirror = 1,
        Prism = 2,
        ColourFilter = 3,
        ColourGlass = 4,
        CrystalSensor = 5
    }

    public enum BeamAction
    {
        Stop = 0,
        Reflect = 1,
        PassThrough = 2,
        SplitPrism = 3,
        SensorMatch = 4
    }

    public struct OpticEvalResult
    {
        public BeamAction Action;
        public BeamColor OutColor;
        public Vector2 ReflectedDir;
    }

    /// <summary>
    /// Pure C# representation of the GDD Light rules table.
    /// Shared by both runtime raytracing and EditMode unit tests so visuals and colliders always agree.
    /// </summary>
    public static class BeamRules
    {
        public const float PrismUpperAngleDeg = 20f;
        public const float PrismMiddleAngleDeg = 0f;
        public const float PrismLowerAngleDeg = -20f;

        /// <summary>
        /// Evaluates what happens when a beam of <paramref name="incomingColor"/> traveling in
        /// <paramref name="incomingDir"/> hits an optic with the given properties.
        /// </summary>
        /// <param name="kind">Optic type.</param>
        /// <param name="opticColor">Filter, glass, or sensor target colour.</param>
        /// <param name="incomingColor">Incoming beam colour.</param>
        /// <param name="incomingDir">Normalized incoming ray direction.</param>
        /// <param name="surfaceNormal">Outward hit surface normal.</param>
        /// <param name="mirrorReflectiveDir">Facing normal of a Mirror's reflective front side.</param>
        public static OpticEvalResult Evaluate(
            OpticKind kind,
            BeamColor opticColor,
            BeamColor incomingColor,
            Vector2 incomingDir,
            Vector2 surfaceNormal,
            Vector2 mirrorReflectiveDir)
        {
            OpticEvalResult result = new OpticEvalResult
            {
                Action = BeamAction.Stop,
                OutColor = incomingColor,
                ReflectedDir = Vector2.zero
            };

            switch (kind)
            {
                case OpticKind.Opaque:
                    result.Action = BeamAction.Stop;
                    break;

                case OpticKind.Mirror:
                {
                    // One-sided reflective: hits the front only when incomingDir opposes mirrorReflectiveDir
                    // and the hit surface normal aligns with the mirror's reflective side.
                    float facingDot = Vector2.Dot(incomingDir, mirrorReflectiveDir);
                    float hitSideDot = Vector2.Dot(surfaceNormal, mirrorReflectiveDir);
                    if (facingDot < -0.001f && hitSideDot > 0.1f)
                    {
                        result.Action = BeamAction.Reflect;
                        result.OutColor = incomingColor;
                        result.ReflectedDir = Vector2.Reflect(incomingDir, mirrorReflectiveDir).normalized;
                    }
                    else
                    {
                        result.Action = BeamAction.Stop;
                    }
                    break;
                }

                case OpticKind.Prism:
                    if (incomingColor == BeamColor.White)
                    {
                        result.Action = BeamAction.SplitPrism;
                        result.OutColor = BeamColor.White;
                    }
                    else
                    {
                        result.Action = BeamAction.PassThrough;
                        result.OutColor = incomingColor;
                    }
                    break;

                case OpticKind.ColourFilter:
                    if (incomingColor == BeamColor.White)
                    {
                        result.Action = BeamAction.PassThrough;
                        result.OutColor = opticColor;
                    }
                    else if (incomingColor == opticColor)
                    {
                        result.Action = BeamAction.PassThrough;
                        result.OutColor = incomingColor;
                    }
                    else
                    {
                        result.Action = BeamAction.Stop;
                    }
                    break;

                case OpticKind.ColourGlass:
                    if (incomingColor != BeamColor.White && incomingColor == opticColor)
                    {
                        result.Action = BeamAction.PassThrough;
                        result.OutColor = incomingColor;
                    }
                    else
                    {
                        result.Action = BeamAction.Stop;
                    }
                    break;

                case OpticKind.CrystalSensor:
                    if (incomingColor != BeamColor.White && incomingColor == opticColor)
                    {
                        result.Action = BeamAction.SensorMatch;
                        result.OutColor = incomingColor;
                    }
                    else
                    {
                        result.Action = BeamAction.Stop;
                    }
                    break;
            }

            return result;
        }

        public static Vector2 RotateVector(Vector2 v, float degrees)
        {
            float rad = degrees * Mathf.Deg2Rad;
            float cos = Mathf.Cos(rad);
            float sin = Mathf.Sin(rad);
            return new Vector2(v.x * cos - v.y * sin, v.x * sin + v.y * cos).normalized;
        }
    }
}
