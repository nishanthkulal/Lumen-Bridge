using LumenBridge.Input;
using LumenBridge.Level;
using LumenBridge.Light;
using LumenBridge.Platform;
using LumenBridge.Sleepwalker;
using Portfolio.Core;
using Portfolio.Core.Audio;
using Portfolio.Core.Pooling;
using UnityEngine;

namespace LumenBridge.Feedback
{
    /// <summary>
    /// Central feedback coordinator wiring gameplay events to pooled sprites, audio SFX, and haptics.
    /// Zero allocations during play; ambient motes capped by QualityTierService.
    /// </summary>
    public sealed class FeedbackController : MonoBehaviour
    {
        [Header("Audio Clips")]
        [SerializeField] private AudioClip sfxGrab;
        [SerializeField] private AudioClip sfxTick;
        [SerializeField] private AudioClip sfxChimeWhite;
        [SerializeField] private AudioClip sfxChimeEmber;
        [SerializeField] private AudioClip sfxChimeLeaf;
        [SerializeField] private AudioClip sfxChimeSky;
        [SerializeField] private AudioClip sfxDoorOpen;
        [SerializeField] private AudioClip sfxDreamStart;
        [SerializeField] private AudioClip sfxStepLight;
        [SerializeField] private AudioClip sfxStar;
        [SerializeField] private AudioClip sfxBump;
        [SerializeField] private AudioClip sfxWake;
        [SerializeField] private AudioClip sfxWin;
        [SerializeField] private AudioClip sfxUiTap;

        [Header("Pooled VFX Sprites")]
        [SerializeField] private Sprite sparkleSprite;
        [SerializeField] private Sprite moteSprite;
        [SerializeField] private Sprite zzzSprite;
        [SerializeField] private EffectPool effectPool;

        private GameStateMachine _gsm;
        private BeamSystem _beamSystem;
        private TouchInputRouter _inputRouter;
        private LevelSession _levelSession;
        private AudioPoolService _audio;
        private IHapticsService _haptics;
        private QualityTierService _quality;
        private SleepwalkerMotor _boundMotor;
        private float _moteTimer;
        private int _activeMotes;

        public void Configure(
            AudioClip grab, AudioClip tick,
            AudioClip chimeW, AudioClip chimeE, AudioClip chimeL, AudioClip chimeS,
            AudioClip doorOpen, AudioClip dreamStart, AudioClip stepLight,
            AudioClip star, AudioClip bump, AudioClip wake, AudioClip win, AudioClip uiTap,
            Sprite sparkle, Sprite mote, Sprite zzz, EffectPool pool)
        {
            sfxGrab = grab;
            sfxTick = tick;
            sfxChimeWhite = chimeW;
            sfxChimeEmber = chimeE;
            sfxChimeLeaf = chimeL;
            sfxChimeSky = chimeS;
            sfxDoorOpen = doorOpen;
            sfxDreamStart = dreamStart;
            sfxStepLight = stepLight;
            sfxStar = star;
            sfxBump = bump;
            sfxWake = wake;
            sfxWin = win;
            sfxUiTap = uiTap;
            sparkleSprite = sparkle;
            moteSprite = mote;
            zzzSprite = zzz;
            effectPool = pool;
        }

        private void Start()
        {
            _gsm = ServiceLocator.Get<GameStateMachine>();
            _beamSystem = ServiceLocator.Get<BeamSystem>();
            _inputRouter = ServiceLocator.Get<TouchInputRouter>();
            _levelSession = ServiceLocator.Get<LevelSession>();
            _audio = ServiceLocator.Get<AudioPoolService>();
            _haptics = ServiceLocator.Get<IHapticsService>();
            _quality = ServiceLocator.Get<QualityTierService>();

            if (_beamSystem != null)
            {
                _beamSystem.OpticNewlyLit += OnOpticNewlyLit;
                _beamSystem.SensorStateChanged += OnSensorStateChanged;
            }
            if (_inputRouter != null)
            {
                _inputRouter.OpticGrabbed += OnOpticGrabbed;
                _inputRouter.OpticRotatedStep += OnOpticRotatedStep;
            }
            if (_gsm != null)
            {
                _gsm.StateChanged += OnStateChanged;
            }
            if (_levelSession != null)
            {
                _levelSession.PhaseChanged += OnPhaseChanged;
            }
        }

