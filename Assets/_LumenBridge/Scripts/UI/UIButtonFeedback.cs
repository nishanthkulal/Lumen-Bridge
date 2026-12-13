using LumenBridge.Feedback;
using Portfolio.Core;
using UnityEngine;
using UnityEngine.EventSystems;

namespace LumenBridge.UI
{
    /// <summary>
    /// Adds the GDD 0.92 scale press bounce (80 ms) and soft UI tap feedback.
    /// Zero allocations.
    /// </summary>
    public sealed class UIButtonFeedback : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        private Vector3 _baseScale = Vector3.one;
        private float _animTimer;
        private bool _isPressed;
        private FeedbackController _feedback;

        private void Awake()
        {
            _baseScale = transform.localScale;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            _isPressed = true;
            _animTimer = 0.08f;
            transform.localScale = _baseScale * 0.92f;
            if (_feedback == null) _feedback = FindAnyObjectByType<FeedbackController>();
            _feedback?.PlayUiTap();
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            _isPressed = false;
            _animTimer = 0.08f;
            transform.localScale = _baseScale;
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (_isPressed)
            {
                _isPressed = false;
                transform.localScale = _baseScale;
            }
        }

        private void Update()
        {
            if (!_isPressed && _animTimer > 0f)
            {
                _animTimer -= Time.unscaledDeltaTime;
                if (_animTimer <= 0f)
                {
                    transform.localScale = _baseScale;
                }
            }
        }
    }
}
