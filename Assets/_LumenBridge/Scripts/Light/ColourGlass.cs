using System;
using UnityEngine;

namespace LumenBridge.Light
{
    public sealed class ColourGlass : MonoBehaviour, IOptic
    {
        [SerializeField] private BeamColor glassColor = BeamColor.Ember;
        [SerializeField] private SpriteRenderer glassRenderer;
        [SerializeField] private SpriteRenderer shapeIconRenderer;

        public event Action<OpticKind, BeamColor, Vector2> HitFeedback;

        private int _opticId;

        public int OpticId => _opticId != 0 ? _opticId : (_opticId = GetInstanceID());
        public OpticKind Kind => OpticKind.ColourGlass;
        public BeamColor OpticColor => glassColor;
        public Vector2 MirrorReflectiveDir => Vector2.zero;
        public bool HasExitAnchor => false;
        public Vector2 ExitAnchor => transform.position;

        private void Awake()
        {
            _opticId = GetInstanceID();
            ApplyVisualTint();
        }

        public void Configure(BeamColor color, SpriteRenderer glass, SpriteRenderer shapeRenderer, Sprite shapeSprite)
        {
            glassColor = color;
            glassRenderer = glass;
            shapeIconRenderer = shapeRenderer;
            if (shapeIconRenderer != null && shapeSprite != null)
            {
                shapeIconRenderer.sprite = shapeSprite;
            }
            ApplyVisualTint();
        }

        public void ApplyVisualTint()
        {
            Color c = BeamColorPalette.ToUnityColor(glassColor);
            if (glassRenderer != null)
            {
                glassRenderer.color = new Color(c.r, c.g, c.b, 0.85f);
            }
            if (shapeIconRenderer != null)
            {
                shapeIconRenderer.color = c;
            }
        }

        public void OnBeamHit(BeamColor incomingColor, bool isNewHit)
        {
            if (isNewHit)
            {
                HitFeedback?.Invoke(Kind, incomingColor == glassColor ? glassColor : incomingColor, transform.position);
            }
        }
    }
}
