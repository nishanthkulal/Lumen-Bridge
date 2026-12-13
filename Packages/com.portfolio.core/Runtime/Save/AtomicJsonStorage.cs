using System;
using System.IO;
using UnityEngine;

namespace Portfolio.Core.Save
{
    /// <summary>
    /// Reads and writes JSON files atomically using a temporary file followed by replace/move,
    /// falling back safely to defaults when files are missing or corrupted.
    /// </summary>
    public static class AtomicJsonStorage
    {
        public static bool TryLoad<T>(string filePath, out T result) where T : class
        {
            result = null;
            if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath))
            {
                return false;
            }

            try
            {
                string json = File.ReadAllText(filePath);
                if (string.IsNullOrWhiteSpace(json))
                {
                    return false;
                }

                result = JsonUtility.FromJson<T>(json);
                return result != null;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[AtomicJsonStorage] Failed to load '{filePath}': {ex.Message}");
                result = null;
                return false;
            }
        }

        public static bool Save<T>(string filePath, T data) where T : class
        {
            if (string.IsNullOrEmpty(filePath) || data == null)
            {
                return false;
            }

            try
            {
                string dir = Path.GetDirectoryName(filePath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }

                string tempPath = filePath + ".tmp";
                string json = JsonUtility.ToJson(data, false);
                File.WriteAllText(tempPath, json);

                if (File.Exists(filePath))
                {
                    string backupPath = filePath + ".bak";
                    try
                    {
                        File.Replace(tempPath, filePath, backupPath, true);
                        if (File.Exists(backupPath))
                        {
                            File.Delete(backupPath);
                        }
                    }
                    catch (PlatformNotSupportedException)
                    {
                        File.Delete(filePath);
                        File.Move(tempPath, filePath);
                    }
                }
                else
                {
                    File.Move(tempPath, filePath);
                }

                return true;
            }
            catch (Exception ex)
            {
                Debug.LogError($"[AtomicJsonStorage] Failed to save '{filePath}': {ex.Message}");
                return false;
            }
        }
    }
}
