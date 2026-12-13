using System.Collections.Generic;
using UnityEngine;

namespace LumenBridge.Light
{
    /// <summary>
    /// Pools EdgeCollider2D + PlatformEffector2D objects on the Beam layer.
    /// Reuses a single 2-point List&lt;Vector2&gt; so rebuilding colliders allocates 0 bytes.
    /// </summary>
    public sealed class BeamColliderPool : MonoBehaviour
    {
        [SerializeField] private int initialPoolSize = 32;
        [SerializeField] private float edgeRadius = 0.06f;
        [SerializeField] private float surfaceArc = 160f;

        private readonly List<EdgeCollider2D> _pool = new List<EdgeCollider2D>(64);
        private readonly List<Vector2> _pointsScratch = new List<Vector2>(2) { Vector2.zero, Vector2.right };
        private int _beamLayer = -1;
        private int _activeCount;

        private void Awake()
        {
            EnsureInitialized();
        }

        private void EnsureInitialized()
        {
            if (_beamLayer < 0)
            {
                _beamLayer = LayerMask.NameToLayer("Beam");
                if (_beamLayer < 0) _beamLayer = 0;
            }
            while (_pool.Count < initialPoolSize)
            {
                CreateColliderEntry();
            }
        }

        private EdgeCollider2D CreateColliderEntry()
        {
            GameObject go = new GameObject($"BeamCollider_{_pool.Count}");
            go.transform.SetParent(transform, false);
            go.layer = _beamLayer;

            EdgeCollider2D edge = go.AddComponent<EdgeCollider2D>();
            edge.edgeRadius = edgeRadius;
            edge.usedByEffector = true;

            PlatformEffector2D effector = go.AddComponent<PlatformEffector2D>();
            effector.useOneWay = true;
            effector.useOneWayGrouping = false;
            effector.surfaceArc = surfaceArc;
            effector.rotationalOffset = 0f;
            effector.useColliderMask = false;

            go.SetActive(false);
            _pool.Add(edge);
            return edge;
        }

        public void SyncSegments(BeamSegment[] segments, int segmentCount)
        {
            EnsureInitialized();

            int needed = 0;
            for (int i = 0; i < segmentCount; i++)
            {
                Vector2 a = segments[i].Start;
                Vector2 b = segments[i].End;
                if ((b - a).sqrMagnitude < 0.0025f) continue;

                while (needed >= _pool.Count)
                {
                    CreateColliderEntry();
                }

                EdgeCollider2D col = _pool[needed];
                if (!col.gameObject.activeSelf)
                {
                    col.gameObject.SetActive(true);
                }

                // Slightly raise the walkable top surface or keep at beam center
                _pointsScratch[0] = a;
                _pointsScratch[1] = b;
                col.SetPoints(_pointsScratch);
                needed++;
            }

            for (int i = needed; i < _activeCount && i < _pool.Count; i++)
            {
                if (_pool[i].gameObject.activeSelf)
                {
                    _pool[i].gameObject.SetActive(false);
                }
            }
            _activeCount = needed;
        }

        public void ClearAll()
        {
            for (int i = 0; i < _pool.Count; i++)
            {
                if (_pool[i].gameObject.activeSelf)
                {
                    _pool[i].gameObject.SetActive(false);
                }
            }
            _activeCount = 0;
        }
    }
}
