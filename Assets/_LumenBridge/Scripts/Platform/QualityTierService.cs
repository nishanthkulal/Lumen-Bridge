using LumenBridge.Save;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace LumenBridge.Platform
{
    public enum QualityTier
    {
        Low = 0,
        Medium = 1,
        High = 2
    }

    /// <summary>
    /// Selects device quality tier at first launch and monitors rolling frame times,
    /// stepping down one tier if average frame time exceeds 20 ms for 5 seconds.
    /// </summary>
    public sealed class QualityTierService : MonoBehaviour
    {
        private const float StepDownFrameThreshold = 0.020f;
        private const float StepDownWindowSeconds = 5.0f;

        private ProgressService _progress;
        private QualityTier _currentTier = QualityTier.High;
        private float _slowAccumulatedTime;
        private float _slowFrameSum;
        private int _slowFrameCount;

        public QualityTier CurrentTier => _currentTier;
        public int MaxGlowSprites => _currentTier == QualityTier.Low ? 10 : (_currentTier == QualityTier.Medium ? 20 : 30);
        public int MaxAmbientMotes => _currentTier == QualityTier.Low ? 15 : (_currentTier == QualityTier.Medium ? 40 : 80);
        public int TargetTierFrameRate => _currentTier == QualityTier.Low ? 30 : 60;

        public void Initialize(ProgressService progress)
        {
            _progress = progress;
            int saved = _progress != null ? _progress.Settings.qualityTier : -1;
            if (saved >= 0 && saved <= 2)
            {
                _currentTier = (QualityTier)saved;
            }
            else
            {
                _currentTier = DetectInitialTier();
                if (_progress != null)
                {
                    _progress.Settings.qualityTier = (int)_currentTier;
                    _progress.SaveSettings();
                }
            }
            ApplyTier(_currentTier);
        }

        public QualityTier DetectInitialTier()
        {
#if UNITY_EDITOR || UNITY_STANDALONE
            return QualityTier.High;
#else
            int ram = SystemInfo.systemMemorySize;
            int vram = SystemInfo.graphicsMemorySize;
            int cores = SystemInfo.processorCount;

            if (ram > 0 && ram <= 3500 || (vram > 0 && vram < 512) || cores <= 4)
            {
                return QualityTier.Low;
            }
            if (ram > 5500 && cores >= 6)
            {
                return QualityTier.High;
            }
            return QualityTier.Medium;
#endif
        }

        public void StepDownOneTier()
        {
            if (_currentTier == QualityTier.Low) return;
            _currentTier = (QualityTier)((int)_currentTier - 1);
            ApplyTier(_currentTier);
            if (_progress != null)
            {
                _progress.Settings.qualityTier = (int)_currentTier;
                _progress.SaveSettings();
            }
        }

        private void ApplyTier(QualityTier tier)
        {
            float renderScale = tier == QualityTier.Low ? 0.75f : (tier == QualityTier.Medium ? 0.85f : 1.0f);
            renderScale *= MobileResolutionCap();
            UniversalRenderPipelineAsset urp = UniversalRenderPipeline.asset;
            if (urp != null)
            {
                urp.renderScale = renderScale;
                urp.msaaSampleCount = 1;
            }

            // Half resolution for backgrounds on Low tier
            QualitySettings.globalTextureMipmapLimit = tier == QualityTier.Low ? 1 : 0;
        }

        /// <summary>
        /// GDD: render the game at no more than 1080 px on the short side on phones. Done with render
        /// scale (game image only) so UI stays at native resolution and safe-area math stays valid.
        /// </summary>
        private static float MobileResolutionCap()
        {
#if !UNITY_EDITOR && (UNITY_ANDROID || UNITY_IOS)
            int shortSide = Mathf.Min(Screen.width, Screen.height);
            if (shortSide > 1080) return 1080f / shortSide;
#endif
            return 1f;
        }

        private void Update()
        {
            if (_currentTier == QualityTier.Low || Time.timeScale <= 0f)
            {
                ResetMonitor();
                return;
            }

            // Only monitor during active 60 fps play
            if (Application.targetFrameRate < 50)
            {
                ResetMonitor();
                return;
            }

            float dt = Time.unscaledDeltaTime;
            if (dt > 0.1f) return; // ignore hitch during scene load

            _slowAccumulatedTime += dt;
            _slowFrameSum += dt;
            _slowFrameCount++;

            if (_slowAccumulatedTime >= StepDownWindowSeconds)
            {
                float avg = _slowFrameCount > 0 ? _slowFrameSum / _slowFrameCount : 0f;
                ResetMonitor();
                if (avg > StepDownFrameThreshold)
                {
                    StepDownOneTier();
                }
            }
        }

        private void ResetMonitor()
        {
            _slowAccumulatedTime = 0f;
            _slowFrameSum = 0f;
            _slowFrameCount = 0;
        }
    }
}
