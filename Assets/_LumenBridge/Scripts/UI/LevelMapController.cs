using LumenBridge.Level;
using LumenBridge.Save;
using Portfolio.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LumenBridge.UI
{
    [System.Serializable]
    public struct LevelNodeRefs
    {
        public int levelIndex;
        public Button button;
        public Image nodeDisc;
        public Image lockIcon;
        public TMP_Text numberText;
        public Image[] starIcons;
    }

    public sealed class LevelMapController : MonoBehaviour
    {
        [SerializeField] private LevelNodeRefs[] nodes;
        [SerializeField] private TMP_Text totalStarsText;
        [SerializeField] private Button settingsButton;
        [SerializeField] private Sprite starFullSprite;
        [SerializeField] private Sprite starEmptySprite;
        [SerializeField] private Color unlockedColor = new Color(0.9098f, 0.9020f, 1.0f, 1f);
        [SerializeField] private Color lockedColor = new Color(0.1647f, 0.1333f, 0.3412f, 1f);

        private GameStateMachine _gsm;
        private ProgressService _progress;
        private Transform _nextLevelPulseTarget;

        public void Configure(LevelNodeRefs[] nodeList, TMP_Text totalTxt, Button settingsBtn, Sprite fullStar, Sprite emptyStar)
        {
            nodes = nodeList;
            totalStarsText = totalTxt;
            settingsButton = settingsBtn;
            starFullSprite = fullStar;
            starEmptySprite = emptyStar;
        }

        private void Start()
        {
            _gsm = ServiceLocator.Get<GameStateMachine>();
            _progress = ServiceLocator.Get<ProgressService>();

            if (settingsButton != null)
            {
                settingsButton.onClick.AddListener(() => _gsm?.OpenSettings());
            }

            if (nodes != null)
            {
                for (int i = 0; i < nodes.Length; i++)
                {
                    int lvl = nodes[i].levelIndex;
                    if (nodes[i].button != null)
                    {
                        nodes[i].button.onClick.AddListener(() => _gsm?.LoadLevel(lvl));
                    }
                }
            }

            RefreshNodes();
        }

        private void Update()
        {
            if (_nextLevelPulseTarget != null)
            {
                float s = 1f + Mathf.Sin(Time.unscaledTime * 3.2f) * 0.05f;
                _nextLevelPulseTarget.localScale = new Vector3(s, s, 1f);
            }
        }

        public void RefreshNodes()
        {
            if (_progress == null) return;
            int totalStars = _progress.GetTotalStars();
            if (totalStarsText != null)
            {
                totalStarsText.SetText("{0} / 30", totalStars);
            }

            int highest = _progress.Progress.highestUnlockedLevel;
            _nextLevelPulseTarget = null;

            if (nodes == null) return;
            for (int i = 0; i < nodes.Length; i++)
            {
                LevelNodeRefs n = nodes[i];
                bool unlocked = _progress.IsLevelUnlocked(n.levelIndex);
                int stars = _progress.GetStars(n.levelIndex);

                if (n.button != null) n.button.interactable = unlocked;
                if (n.nodeDisc != null) n.nodeDisc.color = unlocked ? unlockedColor : lockedColor;
                if (n.lockIcon != null) n.lockIcon.enabled = !unlocked;
                if (n.numberText != null)
                {
                    n.numberText.enabled = unlocked;
                    n.numberText.SetText("{0}", n.levelIndex);
                }
                if (n.starIcons != null)
                {
                    for (int s = 0; s < n.starIcons.Length; s++)
                    {
                        if (n.starIcons[s] != null)
                        {
                            n.starIcons[s].enabled = unlocked;
                            n.starIcons[s].sprite = s < stars ? starFullSprite : starEmptySprite;
                        }
                    }
                }

                if (n.levelIndex == highest && n.button != null)
                {
                    _nextLevelPulseTarget = n.button.transform;
                }
            }
        }
    }
}
