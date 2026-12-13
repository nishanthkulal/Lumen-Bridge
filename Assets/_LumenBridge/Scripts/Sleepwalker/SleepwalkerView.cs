using UnityEngine;

namespace LumenBridge.Sleepwalker
{
    /// <summary>
    /// Animates Nell's sprite frames, facing flip, hard-landing squash, and idle/walk cadence.
    /// Listens to SleepwalkerMotor events with zero heap allocations.
    /// </summary>
    public sealed class SleepwalkerView : MonoBehaviour
    {
        [SerializeField] private SleepwalkerMotor motor;
        [SerializeField] private SpriteRenderer spriteRenderer;
        [SerializeField] private Sprite[] idleFrames; // 2 frames @ 2 fps
        [SerializeField] private Sprite[] walkFrames; // 6 frames @ 8 fps
        [SerializeField] private Sprite turnSprite;
        [SerializeField] private Sprite fallSprite;
        [SerializeField] private Sprite bumpSprite;
        [SerializeField] private Sprite wakeSprite;

        private float _animTimer;
        private int _frameIndex;
        private float _squashTimer;
        private Vector3 _baseScale = Vector3.one;

        private void Awake()
        {
            if (motor == null) motor = GetComponentInParent<SleepwalkerMotor>();
            if (spriteRenderer == null) spriteRenderer = GetComponent<SpriteRenderer>();
            _baseScale = transform.localScale;
        }

        public void Configure(
            SleepwalkerMotor targetMotor,
            SpriteRenderer sr,
            Sprite[] idle,
            Sprite[] walk,
            Sprite turn,
            Sprite fall,
            Sprite bump,
            Sprite wake)
        {
            motor = targetMotor;
            spriteRenderer = sr;
            idleFrames = idle;
            walkFrames = walk;
            turnSprite = turn;
            fallSprite = fall;
            bumpSprite = bump;
            wakeSprite = wake;
            _baseScale = transform.localScale;
        }

        private void OnEnable()
        {
            if (motor != null)
            {
                motor.StateChanged += OnStateChanged;
                motor.FacingChanged += OnFacingChanged;
                motor.HardLanded += OnHardLanded;
                OnFacingChanged(motor.Facing);
                OnStateChanged(motor.State);
            }
        }

        private void OnDisable()
        {
            if (motor != null)
            {
                motor.StateChanged -= OnStateChanged;
                motor.FacingChanged -= OnFacingChanged;
                motor.HardLanded -= OnHardLanded;
            }
        }

        private void OnStateChanged(SleepwalkState state)
        {
            _animTimer = 0f;
            _frameIndex = 0;
            ApplyCurrentSprite(state);
        }

        private void OnFacingChanged(int facing)
        {
            if (spriteRenderer != null)
            {
                spriteRenderer.flipX = facing < 0;
            }
        }

        private void OnHardLanded()
        {
            _squashTimer = 0.25f;
        }

        private void Update()
        {
            if (motor == null || spriteRenderer == null) return;

            if (_squashTimer > 0f)
            {
                _squashTimer -= Time.deltaTime;
                float t = Mathf.Clamp01(_squashTimer / 0.25f);
                // 15% squash easing back to 1
                float squashY = Mathf.Lerp(1f, 0.85f, t);
                float stretchX = Mathf.Lerp(1f, 1.12f, t);
                transform.localScale = new Vector3(_baseScale.x * stretchX, _baseScale.y * squashY, _baseScale.z);
            }
            else if (transform.localScale != _baseScale)
            {
                transform.localScale = _baseScale;
            }

            SleepwalkState state = motor.State;
            if (state == SleepwalkState.Idle && idleFrames != null && idleFrames.Length > 0)
            {
                _animTimer += Time.deltaTime;
                if (_animTimer >= 0.5f) // 2 fps
                {
                    _animTimer -= 0.5f;
                    _frameIndex = (_frameIndex + 1) % idleFrames.Length;
                    spriteRenderer.sprite = idleFrames[_frameIndex];
                }
            }
            else if (state == SleepwalkState.Walk && walkFrames != null && walkFrames.Length > 0)
            {
                _animTimer += Time.deltaTime;
                if (_animTimer >= 0.125f) // 8 fps
                {
                    _animTimer -= 0.125f;
                    _frameIndex = (_frameIndex + 1) % walkFrames.Length;
                    spriteRenderer.sprite = walkFrames[_frameIndex];
                }
            }
        }

        private void ApplyCurrentSprite(SleepwalkState state)
        {
            if (spriteRenderer == null) return;
            switch (state)
            {
                case SleepwalkState.Idle:
                    if (idleFrames != null && idleFrames.Length > 0) spriteRenderer.sprite = idleFrames[0];
                    break;
                case SleepwalkState.Walk:
                    if (walkFrames != null && walkFrames.Length > 0) spriteRenderer.sprite = walkFrames[0];
                    break;
                case SleepwalkState.Turn:
                    if (turnSprite != null) spriteRenderer.sprite = turnSprite;
                    break;
                case SleepwalkState.Fall:
                    if (fallSprite != null) spriteRenderer.sprite = fallSprite;
                    break;
                case SleepwalkState.HardLand:
                    if (bumpSprite != null) spriteRenderer.sprite = bumpSprite;
                    break;
                case SleepwalkState.WokeUp:
                    if (wakeSprite != null) spriteRenderer.sprite = wakeSprite;
                    break;
            }
        }
    }
}
