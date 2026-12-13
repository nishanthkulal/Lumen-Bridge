using UnityEngine;

namespace LumenBridge.Light
{
    public interface IOptic
    {
        int OpticId { get; }
        OpticKind Kind { get; }
        BeamColor OpticColor { get; }
        Vector2 MirrorReflectiveDir { get; }
        bool HasExitAnchor { get; }
        Vector2 ExitAnchor { get; }
        void OnBeamHit(BeamColor incomingColor, bool isNewHit);
    }
}
