using UnityEngine;

namespace LumenBridge.Sleepwalker
{
    [CreateAssetMenu(menuName = "LumenBridge/Sleepwalker Tuning", fileName = "SleepwalkerTuning")]
    public sealed class SleepwalkerTuning : ScriptableObject
    {
        [Header("Movement")]
        public float walkSpeed = 1.2f;
        public float gravity = 18f;
        public float maxFallSpeed = 10f;

        [Header("Terrain & Beams")]
        public float maxWalkableSlopeDeg = 40f;
        public float stepHeight = 0.2f;
        public float groundSnapDistance = 0.15f;

        [Header("Collider & Timings")]
        public float colliderWidth = 0.5f;
        public float colliderHeight = 1.0f;
        public float turnDuration = 0.3f;
        public float hardLandDistanceThreshold = 3.0f;
        public float hardLandPauseDuration = 0.5f;
    }
}
