using UnityEngine;
using UnityEngine.Pool;

namespace Portfolio.Core.Pooling
{
    /// <summary>
    /// Simple pooled visual effect sprite/particle instance that auto-returns to its ObjectPool.
    /// </summary>
    public sealed class PooledEffect : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer spriteRenderer;

        private ObjectPool<PooledEffect> _pool;
        private float _elapsed;
        private float _duration;
        private Vector3 _velocity;
        private Color _startColor;
        private Vector3 _startScale;
        private Vector3 _endScale;
        private bool _active;

        public SpriteRenderer SpriteRenderer => spriteRenderer;

        private void Awake()
        {
            if (spriteRenderer == null)
            {
                spriteRenderer = GetComponent<SpriteRenderer>();
            }
        }

        internal void AssignPool(ObjectPool<PooledEffect> pool)
        {
            _pool = pool;
        }

        public void Play(Vector3 position, Color color, float duration, Vector3 velocity, Vector3 startScale, Vector3 endScale, Sprite overrideSprite = null)
        {
            transform.position = position;
            transform.localScale = startScale;
            _startScale = startScale;
            _endScale = endScale;
            _velocity = velocity;
            _duration = Mathf.Max(0.05f, duration);
            _elapsed = 0f;
            _startColor = color;
            if (spriteRenderer != null)
            {
                if (overrideSprite != null)
                {
                    spriteRenderer.sprite = overrideSprite;
                }
                spriteRenderer.color = color;
            }
            _active = true;
        }

        private void Update()
        {
            if (!_active) return;

            _elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(_elapsed / _duration);
            transform.position += _velocity * Time.deltaTime;
            transform.localScale = Vector3.LerpUnclamped(_startScale, _endScale, t);

            if (spriteRenderer != null)
            {
                Color c = _startColor;
                c.a = _startColor.a * (1f - t);
                spriteRenderer.color = c;
            }

            if (t >= 1f)
            {
                _active = false;
                if (_pool != null)
                {
                    _pool.Release(this);
                }
                else
                {
                    gameObject.SetActive(false);
                }
            }
        }
    }
}
