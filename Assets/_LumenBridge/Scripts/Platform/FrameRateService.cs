using LumenBridge.Save;
using UnityEngine;
using UnityEngine.Rendering;

namespace LumenBridge.Platform
{
    public enum AppFlowState
    {
        Title = 0,
        LevelMap = 1,
        Plan = 2,
        Walk = 3,
        Paused = 4,
        Settings = 5,
        Won = 6,
        Failed = 7,
        Complete = 8
    }

    /// <summary>
    /// Applies target frame rates, OnDemandRendering intervals, and Screen.sleepTimeout per state
    /// to maximize battery efficiency and prevent thermal throttling.
    /// </summary>
    public sealed class FrameRateService : MonoBehaviour
    {
        private const float TouchActiveHoldSeconds = 0.35f;

        private ProgressService _progress;
        private QualityTierService _quality;
        private AppFlowState _state = AppFlowState.Title;
        private float _touchActiveTimer;

        public void Initialize(ProgressService progress, QualityTierService quality)
        {
            _progress = progress;
            _quality = quality;
            ApplyCurrentSettings();
        }

        public void SetState(AppFlowState state)
        {
            _state = state;
            ApplyCurrentSettings();
        }

        public void NotifyTouchActivity()
        {
            _touchActiveTimer = TouchActiveHoldSeconds;
            if (_state == AppFlowState.Plan)
            {
                OnDemandRendering.renderFrameInterval = 1;
            }
        }

        private void Update()
        {
            if (_state == AppFlowState.Plan && _touchActiveTimer > 0f)
            {
                _touchActiveTimer -= Time.unscaledDeltaTime;
                if (_touchActiveTimer <= 0f)
                {
                    OnDemandRendering.renderFrameInterval = 2; // 30 fps when idle in Plan
                }
            }
        }

        public void ApplyCurrentSettings()
        {
            bool batterySaver = _progress != null && _progress.Settings.batterySaver;
            int tierMax = _quality != null ? _quality.TargetTierFrameRate : 60;
            bool inGameplay = _state == AppFlowState.Plan || _state == AppFlowState.Walk;

            int targetFps = inGameplay ? (batterySaver ? 30 : tierMax) : 30;
            Application.targetFrameRate = targetFps;
            QualitySettings.vSyncCount = 0;

            switch (_state)
            {
                case AppFlowState.Plan:
                    OnDemandRendering.renderFrameInterval = _touchActiveTimer > 0f ? 1 : 2;
                    break;
                case AppFlowState.Walk:
                    OnDemandRendering.renderFrameInterval = 1;
                    break;
                case AppFlowState.LevelMap:
                case AppFlowState.Paused:
                case AppFlowState.Settings:
                    OnDemandRendering.renderFrameInterval = batterySaver ? 2 : 3; // ~20 fps
                    break;
                default:
                    OnDemandRendering.renderFrameInterval = 1;
                    break;
            }

            Screen.sleepTimeout = _state == AppFlowState.Walk
                ? SleepTimeout.NeverSleep
                : SleepTimeout.SystemSetting;
        }
    }
}
