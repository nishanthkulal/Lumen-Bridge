using UnityEngine;

namespace LumenBridge.Platform
{
    /// <summary>
    /// Caps vertical resolution at 1080px on mobile, keeps the 17.8 x 10 safe frame visible
    /// across 16:9, 21:9, and 4:3 tablets, and smoothly pans horizontally in wide scrolling levels.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public sealed class CameraAspectFitter : MonoBehaviour
    {
        public const float BaseOrthoSize = 5.0f;
        public const float TabletOrthoSize = 6.7f;
        public const float SafeFrameWidth = 17.8f;

        private Camera _cam;
        private int _lastWidth;
        private int _lastHeight;
        private bool _isWideLevel;
        private float _minCamX;
        private float _maxCamX;
        private Transform _followTarget;
        private float _winZoomOffset;

        private void Awake()
        {
            _cam = GetComponent<Camera>();
            _cam.orthographic = true;
            CapMobileResolution();
            UpdateProjection();
        }

        public void ConfigureForLevel(bool isWide, float minX, float maxX, Transform target)
        {
            _isWideLevel = isWide;
            _minCamX = minX;
            _maxCamX = maxX;
            _followTarget = target;
            _winZoomOffset = 0f;

            Vector3 pos = transform.position;
            pos.x = _isWideLevel && _followTarget != null ? Mathf.Clamp(_followTarget.position.x, _minCamX, _maxCamX) : 0f;
            pos.y = 0f;
            pos.z = -10f;
            transform.position = pos;
            UpdateProjection();
        }

        public void SetWinZoom(float zoomFraction)
        {
            _winZoomOffset = Mathf.Clamp(zoomFraction, 0f, 0.15f);
            UpdateProjection();
        }

        private void LateUpdate()
        {
            if (Screen.width != _lastWidth || Screen.height != _lastHeight)
            {
                UpdateProjection();
            }

            if (_isWideLevel && _followTarget != null)
            {
                Vector3 pos = transform.position;
                float targetX = Mathf.Clamp(_followTarget.position.x, _minCamX, _maxCamX);
                pos.x = Mathf.Lerp(pos.x, targetX, Time.deltaTime * 4f);
                transform.position = pos;
            }
        }

        private void UpdateProjection()
        {
            if (_cam == null || Screen.height <= 0) return;

            _lastWidth = Screen.width;
            _lastHeight = Screen.height;
            float aspect = (float)Screen.width / Screen.height;

            // Keep 17.8 x 10 safe frame visible on narrow 4:3 tablets (raise size up to 6.7)
            float requiredSizeForWidth = (SafeFrameWidth / aspect) * 0.5f;
            float baseSize = Mathf.Max(BaseOrthoSize, Mathf.Min(TabletOrthoSize, requiredSizeForWidth));
            _cam.orthographicSize = baseSize * (1f - _winZoomOffset);
        }

        // The 1080p cap used to be applied here with Screen.SetResolution. On Android that left
        // Screen.safeArea in native pixels while Screen.width/height were scaled, which pushed the
        // whole safe-area HUD (Pause, Hint, Dream) off-screen. The cap now lives in
        // QualityTierService as a URP render-scale factor, which never touches UI layout.
        private static void CapMobileResolution()
        {
        }
    }
}
