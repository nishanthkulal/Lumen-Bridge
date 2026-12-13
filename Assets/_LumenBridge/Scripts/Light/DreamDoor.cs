using System;
using UnityEngine;

namespace LumenBridge.Light
{
    public sealed class DreamDoor : MonoBehaviour, IOptic
    {
        [SerializeField] private Collider2D blockerCollider;
        [SerializeField] private SpriteRenderer doorRenderer;
        [SerializeField] private SpriteRenderer glowRenderer;

        public event Action<DreamDoor, bool> DoorStateChanged;

        private int _opticId;
        private bool _isOpen;

        public int OpticId => _opticId != 0 ? _opticId : (_opticId = GetInstanceID());
        public OpticKind Kind => OpticKind.Opaque;
        public BeamColor OpticColor => BeamColor.White;
        public Vector2 MirrorReflectiveDir => Vector2.zero;
        public bool HasExitAnchor => false;
        public Vector2 ExitAnchor => transform.position;
        public bool IsOpen => _isOpen;

        private void Awake()
        {
            _opticId = GetInstanceID();
            if (blockerCollider == null) blockerCollider = GetComponent<Collider2D>();
            if (doorRenderer == null) doorRenderer = GetComponent<SpriteRenderer>();
            SetOpen(false);
        }

        public void Configure(Collider2D col, SpriteRenderer sr, SpriteRenderer glow)
        {
            blockerCollider = col;
            doorRenderer = sr;
            glowRenderer = glow;
            SetOpen(false);
        }

        public void SetOpen(bool open)
        {
            if (_isOpen == open && blockerCollider != null && blockerCollider.enabled == !open)
            {
                return;
            }
            _isOpen = open;
            if (blockerCollider != null)
            {
                blockerCollider.enabled = !open;
            }
            if (doorRenderer != null)
            {
                Color c = doorRenderer.color;
                c.a = open ? 0.2f : 1f;
                doorRenderer.color = c;
            }
            if (glowRenderer != null)
            {
                glowRenderer.enabled = open;
            }
            DoorStateChanged?.Invoke(this, open);
        }

        public void OnBeamHit(BeamColor incomingColor, bool isNewHit) { }
    }
}
