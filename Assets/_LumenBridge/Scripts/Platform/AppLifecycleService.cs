using System;
using LumenBridge.Save;
using UnityEngine;
using UnityEngine.InputSystem;

namespace LumenBridge.Platform
{
    /// <summary>
    /// Handles mobile app pause/save, low-memory emergency unload, and Android back button navigation.
    /// </summary>
    public sealed class AppLifecycleService : MonoBehaviour
    {
        private ProgressService _progress;
        private QualityTierService _quality;

        public event Action PauseRequestedByOS;
        public event Action BackButtonPressed;

        public void Initialize(ProgressService progress, QualityTierService quality)
        {
            _progress = progress;
            _quality = quality;
            Application.lowMemory += OnLowMemory;
        }

        private void OnDestroy()
        {
            Application.lowMemory -= OnLowMemory;
        }

        private void Update()
        {
            Keyboard kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame)
            {
                BackButtonPressed?.Invoke();
            }
        }

        private void OnApplicationPause(bool pauseStatus)
        {
            if (pauseStatus)
            {
                _progress?.SaveProgress();
                _progress?.SaveSettings();
                PauseRequestedByOS?.Invoke();
            }
        }

        private void OnLowMemory()
        {
            _quality?.StepDownOneTier();
            Resources.UnloadUnusedAssets();
        }
    }
}
