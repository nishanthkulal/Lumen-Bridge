using UnityEngine;

namespace LumenBridge.Light
{
    public enum BeamColor
    {
        White = 0,
        Ember = 1,
        Leaf = 2,
        Sky = 3
    }

    public enum ColorShape
    {
        None = 0,
        Triangle = 1,
        Circle = 2,
        Square = 3
    }

    public static class BeamColorPalette
    {
        public static readonly Color White = new Color(1.0000f, 0.9647f, 0.8471f, 1f); // #FFF6D8
        public static readonly Color Ember = new Color(1.0000f, 0.3647f, 0.4510f, 1f); // #FF5D73
        public static readonly Color Leaf  = new Color(0.3647f, 0.9490f, 0.6275f, 1f); // #5DF2A0
        public static readonly Color Sky   = new Color(0.3647f, 0.7216f, 1.0000f, 1f); // #5DB8FF
        public static readonly Color GoldSkin = new Color(1.0000f, 0.8235f, 0.4784f, 1f); // #FFD27A

        public static Color ToUnityColor(BeamColor color, bool useGoldSkin = false)
        {
            switch (color)
            {
                case BeamColor.White: return useGoldSkin ? GoldSkin : White;
                case BeamColor.Ember: return Ember;
                case BeamColor.Leaf:  return Leaf;
                case BeamColor.Sky:   return Sky;
                default:              return White;
            }
        }

        public static ColorShape ToShape(BeamColor color)
        {
            switch (color)
            {
                case BeamColor.Ember: return ColorShape.Triangle;
                case BeamColor.Leaf:  return ColorShape.Circle;
                case BeamColor.Sky:   return ColorShape.Square;
                default:              return ColorShape.None;
            }
        }
    }
}
