using LumenBridge.Sleepwalker;
using UnityEngine;

namespace LumenBridge.Level
{
    /// <summary>
    /// Collectible dream star trigger. Passive; animated by LevelSession so there is no per-star Update loop.
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public sealed class DreamStar : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer starRenderer;
        [SerializeField] private SpriteRenderer glowRenderer;

        private Vector3 _baseLocalPos;
        private bool _collected;
        private float _phaseOffset;

        public bool IsCollected => _collected;

        private void Awake()
        {
            _baseLocalPos = transform.localPosition;
            _phaseOffset = (transform.position.x + transform.position.y) * 0.6f;
            Collider2D col = GetComponent<Collider2D>();
            col.isTrigger = true;
            if (starRenderer == null) starRenderer = GetComponent<SpriteRenderer>();
        }

        public void StepVisual(float time)
        {
            if (_collected) return;
            float bob = Mathf.Sin(time * 2.1f + _phaseOffset) * 0.08f;
            transform.localPosition = _baseLocalPos + new Vector3(0f, bob, 0f);
        }

        public void ResetStar()
        {
            _collected = false;
            gameObject.SetActive(true);
            transform.localPosition = _baseLocalPos;
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (_collected) return;
            if (other.TryGetComponent(out SleepwalkerMotor motor))
            {
                if (motor.State == SleepwalkState.Idle || motor.State == SleepwalkState.Won || motor.State == SleepwalkState.WokeUp)
                {
                    return;
                }
                _collected = true;
                gameObject.SetActive(false);
                motor.NotifyStarCollected();
            }
        }
    }
}
