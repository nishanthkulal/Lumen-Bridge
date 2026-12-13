using System;
using UnityEngine;

namespace LumenBridge.Level
{
    public enum LevelSetting
    {
        Bedroom = 0,
        Rooftops = 1,
        DreamSky = 2
    }

    [Serializable]
    public struct HintSolutionEntry
    {
        public string opticName;
        public float solutionAngleDeg;
        public float triggerWalkSeconds; // > 0 when hint applies to mid-walk adjustment (e.g. Level 5 / Level 10)
    }

    [CreateAssetMenu(menuName = "LumenBridge/Level Definition", fileName = "Level_01")]
    public sealed class LevelDefinition : ScriptableObject
    {
        public int levelIndex = 1;
        public string levelName = "First Light";
        public LevelSetting setting = LevelSetting.Bedroom;
        public string sceneName = "L01";
        public AudioClip musicClip;
        public HintSolutionEntry[] hintSolutions;
        public bool isWideScrollingLevel;
        public float minCameraX;
        public float maxCameraX;
    }
}
