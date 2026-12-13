using System;
using System.IO;
using Portfolio.Core.Save;
using UnityEngine;

namespace LumenBridge.Save
{
    [Serializable]
    public sealed class GameSettingsData
    {
        public bool musicOn = true;
        public bool sfxOn = true;
        public bool hapticsOn = true;
        public bool angleSnap = true;
        public bool leftHanded = false;
        public bool batterySaver = false;
        public bool reduceMotion = false;
        public int qualityTier = -1; // -1 = auto
    }

    [Serializable]
    public sealed class ProgressData
    {
        public int highestUnlockedLevel = 1;
        public int[] starsPerLevel = new int[10];
        public bool goldenSkinUnlocked = false;
    }

    /// <summary>
    /// Manages unlocked levels, per-level best star counts, golden lamp skin unlock (30 stars),
    /// and player settings using atomic JSON file writes.
    /// </summary>
    public sealed class ProgressService
    {
        public const int TotalLevels = 10;
        public const int MaxStarsPerLevel = 3;
        public const int TotalPossibleStars = 30;

        private readonly string _progressPath;
        private readonly string _settingsPath;

        public ProgressData Progress { get; private set; }
        public GameSettingsData Settings { get; private set; }

        public event Action SettingsChanged;
        public event Action ProgressChanged;

        public ProgressService(string baseDirectory = null)
        {
            string dir = string.IsNullOrEmpty(baseDirectory) ? Application.persistentDataPath : baseDirectory;
            _progressPath = Path.Combine(dir, "lumen_progress.json");
            _settingsPath = Path.Combine(dir, "lumen_settings.json");
            Load();
        }

        public void Load()
        {
            if (AtomicJsonStorage.TryLoad(_progressPath, out ProgressData loadedProgress) &&
                ValidateProgress(loadedProgress))
            {
                Progress = loadedProgress;
            }
            else
            {
                Progress = new ProgressData();
            }

            if (AtomicJsonStorage.TryLoad(_settingsPath, out GameSettingsData loadedSettings) &&
                loadedSettings != null)
            {
                Settings = loadedSettings;
            }
            else
            {
                Settings = new GameSettingsData();
            }
        }

        private static bool ValidateProgress(ProgressData data)
        {
            if (data == null || data.starsPerLevel == null || data.starsPerLevel.Length != TotalLevels)
            {
                return false;
            }
            data.highestUnlockedLevel = Mathf.Clamp(data.highestUnlockedLevel, 1, TotalLevels);
            for (int i = 0; i < TotalLevels; i++)
            {
                data.starsPerLevel[i] = Mathf.Clamp(data.starsPerLevel[i], 0, MaxStarsPerLevel);
            }
            return true;
        }

        public bool IsLevelUnlocked(int levelNumber)
        {
            return levelNumber >= 1 && levelNumber <= Progress.highestUnlockedLevel;
        }

        public int GetStars(int levelNumber)
        {
            if (levelNumber < 1 || levelNumber > TotalLevels) return 0;
            return Progress.starsPerLevel[levelNumber - 1];
        }

        public int GetTotalStars()
        {
            int total = 0;
            for (int i = 0; i < TotalLevels; i++)
            {
                total += Progress.starsPerLevel[i];
            }
            return total;
        }

        public void RecordLevelWin(int levelNumber, int starsEarned)
        {
            if (levelNumber < 1 || levelNumber > TotalLevels) return;

            int idx = levelNumber - 1;
            int clampedStars = Mathf.Clamp(starsEarned, 0, MaxStarsPerLevel);
            if (clampedStars > Progress.starsPerLevel[idx])
            {
                Progress.starsPerLevel[idx] = clampedStars;
            }

            if (levelNumber >= Progress.highestUnlockedLevel && levelNumber < TotalLevels)
            {
                Progress.highestUnlockedLevel = levelNumber + 1;
            }

            if (GetTotalStars() >= TotalPossibleStars)
            {
                Progress.goldenSkinUnlocked = true;
            }

            SaveProgress();
            ProgressChanged?.Invoke();
        }

        public void SaveProgress()
        {
            AtomicJsonStorage.Save(_progressPath, Progress);
        }

        public void SaveSettings()
        {
            AtomicJsonStorage.Save(_settingsPath, Settings);
            SettingsChanged?.Invoke();
        }
    }
}
