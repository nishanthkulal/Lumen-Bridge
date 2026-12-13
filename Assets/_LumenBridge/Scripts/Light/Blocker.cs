using UnityEngine;

namespace LumenBridge.Light
{
    /// <summary>
    /// Passive opaque blocker (blocks light beams; used on clouds and opaque obstacles).
    /// </summary>
    public sealed class Blocker : MonoBehaviour, IOptic
    {
        private int _opticId;

        public int OpticId => _opticId != 0 ? _opticId : (_opticId = GetInstanceID());
        public OpticKind Kind => OpticKind.Opaque;
        public BeamColor OpticColor => BeamColor.White;
        public Vector2 MirrorReflectiveDir => Vector2.zero;
        public bool HasExitAnchor => false;
        public Vector2 ExitAnchor => transform.position;

        private void Awake()
        {
            _opticId = GetInstanceID();
        }

        public void OnBeamHit(BeamColor incomingColor, bool isNewHit) { }
    }
}
