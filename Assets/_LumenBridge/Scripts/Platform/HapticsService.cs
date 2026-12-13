using LumenBridge.Save;
using UnityEngine;

namespace LumenBridge.Platform
{
    public interface IHapticsService
    {
        void LightTick();
        void SelectionTick();
        void LightTap();
        void MediumTap();
        void WarningPattern();
        void SuccessPattern();
    }

    /// <summary>
    /// Mobile haptics service respecting the Settings toggle and 20 ticks/s rate cap.
    /// Uses native Android/iOS vibration calls when available.
    /// </summary>
    public sealed class HapticsService : MonoBehaviour, IHapticsService
    {
        private const float SelectionInterval = 0.05f; // max 20/sec

        private ProgressService _progress;
        private float _lastSelectionTime = -1f;
        private bool _supportsVibration;

        public void Initialize(ProgressService progress)
        {
            _progress = progress;
            _supportsVibration = SystemInfo.supportsVibration;
        }

        private bool CanTrigger()
        {
            return _supportsVibration && _progress != null && _progress.Settings.hapticsOn;
        }

        public void LightTick()
        {
            if (!CanTrigger()) return;
            TriggerPlatformVibration(10);
        }

        public void SelectionTick()
        {
            if (!CanTrigger()) return;
            float now = Time.unscaledTime;
            if (now - _lastSelectionTime < SelectionInterval) return;
            _lastSelectionTime = now;
            TriggerPlatformVibration(8);
        }

        public void LightTap()
        {
            if (!CanTrigger()) return;
            TriggerPlatformVibration(18);
        }

        public void MediumTap()
        {
            if (!CanTrigger()) return;
            TriggerPlatformVibration(30);
        }

        public void WarningPattern()
        {
            if (!CanTrigger()) return;
            TriggerPlatformVibration(35);
        }

        public void SuccessPattern()
        {
            if (!CanTrigger()) return;
            TriggerPlatformVibration(40);
        }

        private static void TriggerPlatformVibration(long milliseconds)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (AndroidJavaClass unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (AndroidJavaObject activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity"))
                using (AndroidJavaObject vibrator = activity.Call<AndroidJavaObject>("getSystemService", "vibrator"))
                {
                    if (vibrator != null)
                    {
                        using (AndroidJavaClass buildVersion = new AndroidJavaClass("android.os.Build$VERSION"))
                        {
                            int sdkInt = buildVersion.GetStatic<int>("SDK_INT");
                            if (sdkInt >= 26)
                            {
                                using (AndroidJavaClass effectClass = new AndroidJavaClass("android.os.VibrationEffect"))
                                using (AndroidJavaObject effect = effectClass.CallStatic<AndroidJavaObject>("createOneShot", milliseconds, -1))
                                {
                                    vibrator.Call("vibrate", effect);
                                }
                            }
                            else
                            {
                                vibrator.Call("vibrate", milliseconds);
                            }
                        }
                    }
                }
            }
            catch
            {
                // Ignore on devices without vibrator permission
            }
#endif
        }
    }
}
