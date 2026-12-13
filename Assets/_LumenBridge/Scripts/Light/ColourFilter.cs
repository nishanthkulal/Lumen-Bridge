using System;
using UnityEngine;

namespace LumenBridge.Light
{
    public sealed class ColourFilter : MonoBehaviour, IOptic
    {
        [SerializeField] private BeamColor filterColor = BeamColor.Ember;
        [SerializeField] private SpriteRenderer tintRenderer;
        [SerializeField] private SpriteRenderer shapeIconRenderer;

        public event Action<OpticKind, BeamColor, Vector2> HitFeedback;

        private int _opticId;

        public int OpticId => _opticId != 0 ? _opticId : (_opticId = GetInstanceID());
        public OpticKind Kind => OpticKind.ColourFilter;
        public BeamColor OpticColor => filterColor;
        public Vector2 MirrorReflectiveDir => Vector2.zero;
        public bool HasExitAnchor => false;
        public Vector2 ExitAnchor => transform.position;

        private void Awake()
        {
            _opticId = GetInstanceID();
            ApplyVisualTint();
        }

        public void Configure(BeamColor color, SpriteRenderer glassRenderer, SpriteRenderer shapeRenderer, Sprite shapeSprite)
        {
            filterColor = color;
            tintRenderer = glassRenderer;
            shapeIconRenderer = shapeRenderer;
            if (shapeIconRenderer != null && shapeSprite != null)
            {
                shapeIconRenderer.sprite = shapeSprite;
            }
            ApplyVisualTint();
        }

        public void ApplyVisualTint()
        {
            Color c = BeamColorPalette.ToUnityColor(filterColor);
            if (tintRenderer != null)
            {
                tintRenderer.color = c;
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
                HitFeedback?.Invoke(Kind, filterColor, transform.position);
            }
        }
    }
}
