using System;
using UnityEngine;

namespace LumenBridge.Light
{
    public sealed class Mirror : MonoBehaviour, IOptic
    {
        [SerializeField] private Vector2 reflectiveLocalNormal = Vector2.left;
        [SerializeField] private SpriteRenderer flashRenderer;

        public event Action<OpticKind, BeamColor, Vector2> HitFeedback;

        private int _opticId;

        public int OpticId => _opticId != 0 ? _opticId : (_opticId = GetInstanceID());
        public OpticKind Kind => OpticKind.Mirror;
        public BeamColor OpticColor => BeamColor.White;
        public Vector2 MirrorReflectiveDir => ((Vector2)transform.TransformDirection(reflectiveLocalNormal)).normalized;
        public bool HasExitAnchor => false;
        public Vector2 ExitAnchor => transform.position;

        private void Awake()
        {
            _opticId = GetInstanceID();
            if (flashRenderer == null)
            {
                flashRenderer = GetComponent<SpriteRenderer>();
            }
        }

        public void OnBeamHit(BeamColor incomingColor, bool isNewHit)
        {
            if (isNewHit)
            {
                HitFeedback?.Invoke(Kind, incomingColor, transform.position);
            }
        }
    }
}
