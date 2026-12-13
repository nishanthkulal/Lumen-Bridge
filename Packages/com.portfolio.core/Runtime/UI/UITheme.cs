using UnityEngine;

namespace Portfolio.Core.UI
{
    /// <summary>
    /// Central UI palette tokens matching the GDD visual language.
    /// </summary>
    [CreateAssetMenu(menuName = "LumenBridge/UI Theme", fileName = "UITheme")]
    public sealed class UITheme : ScriptableObject
    {
        public Color nightNavy = new Color(0.0784f, 0.1059f, 0.2275f, 1f);     // #141B3A
        public Color dreamViolet = new Color(0.1647f, 0.1333f, 0.3412f, 1f);   // #2A2257
        public Color moonlight = new Color(0.9098f, 0.9020f, 1.0000f, 1f);     // #E8E6FF
        public Color lampGold = new Color(1.0000f, 0.8235f, 0.4784f, 1f);      // #FFD27A
        public Color starGold = new Color(1.0000f, 0.7882f, 0.3020f, 1f);      // #FFC94D
        public Color wakeRed = new Color(1.0000f, 0.5412f, 0.5412f, 1f);       // #FF8A8A
    }
}
