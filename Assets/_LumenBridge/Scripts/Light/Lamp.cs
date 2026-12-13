using UnityEngine;

namespace LumenBridge.Light
{
    /// <summary>
    /// Passive light emitter. Emits a single white beam from headTransform along +X local.
    /// </summary>
    public sealed class Lamp : MonoBehaviour
    {
        [SerializeField] private Transform headTransform;
        [SerializeField] private float emitOffset = 0.42f;
        [SerializeField] private BeamColor beamColor = BeamColor.White;
        [SerializeField] private SpriteRenderer glowRenderer;

        private int _opticId;

        public int OpticId => _opticId != 0 ? _opticId : (_opticId = GetInstanceID());
        public Transform HeadTransform => headTransform != null ? headTransform : transform;
        public BeamColor Color => beamColor;

        private void Awake()
        {
            _opticId = GetInstanceID();
            if (headTransform == null)
            {
                headTransform = transform;
            }
        }

        public void Configure(Transform head, float offset = 0.42f, SpriteRenderer glow = null)
        {
            headTransform = head;
            emitOffset = offset;
            glowRenderer = glow;
        }

        public LampEmitInfo GetEmitInfo()
        {
            Transform h = HeadTransform;
            Vector2 dir = h.right.normalized;
            Vector2 origin = (Vector2)h.position + dir * emitOffset;
            return new LampEmitInfo
            {
                SourceId = OpticId,
                Origin = origin,
                Direction = dir,
                Color = beamColor
            };
        }

        public void SetGlowTint(Color tint)
        {
            if (glowRenderer != null)
            {
                glowRenderer.color = tint;
            }
        }
    }
}
