using LumenBridge.Level;
using LumenBridge.Light;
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
    /// Controls the split StaticHUDCanvas + DynamicHUDCanvas during gameplay,
    /// left-handed corner mirroring, onboarding tooltips, and night-navy screen fades.
    /// Listens to ScriptableObject event channels.
    /// </summary>
    public sealed class GameplayHudController : MonoBehaviour
    {
        [Header("Canvases")]
        [SerializeField] private Canvas staticHudCanvas;
        [SerializeField] private Canvas dynamicHudCanvas;

        [Header("Corner Anchors (for left-handed mirroring)")]
        [SerializeField] private RectTransform pauseBtnRect;
        [SerializeField] private RectTransform topRightGroupRect;
        [SerializeField] private RectTransform actionBtnRect;

        [Header("Dynamic Widgets")]
        [SerializeField] private Image[] starSlotImages;
        [SerializeField] private Sprite starFullSprite;
        [SerializeField] private Sprite starEmptySprite;
        [SerializeField] private TMP_Text hintCountText;
        [SerializeField] private Button hintButton;
        [SerializeField] private Button dreamOrRewindButton;
        [SerializeField] private Image dreamOrRewindIcon;
        [SerializeField] private Sprite dreamSprite;
        [SerializeField] private Sprite rewindSprite;
        [SerializeField] private Button pauseButton;

        [Header("Level Title Banner")]
        [SerializeField] private TMP_Text levelTitleText;
        [SerializeField] private CanvasGroup levelTitleGroup;

        [Header("Onboarding")]
        [SerializeField] private RectTransform onboardingHandRect;
        [SerializeField] private GameObject tooltipBubbleRoot;
        [SerializeField] private TMP_Text tooltipText;

        [Header("Screen Fade & Fail Tint")]
        [SerializeField] private Image fadeOverlay;
        [SerializeField] private Image failBlueTintOverlay;

        [Header("Event Channels")]
        [SerializeField] private GameEventInt evStateChanged;
        [SerializeField] private GameEventInt evStarsChanged;
        [SerializeField] private GameEventInt evHintsChanged;
        [SerializeField] private GameEvent evSteepSlopeTooltip;
        [SerializeField] private GameEvent evFirstLampRotated;
        [SerializeField] private GameEvent evTransitionFadeOut;
        [SerializeField] private GameEvent evTransitionFadeIn;

        private GameStateMachine _gsm;
        private ProgressService _progress;
        private int _lastStars = -1;
        private int _lastHints = -1;
        private float _bannerTimer;
        private float _tooltipTimer;
        private float _fadeTargetAlpha;
        private float _failTintTimer;
        private bool _l1RotatedOnce;
        private bool _l2SteepShown;
        private bool _rotatedThisLevel;
        private int _lastLevelIndex = -1;
        private bool _ringsPulsing;
        private bool _dreamGlow;
        private bool _tooltipPersistent;
        private BeamSystem _beamSystem;
        private Camera _cam;
        private RotatableOptic _handTarget;
        private Vector3 _actionBaseScale = Vector3.one;

        private const string TipDragLamp = "Drag around the glowing ring to aim the light";
        private const string TipTapDream = "Tap the moon to start the dream";
        private const string TipMoveWhileWalking = "Lamps still turn while Nell walks";
        private AppFlowState _currentState = AppFlowState.Title;

        public void Configure(
            Canvas staticHud, Canvas dynamicHud,
            RectTransform pauseRect, RectTransform topRightRect, RectTransform actionRect,
            Image[] stars, Sprite starFull, Sprite starEmpty,
            TMP_Text hintTxt, Button hintBtn, Button actionBtn, Image actionIcon, Sprite dreamSpr, Sprite rewindSpr,
            Button pauseBtn, TMP_Text titleTxt, CanvasGroup titleGroup,
            RectTransform handRect, GameObject tooltipRoot, TMP_Text tooltipTxt,
            Image fadeImg, Image failTintImg,
            GameEventInt stateChg, GameEventInt starsChg, GameEventInt hintsChg,
            GameEvent steepSlope, GameEvent firstRotated, GameEvent fadeOut, GameEvent fadeIn)
        {
            staticHudCanvas = staticHud;
            dynamicHudCanvas = dynamicHud;
            pauseBtnRect = pauseRect;
            topRightGroupRect = topRightRect;
            actionBtnRect = actionRect;
            starSlotImages = stars;
            starFullSprite = starFull;
            starEmptySprite = starEmpty;
            hintCountText = hintTxt;
            hintButton = hintBtn;
            dreamOrRewindButton = actionBtn;
            dreamOrRewindIcon = actionIcon;
            dreamSprite = dreamSpr;
            rewindSprite = rewindSpr;
            pauseButton = pauseBtn;
            levelTitleText = titleTxt;
            levelTitleGroup = titleGroup;
            onboardingHandRect = handRect;
            tooltipBubbleRoot = tooltipRoot;
            tooltipText = tooltipTxt;
            fadeOverlay = fadeImg;
            failBlueTintOverlay = failTintImg;
            evStateChanged = stateChg;
            evStarsChanged = starsChg;
            evHintsChanged = hintsChg;
            evSteepSlopeTooltip = steepSlope;
            evFirstLampRotated = firstRotated;
            evTransitionFadeOut = fadeOut;
            evTransitionFadeIn = fadeIn;
        }

        private void Start()
        {
            _gsm = ServiceLocator.Get<GameStateMachine>();
            _progress = ServiceLocator.Get<ProgressService>();
            _beamSystem = ServiceLocator.Get<BeamSystem>();
            if (actionBtnRect != null) _actionBaseScale = actionBtnRect.localScale;
            if (tooltipBubbleRoot != null && tooltipText != null)
            {
                // Bubble wide enough for one line of the onboarding tips, with inner padding.
                var tipRt = (RectTransform)tooltipBubbleRoot.transform;
                tipRt.sizeDelta = new Vector2(Mathf.Max(tipRt.sizeDelta.x, 900f), Mathf.Max(tipRt.sizeDelta.y, 96f));
                tooltipText.margin = new Vector4(28f, 8f, 28f, 8f);
                tooltipText.enableAutoSizing = true;
                tooltipText.fontSizeMin = 24f;
                tooltipText.fontSizeMax = 34f;
                tooltipText.alignment = TextAlignmentOptions.Center;
            }
            if (onboardingHandRect != null)
            {
                // Fingertip (top of the middle finger) sits on the point being demonstrated.
                onboardingHandRect.anchorMin = new Vector2(0.5f, 0.5f);
                onboardingHandRect.anchorMax = new Vector2(0.5f, 0.5f);
                onboardingHandRect.pivot = new Vector2(0.55f, 0.92f);
            }

            if (pauseButton != null) pauseButton.onClick.AddListener(OnPauseClicked);
            if (hintButton != null) hintButton.onClick.AddListener(OnHintClicked);
            if (dreamOrRewindButton != null) dreamOrRewindButton.onClick.AddListener(OnActionClicked);

            if (_progress != null) _progress.SettingsChanged += ApplyHandedness;
            ApplyHandedness();
            SetHudVisible(false);
        }

        private void OnEnable()
        {
            evStateChanged?.Register(OnStateChangedInt);
            evStarsChanged?.Register(OnStarsChanged);
            evHintsChanged?.Register(OnHintsChanged);
            evSteepSlopeTooltip?.Register(OnSteepSlopeTooltip);
            evFirstLampRotated?.Register(OnFirstLampRotated);
            evTransitionFadeOut?.Register(OnFadeOut);
            evTransitionFadeIn?.Register(OnFadeIn);
        }

        private void OnDisable()
        {
            evStateChanged?.Unregister(OnStateChangedInt);
            evStarsChanged?.Unregister(OnStarsChanged);
            evHintsChanged?.Unregister(OnHintsChanged);
            evSteepSlopeTooltip?.Unregister(OnSteepSlopeTooltip);
            evFirstLampRotated?.Unregister(OnFirstLampRotated);
            evTransitionFadeOut?.Unregister(OnFadeOut);
            evTransitionFadeIn?.Unregister(OnFadeIn);
        }

        private void OnDestroy()
        {
            if (_progress != null) _progress.SettingsChanged -= ApplyHandedness;
        }

        private void Update()
        {
            // Fade overlay (0.25 s night navy)
            if (fadeOverlay != null)
            {
                Color c = fadeOverlay.color;
                if (!Mathf.Approximately(c.a, _fadeTargetAlpha))
                {
                    c.a = Mathf.MoveTowards(c.a, _fadeTargetAlpha, Time.unscaledDeltaTime * 4f);
                    fadeOverlay.color = c;
                    fadeOverlay.enabled = c.a > 0.005f;
                }
            }

            // Fail cool blue screen tint (0.3 s)
            if (failBlueTintOverlay != null && _failTintTimer > 0f)
            {
                _failTintTimer -= Time.unscaledDeltaTime;
                Color fc = failBlueTintOverlay.color;
                fc.a = Mathf.Clamp01(_failTintTimer / 0.3f) * 0.25f;
                failBlueTintOverlay.color = fc;
                if (_failTintTimer <= 0f) failBlueTintOverlay.enabled = false;
            }

            // Level name fade-in/out over 1.5 s
            if (levelTitleGroup != null && _bannerTimer > 0f)
            {
                _bannerTimer -= Time.unscaledDeltaTime;
                levelTitleGroup.alpha = _bannerTimer > 0.4f ? 1f : Mathf.Clamp01(_bannerTimer / 0.4f);
            }

            // Tooltip timer (persistent tips stay until their step is done)
            if (tooltipBubbleRoot != null && !_tooltipPersistent && _tooltipTimer > 0f)
            {
                _tooltipTimer -= Time.unscaledDeltaTime;
                if (_tooltipTimer <= 0f) tooltipBubbleRoot.SetActive(false);
            }

            bool reduceMotion = _progress != null && _progress.Settings.reduceMotion;

            // Onboarding hand: the fingertip circles the lamp's gold ring, showing the drag gesture.
            if (onboardingHandRect != null && onboardingHandRect.gameObject.activeSelf)
            {
                if (_handTarget == null) _handTarget = FindHandTarget();
                if (_cam == null) _cam = Camera.main;
                RectTransform parent = onboardingHandRect.parent as RectTransform;
                if (_handTarget != null && _cam != null && parent != null)
                {
                    float t = Time.unscaledTime * (reduceMotion ? 1.2f : 2.4f);
                    float r = _handTarget.TouchRadius * 0.85f;
                    Vector2 world = _handTarget.PivotWorld + new Vector2(Mathf.Cos(t), Mathf.Sin(t)) * r;
                    Vector2 screen = _cam.WorldToScreenPoint(world);
                    if (RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, screen, null, out Vector2 local))
                    {
                        onboardingHandRect.localPosition = local;
                    }
                }
            }

            // Turnable rings breathe while planning until the player turns something in this level.
            bool wantPulse = _currentState == AppFlowState.Plan && !_rotatedThisLevel && _beamSystem != null;
            if (wantPulse)
            {
                float k = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 3.2f);
                var list = _beamSystem.Rotatables;
                for (int i = 0; i < list.Count; i++)
                {
                    if (list[i] != null) list[i].SetAttractPulse(k, !reduceMotion);
                }
                _ringsPulsing = true;
            }
            else if (_ringsPulsing)
            {
                StopRingPulse();
            }

            // Dream button glows (pulses) after the first turn in Level 1, until the walk starts.
            if (actionBtnRect != null)
            {
                if (_dreamGlow && _currentState == AppFlowState.Plan && !reduceMotion)
                {
                    float s = 1f + 0.08f * (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 5f));
                    actionBtnRect.localScale = _actionBaseScale * s;
                }
                else if (actionBtnRect.localScale != _actionBaseScale)
                {
                    actionBtnRect.localScale = _actionBaseScale;
                }
            }
        }

        private void StopRingPulse()
        {
            _ringsPulsing = false;
            if (_beamSystem == null) return;
            var list = _beamSystem.Rotatables;
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i] != null) list[i].ClearAttractPulse();
            }
        }

        private RotatableOptic FindHandTarget()
        {
            if (_beamSystem == null) return null;
            var list = _beamSystem.Rotatables;
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i] != null && list[i].gameObject.activeInHierarchy) return list[i];
            }
            return null;
        }

        private void ShowTip(string text, float seconds)
        {
            if (tooltipBubbleRoot == null || tooltipText == null) return;
            tooltipText.SetText(text);
            tooltipBubbleRoot.SetActive(true);
            _tooltipPersistent = seconds <= 0f;
            _tooltipTimer = seconds;
        }

        private void HideTip()
        {
            if (tooltipBubbleRoot != null) tooltipBubbleRoot.SetActive(false);
            _tooltipPersistent = false;
            _tooltipTimer = 0f;
        }

        private void OnStateChangedInt(int raw)
        {
            AppFlowState next = (AppFlowState)raw;
            bool wasInGameplay = _currentState == AppFlowState.Plan || _currentState == AppFlowState.Walk || _currentState == AppFlowState.Paused;
            _currentState = next;

            bool showHud = next == AppFlowState.Plan || next == AppFlowState.Walk || next == AppFlowState.Failed;
            SetHudVisible(showHud);

            if (next == AppFlowState.Plan)
            {
                if (dreamOrRewindIcon != null && dreamSprite != null) dreamOrRewindIcon.sprite = dreamSprite;
                int lvlNow = _gsm != null ? _gsm.CurrentLevelIndex : 0;
                bool newLevel = lvlNow != _lastLevelIndex;
                _lastLevelIndex = lvlNow;
                if ((!wasInGameplay || newLevel) && _gsm != null && _gsm.CurrentLevelDef != null)
                {
                    _l1RotatedOnce = false;
                    _l2SteepShown = false;
                    _rotatedThisLevel = false;
                    _dreamGlow = false;
                    _handTarget = null;
                    HideTip();
                    if (levelTitleText != null)
                    {
                        levelTitleText.text = $"{_gsm.CurrentLevelDef.levelIndex}. {_gsm.CurrentLevelDef.levelName}";
                    }
                    if (levelTitleGroup != null)
                    {
                        levelTitleGroup.alpha = 1f;
                        _bannerTimer = 1.5f;
                    }
                }
                UpdateOnboarding(AppFlowState.Plan);
            }
            else if (next == AppFlowState.Walk)
            {
                if (dreamOrRewindIcon != null && rewindSprite != null) dreamOrRewindIcon.sprite = rewindSprite;
                UpdateOnboarding(AppFlowState.Walk);
            }
            else if (next == AppFlowState.Failed)
            {
                if (failBlueTintOverlay != null)
                {
                    _failTintTimer = 0.3f;
                    failBlueTintOverlay.enabled = true;
                }
                UpdateOnboarding(AppFlowState.Failed);
            }
            else
            {
                UpdateOnboarding(next);
            }
        }

        // GDD onboarding: L1 hand drags around the lamp until the first turn, then the Dream button glows;
        // L3 hand appears over a lamp during the walk to show lamps can move while she walks.
        private void UpdateOnboarding(AppFlowState state)
        {
            int lvl = _gsm != null ? _gsm.CurrentLevelIndex : 0;
            bool showHand = false;

            if (lvl == 1 && state == AppFlowState.Plan)
            {
                if (!_l1RotatedOnce)
                {
                    showHand = true;
                    ShowTip(TipDragLamp, 0f);
                }
                else if (_dreamGlow)
                {
                    ShowTip(TipTapDream, 0f);
                }
                else if (_tooltipPersistent)
                {
                    HideTip();
                }
            }
            else if (lvl == 3 && state == AppFlowState.Walk && !_rotatedThisLevel)
            {
                showHand = true;
                ShowTip(TipMoveWhileWalking, 3.5f);
            }
            else
            {
                if (state == AppFlowState.Walk) _dreamGlow = false;
                if (_tooltipPersistent) HideTip();
            }

            if (onboardingHandRect != null)
            {
                if (showHand) _handTarget = FindHandTarget(); // re-found in Update if optics register later
                onboardingHandRect.gameObject.SetActive(showHand);
            }
        }

        // Raised on every rotation step of any lamp or mirror.
        private void OnFirstLampRotated()
        {
            _rotatedThisLevel = true;
            int lvl = _gsm != null ? _gsm.CurrentLevelIndex : 0;
            if (lvl == 1 && !_l1RotatedOnce)
            {
                _l1RotatedOnce = true;
                _dreamGlow = true;
                UpdateOnboarding(_currentState);
            }
            else if (lvl == 3 && _currentState == AppFlowState.Walk && onboardingHandRect != null && onboardingHandRect.gameObject.activeSelf)
            {
                onboardingHandRect.gameObject.SetActive(false);
            }
        }

        private void OnSteepSlopeTooltip()
        {
            if (_gsm != null && _gsm.CurrentLevelIndex == 2 && !_l2SteepShown && tooltipBubbleRoot != null && tooltipText != null)
            {
                _l2SteepShown = true;
                ShowTip("Slope over 40\u00b0 is too steep", 2.8f);
            }
        }

        private void OnStarsChanged(int count)
        {
            if (count == _lastStars || starSlotImages == null) return;
            _lastStars = count;
            for (int i = 0; i < starSlotImages.Length; i++)
            {
                if (starSlotImages[i] != null)
                {
                    starSlotImages[i].sprite = i < count ? starFullSprite : starEmptySprite;
                }
            }
        }

        private void OnHintsChanged(int count)
        {
            if (count == _lastHints) return;
            _lastHints = count;
            if (hintCountText != null)
            {
                hintCountText.SetText("{0}", count);
            }
            if (hintButton != null)
            {
                hintButton.interactable = count > 0;
            }
        }

        private void ApplyHandedness()
        {
            bool leftHanded = _progress != null && _progress.Settings.leftHanded;
            // Pause: top-left (mirrored: top-right)
            SetCornerAnchor(pauseBtnRect, !leftHanded, true, 36f, -36f);
            // Stars + Hint: top-right (mirrored: top-left)
            SetCornerAnchor(topRightGroupRect, leftHanded, true, 36f, -36f);
            // Dream/Rewind: bottom-right (mirrored: bottom-left)
            SetCornerAnchor(actionBtnRect, leftHanded, false, 40f, 40f);
        }

        private static void SetCornerAnchor(RectTransform rt, bool isLeft, bool isTop, float padX, float padY)
        {
            if (rt == null) return;
            float ax = isLeft ? 0f : 1f;
            float ay = isTop ? 1f : 0f;
            rt.anchorMin = new Vector2(ax, ay);
            rt.anchorMax = new Vector2(ax, ay);
            rt.pivot = new Vector2(ax, ay);
            rt.anchoredPosition = new Vector2(isLeft ? padX : -padX, padY);
        }

        private void SetHudVisible(bool visible)
        {
            if (staticHudCanvas != null) staticHudCanvas.enabled = visible;
            if (dynamicHudCanvas != null) dynamicHudCanvas.enabled = visible;
            if (visible && _currentState == AppFlowState.Plan && Debug.isDebugBuild) StartCoroutine(LogHudLayoutNextFrame());
        }

        // One log line per level start describing where the HUD actually is on this device
        // (read with: adb logcat -s Unity). Helps diagnose device-only layout problems.
        private System.Collections.IEnumerator LogHudLayoutNextFrame()
        {
            yield return null;
            var sb = new System.Text.StringBuilder(512);
            sb.Append("[HUDDIAG] screen=").Append(Screen.width).Append('x').Append(Screen.height)
              .Append(" safe=").Append(Screen.safeArea)
              .Append(" display=").Append(Display.main.systemWidth).Append('x').Append(Display.main.systemHeight)
              .Append(" rendering=").Append(Display.main.renderingWidth).Append('x').Append(Display.main.renderingHeight)
              .Append(" dpi=").Append(Screen.dpi).Append(" orient=").Append(Screen.orientation);
            AppendCanvas(sb, staticHudCanvas);
            AppendCanvas(sb, dynamicHudCanvas);
            AppendRect(sb, "pause", pauseBtnRect);
            AppendRect(sb, "hint", hintButton != null ? (RectTransform)hintButton.transform : null);
            AppendRect(sb, "dream", actionBtnRect);
            Debug.Log(sb.ToString());
        }

        private static void AppendCanvas(System.Text.StringBuilder sb, Canvas c)
        {
            if (c == null) { sb.Append(" canvas=null"); return; }
            var root = c.transform.childCount > 0 ? c.transform.GetChild(0) as RectTransform : null;
            sb.Append(" | ").Append(c.name).Append(" on=").Append(c.enabled).Append(" active=").Append(c.gameObject.activeInHierarchy)
              .Append(" mode=").Append(c.renderMode).Append(" scale=").Append(c.scaleFactor.ToString("F3"))
              .Append(" size=").Append(((RectTransform)c.transform).rect.size);
            if (root != null) sb.Append(" root=").Append(root.name).Append(" aMin=").Append(root.anchorMin).Append(" aMax=").Append(root.anchorMax);
        }

        private static readonly Vector3[] DiagCorners = new Vector3[4];

        private static void AppendRect(System.Text.StringBuilder sb, string label, RectTransform rt)
        {
            if (rt == null) { sb.Append(" | ").Append(label).Append("=null"); return; }
            rt.GetWorldCorners(DiagCorners);
            var g = rt.GetComponent<Graphic>();
            var cgs = rt.GetComponentsInParent<CanvasGroup>();
            float alpha = 1f;
            for (int i = 0; i < cgs.Length; i++) alpha *= cgs[i].alpha;
            sb.Append(" | ").Append(label).Append(" active=").Append(rt.gameObject.activeInHierarchy)
              .Append(" px=(").Append(DiagCorners[0].x.ToString("F0")).Append(',').Append(DiagCorners[0].y.ToString("F0"))
              .Append(")-(").Append(DiagCorners[2].x.ToString("F0")).Append(',').Append(DiagCorners[2].y.ToString("F0"))
              .Append(") alpha=").Append(alpha.ToString("F2"))
              .Append(" color=").Append(g != null ? g.color.ToString() : "-")
              .Append(" scale=").Append(rt.lossyScale.x.ToString("F3"));
        }

        private void OnFadeOut() => _fadeTargetAlpha = 1f;
        private void OnFadeIn() => _fadeTargetAlpha = 0f;

        private void OnPauseClicked() => _gsm?.OpenPause();
        private void OnHintClicked() => _gsm?.UseHint();
        private void OnActionClicked()
        {
            if (_gsm == null) return;
            if (_gsm.CurrentState == AppFlowState.Plan) _gsm.StartDreamWalk();
            else if (_gsm.CurrentState == AppFlowState.Walk) _gsm.RewindToPlan();
        }
    }
}
