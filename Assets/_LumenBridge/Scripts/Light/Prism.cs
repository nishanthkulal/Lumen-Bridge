using System;
using UnityEngine;

namespace LumenBridge.Light
{
    public sealed class Prism : MonoBehaviour, IOptic
    {
        public event Action<OpticKind, BeamColor, Vector2> HitFeedback;

        private int _opticId;

        public int OpticId => _opticId != 0 ? _opticId : (_opticId = GetInstanceID());
        public OpticKind Kind => OpticKind.Prism;
        public BeamColor OpticColor => BeamColor.White;
        public Vector2 MirrorReflectiveDir => Vector2.zero;
        public bool HasExitAnchor => true;
        public Vector2 ExitAnchor => transform.position;

        private void Awake()
        {
            _opticId = GetInstanceID();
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
