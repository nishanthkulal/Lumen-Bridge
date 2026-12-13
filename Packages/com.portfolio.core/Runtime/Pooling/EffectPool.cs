using UnityEngine;
using UnityEngine.Pool;

namespace Portfolio.Core.Pooling
{
    /// <summary>
    /// ObjectPool wrapper for lightweight pooled VFX sprites/sparkles/ripples.
    /// </summary>
    public sealed class EffectPool : MonoBehaviour
    {
        [SerializeField] private PooledEffect prefab;
        [SerializeField] private int defaultCapacity = 24;
        [SerializeField] private int maxSize = 64;

        private ObjectPool<PooledEffect> _pool;

        public void Initialize(PooledEffect template, int capacity = 24, int max = 64)
        {
            prefab = template;
            defaultCapacity = capacity;
            maxSize = max;
            EnsurePool();
        }

        private void Awake()
        {
            if (prefab != null)
            {
                EnsurePool();
            }
        }

        private void EnsurePool()
        {
            if (_pool != null || prefab == null) return;

            _pool = new ObjectPool<PooledEffect>(
                createFunc: () =>
                {
                    PooledEffect fx = Instantiate(prefab, transform);
                    fx.AssignPool(_pool);
                    return fx;
                },
                actionOnGet: fx => fx.gameObject.SetActive(true),
                actionOnRelease: fx => fx.gameObject.SetActive(false),
                actionOnDestroy: fx => { if (fx != null) Destroy(fx.gameObject); },
                collectionCheck: false,
                defaultCapacity: defaultCapacity,
                maxSize: maxSize
            );
        }

        public PooledEffect Spawn(Vector3 position, Color color, float duration, Vector3 velocity, Vector3 startScale, Vector3 endScale, Sprite overrideSprite = null)
        {
            EnsurePool();
            if (_pool == null) return null;

            PooledEffect fx = _pool.Get();
            fx.Play(position, color, duration, velocity, startScale, endScale, overrideSprite);
            return fx;
        }
    }
}