        private void OnDestroy()
        {
            if (_beamSystem != null)
            {
                _beamSystem.OpticNewlyLit -= OnOpticNewlyLit;
                _beamSystem.SensorStateChanged -= OnSensorStateChanged;
            }
            if (_inputRouter != null)
            {
                _inputRouter.OpticGrabbed -= OnOpticGrabbed;
                _inputRouter.OpticRotatedStep -= OnOpticRotatedStep;
            }
            if (_gsm != null)
            {
                _gsm.StateChanged -= OnStateChanged;
            }
            if (_levelSession != null)
            {
                _levelSession.PhaseChanged -= OnPhaseChanged;
            }
            UnbindMotor();
        }

        public void PlayUiTap()
        {
            _audio?.PlaySfx(sfxUiTap, 0.8f, 1f);
            _haptics?.LightTick();
        }

        private void Update()
        {
            if (_gsm == null) return;
            AppFlowState st = _gsm.CurrentState;
            if (st != AppFlowState.Plan && st != AppFlowState.Walk) return;
            if (effectPool == null || moteSprite == null) return;

            int cap = _quality != null ? _quality.MaxAmbientMotes : 30;
            _moteTimer += Time.deltaTime;
            float interval = Mathf.Max(0.12f, 2.5f / cap);
            if (_moteTimer >= interval && _activeMotes < cap)
            {
                _moteTimer = 0f;
                Vector3 pos = new Vector3(Random.Range(-8f, 8f), Random.Range(-4f, 4f), 0f);
                effectPool.Spawn(
                    pos,
                    new Color(1f, 0.96f, 0.84f, 0.35f),
                    2.0f,
                    new Vector3(0f, 0.22f, 0f),
                    new Vector3(0.18f, 0.18f, 1f),
                    new Vector3(0.08f, 0.08f, 1f),
                    moteSprite);
            }
        }

        private void OnStateChanged(AppFlowState state)
        {
            if (state == AppFlowState.Plan && _levelSession != null && _levelSession.Root != null)
            {
                BindMotor(_levelSession.Root.Sleepwalker);
            }
            else if (state == AppFlowState.Won || state == AppFlowState.Complete)
            {
                _audio?.PlaySfx(sfxWin, 1f, 1f);
                _haptics?.SuccessPattern();
            }
            else if (state == AppFlowState.Failed)
            {
                _audio?.PlaySfx(sfxWake, 0.9f, 1f);
                _haptics?.WarningPattern();
            }
        }

        private void OnPhaseChanged(LevelPhase phase)
        {
            if (phase == LevelPhase.Walk)
            {
                _audio?.PlaySfx(sfxDreamStart, 0.9f, 1f);
                _haptics?.LightTap();
                if (_boundMotor != null && effectPool != null && sparkleSprite != null)
                {
                    effectPool.Spawn(
                        _boundMotor.transform.position + new Vector3(0f, 0.1f, 0f),
                        new Color(1f, 0.85f, 0.5f, 0.85f),
                        0.5f,
                        new Vector3(0f, 0.4f, 0f),
                        new Vector3(0.35f, 0.35f, 1f),
                        new Vector3(0.75f, 0.75f, 1f),
                        sparkleSprite);
                }
            }
        }

        private void BindMotor(SleepwalkerMotor motor)
        {
            if (_boundMotor == motor) return;
            UnbindMotor();
            _boundMotor = motor;
            if (_boundMotor != null)
            {
                _boundMotor.SteppedOnBeam += OnSteppedOnBeam;
                _boundMotor.HardLanded += OnHardLanded;
                _boundMotor.StarCollected += OnStarCollected;
            }
        }

        private void UnbindMotor()
        {
            if (_boundMotor != null)
            {
                _boundMotor.SteppedOnBeam -= OnSteppedOnBeam;
                _boundMotor.HardLanded -= OnHardLanded;
                _boundMotor.StarCollected -= OnStarCollected;
                _boundMotor = null;
            }
        }

