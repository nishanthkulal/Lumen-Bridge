using UnityEngine;

namespace Portfolio.Core.Audio
{
    /// <summary>
    /// Pooled mobile audio player enforcing a 16-voice cap, music looping, and 30% win-sting ducking.
    /// Zero per-frame heap allocations.
    /// </summary>
    public sealed class AudioPoolService : MonoBehaviour
    {
        public const int MaxTotalVoices = 16;
        private const int SfxVoiceCount = 15; // 15 SFX + 1 Music = 16 voices max

        [SerializeField] private float musicVolume = 0.7f;
        [SerializeField] private float sfxVolume = 0.85f;

        private AudioSource _musicSource;
        private AudioSource[] _sfxPool;
        private int _nextSfxIndex;
        private bool _musicEnabled = true;
        private bool _sfxEnabled = true;
        private float _duckTimer;
        private float _currentDuckScale = 1f;
        private AudioClip _currentMusicClip;

        public bool MusicEnabled
        {
            get => _musicEnabled;
            set
            {
                _musicEnabled = value;
                if (_musicSource != null)
                {
                    _musicSource.mute = !_musicEnabled;
                    if (_musicEnabled && _currentMusicClip != null && !_musicSource.isPlaying)
                    {
                        _musicSource.Play();
                    }
                }
            }
        }

        public bool SfxEnabled
        {
            get => _sfxEnabled;
            set => _sfxEnabled = value;
        }

        private void Awake()
        {
            _musicSource = gameObject.AddComponent<AudioSource>();
            _musicSource.loop = true;
            _musicSource.playOnAwake = false;
            _musicSource.volume = musicVolume;
            _musicSource.spatialBlend = 0f;

            _sfxPool = new AudioSource[SfxVoiceCount];
            for (int i = 0; i < SfxVoiceCount; i++)
            {
                AudioSource src = gameObject.AddComponent<AudioSource>();
                src.loop = false;
                src.playOnAwake = false;
                src.spatialBlend = 0f;
                _sfxPool[i] = src;
            }
        }

        private void Update()
        {
            if (_duckTimer > 0f)
            {
                _duckTimer -= Time.unscaledDeltaTime;
                if (_duckTimer <= 0f)
                {
                    _duckTimer = 0f;
                    _currentDuckScale = 1f;
                    if (_musicSource != null)
                    {
                        _musicSource.volume = musicVolume;
                    }
                }
            }
        }

        public void PlayMusic(AudioClip clip)
        {
            if (clip == null || _musicSource == null)
            {
                return;
            }
            if (_currentMusicClip == clip && _musicSource.isPlaying)
            {
                return;
            }

            _currentMusicClip = clip;
            _musicSource.clip = clip;
            _musicSource.volume = musicVolume * _currentDuckScale;
            _musicSource.mute = !_musicEnabled;
            if (_musicEnabled)
            {
                _musicSource.Play();
            }
        }

        public void PlaySfx(AudioClip clip, float volumeScale = 1f, float pitch = 1f)
        {
            if (!_sfxEnabled || clip == null || _sfxPool == null)
            {
                return;
            }

            // Prefer an idle voice first; otherwise steal oldest round-robin voice so total stays <= 16.
            AudioSource chosen = null;
            for (int i = 0; i < SfxVoiceCount; i++)
            {
                int idx = (_nextSfxIndex + i) % SfxVoiceCount;
                if (!_sfxPool[idx].isPlaying)
                {
                    chosen = _sfxPool[idx];
                    _nextSfxIndex = (idx + 1) % SfxVoiceCount;
                    break;
                }
            }

            if (chosen == null)
            {
                chosen = _sfxPool[_nextSfxIndex];
                _nextSfxIndex = (_nextSfxIndex + 1) % SfxVoiceCount;
            }

            chosen.Stop();
            chosen.clip = clip;
            chosen.pitch = pitch;
            chosen.volume = Mathf.Clamp01(sfxVolume * volumeScale);
            chosen.Play();
        }

        public void DuckMusicForSting(float durationSeconds = 1.6f, float duckRatio = 0.3f)
        {
            _duckTimer = Mathf.Max(_duckTimer, durationSeconds);
            _currentDuckScale = Mathf.Clamp01(1f - duckRatio);
            if (_musicSource != null)
            {
                _musicSource.volume = musicVolume * _currentDuckScale;
            }
        }
    }
}
