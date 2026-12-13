using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Portfolio.Core.SceneLoading
{
    /// <summary>
    /// Manages additive content scenes over the persistent Core scene and runs cleanup during loads.
    /// </summary>
    public sealed class SceneLoader : MonoBehaviour
    {
        private string _activeContentScene;
        private bool _isLoading;

        public string ActiveContentScene => _activeContentScene;
        public bool IsLoading => _isLoading;

        public void LoadAdditive(string sceneName, bool unloadUnusedAssets = false, Action onLoaded = null)
        {
            if (_isLoading || string.IsNullOrEmpty(sceneName))
            {
                return;
            }
            StartCoroutine(LoadAdditiveRoutine(sceneName, unloadUnusedAssets, onLoaded));
        }

        public void SetActiveSceneName(string sceneName)
        {
            _activeContentScene = sceneName;
        }

        private IEnumerator LoadAdditiveRoutine(string sceneName, bool unloadUnusedAssets, Action onLoaded)
        {
            _isLoading = true;

            if (!string.IsNullOrEmpty(_activeContentScene))
            {
                Scene oldScene = SceneManager.GetSceneByName(_activeContentScene);
                if (oldScene.IsValid() && oldScene.isLoaded)
                {
                    AsyncOperation unloadOp = SceneManager.UnloadSceneAsync(oldScene);
                    if (unloadOp != null)
                    {
                        while (!unloadOp.isDone)
                        {
                            yield return null;
                        }
                    }
                }
            }

            if (unloadUnusedAssets)
            {
                AsyncOperation cleanupOp = Resources.UnloadUnusedAssets();
                while (!cleanupOp.isDone)
                {
                    yield return null;
                }
                GC.Collect();
            }

            Scene targetScene = SceneManager.GetSceneByName(sceneName);
            if (!targetScene.IsValid() || !targetScene.isLoaded)
            {
                AsyncOperation loadOp = SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Additive);
                if (loadOp != null)
                {
                    while (!loadOp.isDone)
                    {
                        yield return null;
                    }
                }
                targetScene = SceneManager.GetSceneByName(sceneName);
            }

            if (targetScene.IsValid() && targetScene.isLoaded)
            {
                SceneManager.SetActiveScene(targetScene);
                _activeContentScene = sceneName;
            }

            _isLoading = false;
            onLoaded?.Invoke();
        }
    }
}
