using LumenBridge.Sleepwalker;
using UnityEngine;

namespace LumenBridge.Level
{
    [RequireComponent(typeof(Collider2D))]
    public sealed class Bed : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer bedRenderer;
        [SerializeField] private Sprite emptyBedSprite;
        [SerializeField] private Sprite sleepingBedSprite;
        [SerializeField] private SpriteRenderer glowRenderer;

        private bool _occupied;

        private void Awake()
        {
            Collider2D col = GetComponent<Collider2D>();
            col.isTrigger = true;
            if (bedRenderer == null) bedRenderer = GetComponent<SpriteRenderer>();
            ResetBed();
        }

        public void Configure(Sprite emptySprite, Sprite sleepingSprite, SpriteRenderer glow = null)
        {
            emptyBedSprite = emptySprite;
            sleepingBedSprite = sleepingSprite;
            glowRenderer = glow;
            ResetBed();
        }

        public void ResetBed()
        {
            _occupied = false;
            if (bedRenderer != null && emptyBedSprite != null)
            {
                bedRenderer.sprite = emptyBedSprite;
            }
            if (glowRenderer != null)
            {
                glowRenderer.color = new Color(1f, 0.85f, 0.55f, 0.45f);
            }
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (_occupied) return;
            if (other.TryGetComponent(out SleepwalkerMotor motor))
            {
                if (motor.State == SleepwalkState.Idle || motor.State == SleepwalkState.WokeUp)
                {
                    return;
                }
                _occupied = true;
                if (bedRenderer != null && sleepingBedSprite != null)
                {
                    bedRenderer.sprite = sleepingBedSprite;
                }
                if (glowRenderer != null)
                {
                    glowRenderer.color = new Color(1f, 0.85f, 0.55f, 0.85f);
                }
                motor.ForceWin();
            }
        }
    }
}
