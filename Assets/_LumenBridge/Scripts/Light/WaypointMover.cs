using UnityEngine;

namespace LumenBridge.Light
{
    /// <summary>
    /// Moves a drifting cloud smoothly along a loop of waypoints.
    /// Driven by BeamSystem so there is no per-object Update loop.
    /// </summary>
    public sealed class WaypointMover : MonoBehaviour
    {
        [SerializeField] private Vector2[] localWaypoints = new Vector2[] { new Vector2(-2f, 0f), new Vector2(2f, 0f) };
        [SerializeField] private float speed = 1.4f;
        [SerializeField] private bool pingPong = true;

        private Vector3 _originWorld;
        private float _distanceAlongPath;
        private float _totalLength;
        private bool _initialized;

        public void Configure(Vector2[] waypoints, float moveSpeed, bool usePingPong = true)
        {
            localWaypoints = waypoints;
            speed = Mathf.Max(0.1f, moveSpeed);
            pingPong = usePingPong;
            _originWorld = transform.position;
            _distanceAlongPath = 0f;
            ComputeTotalLength();
            _initialized = true;
        }

        private void Awake()
        {
            _originWorld = transform.position;
            ComputeTotalLength();
            _initialized = true;
        }

        public void ResetPosition()
        {
            if (!_initialized) Awake();
            _distanceAlongPath = 0f;
            if (localWaypoints != null && localWaypoints.Length > 0)
            {
                transform.position = _originWorld + (Vector3)localWaypoints[0];
            }
        }

        public bool Step(float dt)
        {
            if (localWaypoints == null || localWaypoints.Length < 2 || _totalLength <= 0.001f)
            {
                return false;
            }

            _distanceAlongPath += speed * dt;
            float d = pingPong
                ? Mathf.PingPong(_distanceAlongPath, _totalLength)
                : Mathf.Repeat(_distanceAlongPath, _totalLength);

            float acc = 0f;
            for (int i = 0; i < localWaypoints.Length - 1; i++)
            {
                Vector2 a = localWaypoints[i];
                Vector2 b = localWaypoints[i + 1];
                float segLen = Vector2.Distance(a, b);
                if (d <= acc + segLen || i == localWaypoints.Length - 2)
                {
                    float t = segLen > 0.0001f ? Mathf.Clamp01((d - acc) / segLen) : 0f;
                    transform.position = _originWorld + (Vector3)Vector2.Lerp(a, b, t);
                    return true;
                }
                acc += segLen;
            }

            return false;
        }

        private void ComputeTotalLength()
        {
            _totalLength = 0f;
            if (localWaypoints == null || localWaypoints.Length < 2) return;
            for (int i = 0; i < localWaypoints.Length - 1; i++)
            {
                _totalLength += Vector2.Distance(localWaypoints[i], localWaypoints[i + 1]);
            }
        }
    }
}
