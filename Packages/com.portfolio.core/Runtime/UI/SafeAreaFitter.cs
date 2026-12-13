using UnityEngine;

namespace Portfolio.Core.UI
{
    /// <summary>
    /// Resizes a HUD RectTransform to Screen.safeArea and refreshes on screen size or orientation changes.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public sealed class SafeAreaFitter : MonoBehaviour
    {
        private RectTransform _rectTransform;
        private Rect _lastSafeArea;
        private Vector2Int _lastScreenSize;

        private void Awake()
        {
            _rectTransform = GetComponent<RectTransform>();
            ApplySafeArea();
        }

        private void OnEnable()
        {
            ApplySafeArea();
        }

        private void Update()
        {
            if (Screen.safeArea != _lastSafeArea ||
                Screen.width != _lastScreenSize.x ||
                Screen.height != _lastScreenSize.y)
            {
                ApplySafeArea();
            }
        }

        public void ApplySafeArea()
        {
            if (_rectTransform == null)
            {
                _rectTransform = GetComponent<RectTransform>();
            }
            if (_rectTransform == null || Screen.width <= 0 || Screen.height <= 0)
            {
                return;
            }

            Rect safeArea = Screen.safeArea;
            _lastSafeArea = safeArea;
            _lastScreenSize = new Vector2Int(Screen.width, Screen.height);

            Vector2 reference = SafeAreaReferenceSize(safeArea, Screen.width, Screen.height);
            Vector2 anchorMin = new Vector2(safeArea.xMin / reference.x, safeArea.yMin / reference.y);
            Vector2 anchorMax = new Vector2(safeArea.xMax / reference.x, safeArea.yMax / reference.y);

            // Never let the HUD root extend past the screen, whatever the platform reports.
            anchorMin = new Vector2(Mathf.Clamp01(anchorMin.x), Mathf.Clamp01(anchorMin.y));
            anchorMax = new Vector2(Mathf.Clamp01(anchorMax.x), Mathf.Clamp01(anchorMax.y));
            if (anchorMax.x - anchorMin.x < 0.5f || anchorMax.y - anchorMin.y < 0.5f)
            {
                anchorMin = Vector2.zero; // implausible safe area: use the full screen
                anchorMax = Vector2.one;
            }

            _rectTransform.anchorMin = anchorMin;
            _rectTransform.anchorMax = anchorMax;
            _rectTransform.offsetMin = Vector2.zero;
            _rectTransform.offsetMax = Vector2.zero;
        }

        /// <summary>
        /// The pixel space Screen.safeArea is expressed in. Normally Screen.width/height, but on Android
        /// after Screen.SetResolution (or with a scaled surface) it stays in native display pixels.
        /// </summary>
        public static Vector2 SafeAreaReferenceSize(Rect safeArea, int screenW, int screenH)
        {
            bool exceeds = safeArea.xMax > screenW + 1f || safeArea.yMax > screenH + 1f;
            if (!exceeds || Display.main == null)
            {
                return new Vector2(screenW, screenH);
            }

            // Native panel size, oriented to match the current screen orientation.
            int a = Display.main.systemWidth, b = Display.main.systemHeight;
            int nativeLong = Mathf.Max(a, b), nativeShort = Mathf.Min(a, b);
            bool landscape = screenW >= screenH;
            float w = landscape ? nativeLong : nativeShort;
            float h = landscape ? nativeShort : nativeLong;
            if (w < safeArea.xMax || h < safeArea.yMax)
            {
                // Still inconsistent: fall back to the smallest box that contains the safe area.
                w = Mathf.Max(w, safeArea.xMax);
                h = Mathf.Max(h, safeArea.yMax);
            }
            return new Vector2(w, h);
        }
    }
}
