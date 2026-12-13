using LumenBridge.Level;
using LumenBridge.Platform;
using LumenBridge.Save;
using Portfolio.Core;
using Portfolio.Core.Events;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LumenBridge.UI
{
    /// <summary>
    /// Manages the single MenuCanvas in Core (Pause, Settings, Win, Fail card, Complete).
    /// Disables the Canvas component when hidden rather than deactivating GameObjects.
    /// </summary>
    public sealed class MenuOverlayController : MonoBehaviour
    {
        [SerializeField] private Canvas menuCanvas;
        [SerializeField] private Image dimBackdrop;

        [Header("Panels")]
        [SerializeField] private GameObject pausePanel;
        [SerializeField] private GameObject settingsPanel;
        [SerializeField] private GameObject winPanel;
        [SerializeField] private GameObject failCardPanel;
        [SerializeField] private GameObject completePanel;

        [Header("Pause Buttons")]
        [SerializeField] private Button resumeButton;
        [SerializeField] private Button restartButton;
        [SerializeField] private Button pauseMapButton;
        [SerializeField] private Button pauseSettingsButton;

        [Header("Settings Toggles")]
        [SerializeField] private Toggle musicToggle;
        [SerializeField] private Toggle sfxToggle;
        [SerializeField] private Toggle hapticsToggle;
        [SerializeField] private Toggle angleSnapToggle;
        [SerializeField] private Toggle leftHandedToggle;
        [SerializeField] private Toggle batterySaverToggle;
        [SerializeField] private Toggle reduceMotionToggle;
        [SerializeField] private Button settingsCloseButton;

        [Header("Win Widgets")]
        [SerializeField] private Image[] winStars;
        [SerializeField] private Sprite starFullSprite;
        [SerializeField] private Sprite starEmptySprite;
        [SerializeField] private Button winNextButton;
        [SerializeField] private Button winReplayButton;
        [SerializeField] private Button winMapButton;

        [Header("Fail Card")]
        [SerializeField] private Button failTryAgainButton;

        [Header("Complete Widgets")]
        [SerializeField] private TMP_Text completeTotalStarsText;
        [SerializeField] private Button completeMapButton;

        [Header("Event Channels")]
        [SerializeField] private GameEventInt evStateChanged;

        private GameStateMachine _gsm;
        private ProgressService _progress;
        private LevelSession _session;
        private bool _suppressToggleCallbacks;

        public void Configure(
            Canvas canvas, Image backdrop,
            GameObject pauseP, GameObject settingsP, GameObject winP, GameObject failP, GameObject completeP,
            Button resumeB, Button restartB, Button pauseMapB, Button pauseSettingsB,
            Toggle musicT, Toggle sfxT, Toggle hapticsT, Toggle snapT, Toggle leftT, Toggle batteryT, Toggle motionT, Button settingsCloseB,
            Image[] wStars, Sprite starFull, Sprite starEmpty, Button wNext, Button wReplay, Button wMap,
            Button failTry, TMP_Text compStarsTxt, Button compMap, GameEventInt stateChg)
        {
            menuCanvas = canvas;
            dimBackdrop = backdrop;
            pausePanel = pauseP;
            settingsPanel = settingsP;
            winPanel = winP;
            failCardPanel = failP;
            completePanel = completeP;
            resumeButton = resumeB;
            restartButton = restartB;
            pauseMapButton = pauseMapB;
            pauseSettingsButton = pauseSettingsB;
            musicToggle = musicT;
            sfxToggle = sfxT;
            hapticsToggle = hapticsT;
            angleSnapToggle = snapT;
            leftHandedToggle = leftT;
            batterySaverToggle = batteryT;
            reduceMotionToggle = motionT;
            settingsCloseButton = settingsCloseB;
            winStars = wStars;
            starFullSprite = starFull;
            starEmptySprite = starEmpty;
            winNextButton = wNext;
            winReplayButton = wReplay;
            winMapButton = wMap;
            failTryAgainButton = failTry;
            completeTotalStarsText = compStarsTxt;
            completeMapButton = compMap;
            evStateChanged = stateChg;
        }

        private void Start()
        {
            _gsm = ServiceLocator.Get<GameStateMachine>();
            _progress = ServiceLocator.Get<ProgressService>();
            _session = ServiceLocator.Get<LevelSession>();

            if (resumeButton != null) resumeButton.onClick.AddListener(() => _gsm?.ResumeFromPause());
            if (restartButton != null) restartButton.onClick.AddListener(() => _gsm?.RestartLevelFull());
            if (pauseMapButton != null) pauseMapButton.onClick.AddListener(() => _gsm?.GoToLevelMap());
            if (pauseSettingsButton != null) pauseSettingsButton.onClick.AddListener(() => _gsm?.OpenSettings());

            if (settingsCloseButton != null) settingsCloseButton.onClick.AddListener(() => _gsm?.CloseSettings());
            WireToggle(musicToggle, v => { _progress.Settings.musicOn = v; _progress.SaveSettings(); });
            WireToggle(sfxToggle, v => { _progress.Settings.sfxOn = v; _progress.SaveSettings(); });
            WireToggle(hapticsToggle, v => { _progress.Settings.hapticsOn = v; _progress.SaveSettings(); });
            WireToggle(angleSnapToggle, v => { _progress.Settings.angleSnap = v; _progress.SaveSettings(); });
            WireToggle(leftHandedToggle, v => { _progress.Settings.leftHanded = v; _progress.SaveSettings(); });
            WireToggle(batterySaverToggle, v => { _progress.Settings.batterySaver = v; _progress.SaveSettings(); });
            WireToggle(reduceMotionToggle, v => { _progress.Settings.reduceMotion = v; _progress.SaveSettings(); });

            if (winNextButton != null) winNextButton.onClick.AddListener(() => _gsm?.NextLevel());
            if (winReplayButton != null) winReplayButton.onClick.AddListener(() => _gsm?.RestartLevelFull());
            if (winMapButton != null) winMapButton.onClick.AddListener(() => _gsm?.GoToLevelMap());

            if (failTryAgainButton != null) failTryAgainButton.onClick.AddListener(() => _gsm?.RewindToPlan());
            if (completeMapButton != null) completeMapButton.onClick.AddListener(() => _gsm?.GoToLevelMap());

            if (menuCanvas != null) menuCanvas.enabled = false;
        }

        private void OnEnable()
        {
            evStateChanged?.Register(OnStateChangedInt);
        }

        private void OnDisable()
        {
            evStateChanged?.Unregister(OnStateChangedInt);
        }

        private void WireToggle(Toggle t, System.Action<bool> setter)
        {
            if (t == null) return;
            t.onValueChanged.AddListener(val =>
            {
                if (_suppressToggleCallbacks || _progress == null) return;
                setter(val);
            });
        }

        private void OnStateChangedInt(int raw)
        {
            AppFlowState st = (AppFlowState)raw;
            bool showOverlay = st == AppFlowState.Paused || st == AppFlowState.Settings ||
                               st == AppFlowState.Won || st == AppFlowState.Failed ||
                               st == AppFlowState.Complete;

            if (menuCanvas != null) menuCanvas.enabled = showOverlay;
            if (!showOverlay) return;

            if (pausePanel != null) pausePanel.SetActive(st == AppFlowState.Paused);
            if (settingsPanel != null) settingsPanel.SetActive(st == AppFlowState.Settings);
            if (winPanel != null) winPanel.SetActive(st == AppFlowState.Won);
            if (failCardPanel != null) failCardPanel.SetActive(st == AppFlowState.Failed);
            if (completePanel != null) completePanel.SetActive(st == AppFlowState.Complete);

            // Fail keeps the level visible (not full-screen dim)
            if (dimBackdrop != null)
            {
                dimBackdrop.enabled = st != AppFlowState.Failed;
            }

            if (st == AppFlowState.Settings) RefreshSettingsToggles();
            else if (st == AppFlowState.Won) RefreshWinStars();
            else if (st == AppFlowState.Complete) RefreshCompleteText();
        }

        private void RefreshSettingsToggles()
        {
            if (_progress == null) return;
            _suppressToggleCallbacks = true;
            if (musicToggle != null) musicToggle.isOn = _progress.Settings.musicOn;
            if (sfxToggle != null) sfxToggle.isOn = _progress.Settings.sfxOn;
            if (hapticsToggle != null) hapticsToggle.isOn = _progress.Settings.hapticsOn;
            if (angleSnapToggle != null) angleSnapToggle.isOn = _progress.Settings.angleSnap;
            if (leftHandedToggle != null) leftHandedToggle.isOn = _progress.Settings.leftHanded;
            if (batterySaverToggle != null) batterySaverToggle.isOn = _progress.Settings.batterySaver;
            if (reduceMotionToggle != null) reduceMotionToggle.isOn = _progress.Settings.reduceMotion;
            _suppressToggleCallbacks = false;
        }

        private void RefreshWinStars()
        {
            int count = _session != null ? _session.StarsCollected : 0;
            if (winStars == null) return;
            for (int i = 0; i < winStars.Length; i++)
            {
                if (winStars[i] != null)
                {
                    winStars[i].sprite = i < count ? starFullSprite : starEmptySprite;
                }
            }
        }

        private void RefreshCompleteText()
        {
            if (completeTotalStarsText != null && _progress != null)
            {
                completeTotalStarsText.SetText("{0} / 30", _progress.GetTotalStars());
            }
        }
    }
}
