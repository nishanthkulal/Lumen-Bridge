using System;
using UnityEngine;

namespace LumenBridge.Light
{
    public sealed class CrystalSensor : MonoBehaviour, IOptic
    {
        [SerializeField] private BeamColor targetColor = BeamColor.Sky;
        [SerializeField] private DreamDoor[] linkedDoors;
        [SerializeField] private SpriteRenderer crystalRenderer;
        [SerializeField] private SpriteRenderer shapeIconRenderer;
        [SerializeField] private SpriteRenderer glowRenderer;

        public event Action<CrystalSensor, bool> LitStateChanged;

        private int _opticId;
        private bool _isLit;

        public int OpticId => _opticId != 0 ? _opticId : (_opticId = GetInstanceID());
        public OpticKind Kind => OpticKind.CrystalSensor;
        public BeamColor OpticColor => targetColor;
        public Vector2 MirrorReflectiveDir => Vector2.zero;
        public bool HasExitAnchor => false;
        public Vector2 ExitAnchor => transform.position;
        public bool IsLit => _isLit;

        private void Awake()
        {
            _opticId = GetInstanceID();
            ApplyVisualState(false);
        }

        public void Configure(BeamColor color, DreamDoor[] doors, SpriteRenderer crystal, SpriteRenderer shapeRenderer, Sprite shapeSprite, SpriteRenderer glow)
        {
            targetColor = color;
            linkedDoors = doors;
            crystalRenderer = crystal;
            shapeIconRenderer = shapeRenderer;
            glowRenderer = glow;
            if (shapeIconRenderer != null && shapeSprite != null)
            {
                shapeIconRenderer.sprite = shapeSprite;
            }
            ApplyVisualState(false);
        }

        public void SetLit(bool lit)
        {
            if (_isLit == lit) return;
            _isLit = lit;
            ApplyVisualState(lit);
            if (linkedDoors != null)
            {
                for (int i = 0; i < linkedDoors.Length; i++)
                {
                    if (linkedDoors[i] != null)
                    {
                        linkedDoors[i].SetOpen(lit);
                    }
                }
            }
            LitStateChanged?.Invoke(this, lit);
        }

        private void ApplyVisualState(bool lit)
        {
            Color c = BeamColorPalette.ToUnityColor(targetColor);
            if (crystalRenderer != null)
            {
                crystalRenderer.color = lit ? c : Color.Lerp(c, new Color(0.55f, 0.58f, 0.72f, 1f), 0.45f);
            }
            if (shapeIconRenderer != null)
            {
                shapeIconRenderer.color = c;
            }
            if (glowRenderer != null)
            {
                glowRenderer.enabled = lit;
                glowRenderer.color = new Color(c.r, c.g, c.b, lit ? 0.65f : 0f);
            }
        }

        public void OnBeamHit(BeamColor incomingColor, bool isNewHit) { }
    }
}
