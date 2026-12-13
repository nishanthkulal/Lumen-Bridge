using System;
using System.Collections;
using LumenBridge.Input;
using LumenBridge.Light;
using LumenBridge.Platform;
using LumenBridge.Save;
using Portfolio.Core;
using Portfolio.Core.Audio;
using Portfolio.Core.Events;
using Portfolio.Core.SceneLoading;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LumenBridge.Level
{
    /// <summary>
    /// Coordinates the 9 game states, scene transitions, time scale, frame rate targets,
    /// and ScriptableObject event channels. Gameplay never directly references UI.
    /// </summary>
    public sealed class GameStateMachine : MonoBehaviour
    {
        public const string TitleSceneName = "Title";
        public const string LevelMapSceneName = "LevelMap";

        [Header("Level Catalog (1..10)")]
        [SerializeField] private LevelDefinition[] levels;

        [Header("Music Clips")]
        [SerializeField] private AudioClip titleMusic;
        [SerializeField] private AudioClip bedroomMusic;
        [SerializeField] private AudioClip rooftopsMusic;
        [SerializeField] private AudioClip dreamSkyMusic;

        [Header("ScriptableObject Event Channels")]
        [SerializeField] private GameEventInt evStateChanged;
        [SerializeField] private GameEventInt evStarsChanged;
        [SerializeField] private GameEventInt evHintsChanged;
        [SerializeField] private GameEvent evSteepSlopeTooltip;
        [SerializeField] private GameEvent evFirstLampRotated;
        [SerializeField] private GameEvent evTransitionFadeOut;
        [SerializeField] private GameEvent evTransitionFadeIn;

        private SceneLoader _sceneLoader;
        private AudioPoolService _audio;
        private ProgressService _progress;
        private QualityTierService _quality;
        private FrameRateService _frameRate;
        private HapticsService _haptics;
        private AppLifecycleService _lifecycle;
        private BeamSystem _beamSystem;
        private TouchInputRouter _inputRouter;
        private LevelSession _levelSession;
        private CameraAspectFitter _cameraFitter;

        private AppFlowState _state = AppFlowState.Title;
        private AppFlowState _stateBeforeOverlay = AppFlowState.LevelMap;
        private int _currentLevelIndex = 1;
        private LevelSetting _lastSetting = LevelSetting.Bedroom;
        private bool _isTransitioning;
        private Coroutine _autoRewindCoroutine;

        public AppFlowState CurrentState => _state;
        public int CurrentLevelIndex => _currentLevelIndex;
        public LevelDefinition CurrentLevelDef => GetLevelDefinition(_currentLevelIndex);
        public LevelDefinition[] AllLevels => levels;

        public event Action<AppFlowState> StateChanged;

        public void Configure(
            LevelDefinition[] levelCatalog,
            AudioClip musTitle,
            AudioClip musBedroom,
            AudioClip musRooftops,
            AudioClip musDreamSky,
            GameEventInt stateChg,
            GameEventInt starsChg,
            GameEventInt hintsChg,
            GameEvent steepSlope,
            GameEvent firstRotated,
            GameEvent fadeOut,
            GameEvent fadeIn)
        {
            levels = levelCatalog;
            titleMusic = musTitle;
            bedroomMusic = musBedroom;
            rooftopsMusic = musRooftops;
            dreamSkyMusic = musDreamSky;
            evStateChanged = stateChg;
            evStarsChanged = starsChg;
            evHintsChanged = hintsChg;
            evSteepSlopeTooltip = steepSlope;
            evFirstLampRotated = firstRotated;
            evTransitionFadeOut = fadeOut;
            evTransitionFadeIn = fadeIn;
        }

        private void Awake()
        {
            ServiceLocator.Clear();

            _progress = new ProgressService();
            ServiceLocator.Register(_progress);

            _sceneLoader = gameObject.AddComponent<SceneLoader>();
            _audio = gameObject.AddComponent<AudioPoolService>();
            _quality = gameObject.AddComponent<QualityTierService>();
            _frameRate = gameObject.AddComponent<FrameRateService>();
            _haptics = gameObject.AddComponent<HapticsService>();
            _lifecycle = gameObject.AddComponent<AppLifecycleService>();
            _levelSession = gameObject.AddComponent<LevelSession>();

            _beamSystem = FindAnyObjectByType<BeamSystem>();
            _inputRouter = FindAnyObjectByType<TouchInputRouter>();
            _cameraFitter = FindAnyObjectByType<CameraAspectFitter>();

            _quality.Initialize(_progress);
            _frameRate.Initialize(_progress, _quality);
            _haptics.Initialize(_progress);
            _lifecycle.Initialize(_progress, _quality);

            if (_beamSystem != null)
            {
                _beamSystem.UseGoldSkin = _progress.Progress.goldenSkinUnlocked;
                ServiceLocator.Register(_beamSystem);
            }
            if (_inputRouter != null && _cameraFitter != null)
            {
                _inputRouter.Initialize(_cameraFitter.GetComponent<Camera>(), _beamSystem, _progress, _frameRate);
                _inputRouter.OpticRotatedStep += OnOpticRotated;
                ServiceLocator.Register(_inputRouter);
            }

            ServiceLocator.Register(this);
            ServiceLocator.Register(_audio);
            ServiceLocator.Register(_quality);
            ServiceLocator.Register(_frameRate);
            ServiceLocator.Register<IHapticsService>(_haptics);
            ServiceLocator.Register(_levelSession);

            ApplyAudioSettings();
            _progress.SettingsChanged += ApplyAudioSettings;
            _progress.ProgressChanged += OnProgressChanged;
            _lifecycle.PauseRequestedByOS += OnOSPauseRequested;
            _lifecycle.BackButtonPressed += OnBackPressed;

            _levelSession.PhaseChanged += OnLevelPhaseChanged;
            _levelSession.StarsChanged += OnStarsChanged;
            _levelSession.HintsChanged += OnHintsChanged;
        }

        private void Start()
        {
            // Boot into Title scene if no content scene is already loaded
            if (SceneManager.sceneCount <= 1)
            {
                GoToTitle(true);
            }
        }

        private void OnDestroy()
        {
            if (_progress != null)
            {
                _progress.SettingsChanged -= ApplyAudioSettings;
                _progress.ProgressChanged -= OnProgressChanged;
            }
            if (_lifecycle != null)
            {
                _lifecycle.PauseRequestedByOS -= OnOSPauseRequested;
                _lifecycle.BackButtonPressed -= OnBackPressed;
            }
            if (_inputRouter != null)
            {
                _inputRouter.OpticRotatedStep -= OnOpticRotated;
            }
            if (_levelSession != null)
            {
                _levelSession.PhaseChanged -= OnLevelPhaseChanged;
                _levelSession.StarsChanged -= OnStarsChanged;
                _levelSession.HintsChanged -= OnHintsChanged;
            }
        }

        public LevelDefinition GetLevelDefinition(int levelIndex)
        {
            if (levels == null) return null;
            for (int i = 0; i < levels.Length; i++)
            {
                if (levels[i] != null && levels[i].levelIndex == levelIndex)
                {
                    return levels[i];
                }
            }
            return null;
        }

        public void GoToTitle(bool immediate = false)
        {
            if (_isTransitioning) return;
            StopAutoRewind();
            _levelSession.UnbindCurrent();
            _beamSystem?.ClearRegistrations();

            if (immediate)
            {
                _sceneLoader.LoadAdditive(TitleSceneName, false, () =>
                {
                    _audio.PlayMusic(titleMusic);
                    SetState(AppFlowState.Title);
                });
            }
            else
            {
                StartCoroutine(TransitionRoutine(TitleSceneName, true, () =>
                {
                    _audio.PlayMusic(titleMusic);
                    SetState(AppFlowState.Title);
                }));
            }
        }

        public void GoToLevelMap()
        {
            if (_isTransitioning) return;
            StopAutoRewind();
            _levelSession.UnbindCurrent();
            _beamSystem?.ClearRegistrations();

            StartCoroutine(TransitionRoutine(LevelMapSceneName, true, () =>
            {
                _audio.PlayMusic(titleMusic);
                SetState(AppFlowState.LevelMap);
            }));
        }

        public void LoadLevel(int levelIndex)
        {
            if (_isTransitioning) return;
            LevelDefinition def = GetLevelDefinition(levelIndex);
            if (def == null)
            {
                Debug.LogWarning($"[GameStateMachine] LevelDefinition {levelIndex} missing.");
                return;
            }

            StopAutoRewind();
            _currentLevelIndex = levelIndex;
            bool unloadSetting = def.setting != _lastSetting;
            _lastSetting = def.setting;

            StartCoroutine(TransitionRoutine(def.sceneName, unloadSetting, () =>
            {
                LevelRoot root = FindAnyObjectByType<LevelRoot>();
                if (root != null)
                {
                    if (root.Sleepwalker != null)
                    {
                        root.Sleepwalker.SteepSlopeTurned -= OnSteepSlopeTurned;
                        root.Sleepwalker.SteepSlopeTurned += OnSteepSlopeTurned;
                    }
                    _levelSession.BindLevel(root, _beamSystem);
                    if (_cameraFitter != null)
                    {
                        _cameraFitter.ConfigureForLevel(
                            def.isWideScrollingLevel,
                            def.minCameraX,
                            def.maxCameraX,
                            root.Sleepwalker != null ? root.Sleepwalker.transform : null);
                    }
                }

                AudioClip music = def.musicClip != null ? def.musicClip : GetMusicForSetting(def.setting);
                _audio.PlayMusic(music);
                SetState(AppFlowState.Plan);
            }));
        }

        public void StartDreamWalk()
        {
            if (_state != AppFlowState.Plan) return;
            _levelSession.StartDreamWalk();
        }

        public void RewindToPlan()
        {
            StopAutoRewind();
            if (_cameraFitter != null) _cameraFitter.SetWinZoom(0f);
            _levelSession.RewindToPlan();
            SetState(AppFlowState.Plan);
        }

        public void RestartLevelFull()
        {
            StopAutoRewind();
            if (_cameraFitter != null) _cameraFitter.SetWinZoom(0f);
            _levelSession.RestartLevelFull();
            SetState(AppFlowState.Plan);
        }

        public void UseHint()
        {
            if (_state != AppFlowState.Plan && _state != AppFlowState.Walk) return;
            _levelSession.TryUseHint();
        }

        public void OpenPause()
        {
            if (_state != AppFlowState.Plan && _state != AppFlowState.Walk) return;
            _stateBeforeOverlay = _state;
            SetState(AppFlowState.Paused);
        }

        public void ResumeFromPause()
        {
            if (_state != AppFlowState.Paused) return;
            SetState(_stateBeforeOverlay);
        }

        public void OpenSettings()
        {
            if (_state == AppFlowState.LevelMap || _state == AppFlowState.Paused)
            {
                _stateBeforeOverlay = _state;
                SetState(AppFlowState.Settings);
            }
        }

        public void CloseSettings()
        {
            if (_state != AppFlowState.Settings) return;
            _progress.SaveSettings();
            SetState(_stateBeforeOverlay);
        }

        public void NextLevel()
        {
            if (_currentLevelIndex < ProgressService.TotalLevels)
            {
                LoadLevel(_currentLevelIndex + 1);
            }
            else
            {
                GoToLevelMap();
            }
        }

        private void OnLevelPhaseChanged(LevelPhase phase)
        {
            switch (phase)
            {
                case LevelPhase.Plan:
                    SetState(AppFlowState.Plan);
                    break;
                case LevelPhase.Walk:
                    SetState(AppFlowState.Walk);
                    break;
                case LevelPhase.Won:
                    _progress.RecordLevelWin(_currentLevelIndex, _levelSession.StarsCollected);
                    _audio.DuckMusicForSting(1.8f, 0.3f);
                    if (_cameraFitter != null && (_progress == null || !_progress.Settings.reduceMotion))
                    {
                        _cameraFitter.SetWinZoom(0.08f);
                    }
                    if (_currentLevelIndex >= ProgressService.TotalLevels)
                    {
                        SetState(AppFlowState.Complete);
                    }
                    else
                    {
                        SetState(AppFlowState.Won);
                    }
                    break;
                case LevelPhase.Failed:
                    SetState(AppFlowState.Failed);
                    StopAutoRewind();
                    _autoRewindCoroutine = StartCoroutine(AutoRewindRoutine());
                    break;
            }
        }

        private IEnumerator AutoRewindRoutine()
        {
            yield return new WaitForSecondsRealtime(1.5f);
            if (_state == AppFlowState.Failed)
            {
                RewindToPlan();
            }
            _autoRewindCoroutine = null;
        }

        private void StopAutoRewind()
        {
            if (_autoRewindCoroutine != null)
            {
                StopCoroutine(_autoRewindCoroutine);
                _autoRewindCoroutine = null;
            }
        }

        private void OnStarsChanged(int count) => evStarsChanged?.Raise(count);
        private void OnHintsChanged(int count) => evHintsChanged?.Raise(count);
        private void OnSteepSlopeTurned() => evSteepSlopeTooltip?.Raise();
        private void OnOpticRotated(RotatableOptic _, float __) => evFirstLampRotated?.Raise();

        private void OnProgressChanged()
        {
            if (_beamSystem != null)
            {
                _beamSystem.UseGoldSkin = _progress.Progress.goldenSkinUnlocked;
            }
        }

        private void ApplyAudioSettings()
        {
            if (_audio != null && _progress != null)
            {
                _audio.MusicEnabled = _progress.Settings.musicOn;
                _audio.SfxEnabled = _progress.Settings.sfxOn;
            }
            _frameRate?.ApplyCurrentSettings();
        }

        private void OnOSPauseRequested()
        {
            if (_state == AppFlowState.Plan || _state == AppFlowState.Walk)
            {
                OpenPause();
            }
        }

        private void OnBackPressed()
        {
            switch (_state)
            {
                case AppFlowState.Settings:
                    CloseSettings();
                    break;
                case AppFlowState.Paused:
                    ResumeFromPause();
                    break;
                case AppFlowState.Plan:
                case AppFlowState.Walk:
                    OpenPause();
                    break;
                case AppFlowState.LevelMap:
                    GoToTitle();
                    break;
            }
        }

        private IEnumerator TransitionRoutine(string targetScene, bool unloadUnused, Action onLoaded)
        {
            _isTransitioning = true;
            Time.timeScale = 1f;
            if (_inputRouter != null) _inputRouter.WorldInputEnabled = false;

            evTransitionFadeOut?.Raise();
            yield return new WaitForSecondsRealtime(0.25f);

            // Drop references to the outgoing level before its scene is unloaded, so the beam system
            // never steps destroyed clouds/optics (Next Level loads straight from one level to another).
            _levelSession.UnbindCurrent();
            _beamSystem?.ClearRegistrations();

            bool done = false;
            _sceneLoader.LoadAdditive(targetScene, unloadUnused, () => done = true);
            while (!done)
            {
                yield return null;
            }

            onLoaded?.Invoke();
            evTransitionFadeIn?.Raise();
            yield return new WaitForSecondsRealtime(0.15f);
            _isTransitioning = false;
        }

        private void SetState(AppFlowState next)
        {
            _state = next;
            Time.timeScale = (next == AppFlowState.Paused || next == AppFlowState.Settings) ? 0f : 1f;
            if (_inputRouter != null)
            {
                _inputRouter.WorldInputEnabled = (next == AppFlowState.Plan || next == AppFlowState.Walk);
            }
            _frameRate?.SetState(next);
            evStateChanged?.Raise((int)next);
            StateChanged?.Invoke(next);
        }

        private AudioClip GetMusicForSetting(LevelSetting setting)
        {
            switch (setting)
            {
                case LevelSetting.Bedroom: return bedroomMusic;
                case LevelSetting.Rooftops: return rooftopsMusic;
                case LevelSetting.DreamSky: return dreamSkyMusic;
                default: return bedroomMusic;
            }
        }
    }
}