        private void OnOpticGrabbed(RotatableOptic optic)
        {
            _audio?.PlaySfx(sfxGrab, 0.7f, 1f);
            _haptics?.LightTick();
        }

        private void OnOpticRotatedStep(RotatableOptic optic, float angleDeg)
        {
            float pitch = Mathf.Lerp(0.85f, 1.28f, Mathf.InverseLerp(-180f, 180f, angleDeg));
            _audio?.PlaySfx(sfxTick, 0.55f, pitch);
            _haptics?.SelectionTick();
        }

        private void OnOpticNewlyLit(OpticKind kind, BeamColor color, Vector2 point)
        {
            AudioClip clip = sfxChimeWhite;
            switch (color)
            {
                case BeamColor.Ember: clip = sfxChimeEmber != null ? sfxChimeEmber : sfxChimeWhite; break;
                case BeamColor.Leaf: clip = sfxChimeLeaf != null ? sfxChimeLeaf : sfxChimeWhite; break;
                case BeamColor.Sky: clip = sfxChimeSky != null ? sfxChimeSky : sfxChimeWhite; break;
            }
            _audio?.PlaySfx(clip, 0.75f, 1f);

            if (effectPool != null && sparkleSprite != null)
            {
                Color c = BeamColorPalette.ToUnityColor(color);
                effectPool.Spawn(point, c, 0.45f, Vector3.zero, new Vector3(0.3f, 0.3f, 1f), new Vector3(0.8f, 0.8f, 1f), sparkleSprite);
            }
        }

        private void OnSensorStateChanged(CrystalSensor sensor, bool lit)
        {
            if (lit)
            {
                _audio?.PlaySfx(sfxDoorOpen, 0.9f, 1f);
                _haptics?.MediumTap();
                if (effectPool != null && moteSprite != null)
                {
                    Color c = BeamColorPalette.ToUnityColor(sensor.OpticColor);
                    effectPool.Spawn(sensor.transform.position, c, 0.65f, new Vector3(0f, 0.5f, 0f), new Vector3(0.4f, 0.4f, 1f), new Vector3(0.9f, 0.9f, 1f), moteSprite);
                }
            }
        }

        private void OnSteppedOnBeam()
        {
            _audio?.PlaySfx(sfxStepLight, 0.55f, Random.Range(0.95f, 1.05f));
            if (_boundMotor != null && effectPool != null && moteSprite != null)
            {
                effectPool.Spawn(_boundMotor.transform.position, new Color(1f, 0.96f, 0.84f, 0.7f), 0.35f, Vector3.zero, new Vector3(0.2f, 0.2f, 1f), new Vector3(0.65f, 0.65f, 1f), moteSprite);
            }
        }

        private void OnHardLanded()
        {
            _audio?.PlaySfx(sfxBump, 0.85f, 1f);
            _haptics?.LightTap();
            if (_boundMotor != null && effectPool != null && zzzSprite != null)
            {
                effectPool.Spawn(_boundMotor.transform.position + new Vector3(0f, 1.1f, 0f), Color.white, 0.7f, new Vector3(0.15f, 0.55f, 0f), new Vector3(0.35f, 0.35f, 1f), new Vector3(0.55f, 0.55f, 1f), zzzSprite);
            }
        }

        private void OnStarCollected()
        {
            int count = _levelSession != null ? _levelSession.StarsCollected : 1;
            float pitch = 1f + (count - 1) * 0.12f;
            _audio?.PlaySfx(sfxStar, 0.95f, pitch);
            _haptics?.LightTap();
            if (_boundMotor != null && effectPool != null && sparkleSprite != null)
            {
                effectPool.Spawn(_boundMotor.transform.position + new Vector3(0f, 0.6f, 0f), BeamColorPalette.GoldSkin, 0.5f, new Vector3(0f, 0.7f, 0f), new Vector3(0.45f, 0.45f, 1f), new Vector3(0.9f, 0.9f, 1f), sparkleSprite);
            }
        }
    }
}
