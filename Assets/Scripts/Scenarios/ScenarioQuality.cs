using UnityEngine;

namespace CoalMineVR.Scenarios
{
    public enum DetailLevel { Low, High }

    /// <summary>
    /// High or Low detail for the 3D parts added by the VR polish work: the three drills in ScenarioMode
    /// and the coal conveyor of Scenario 1. Low has less dust, fewer coal lumps and simpler shapes. It
    /// changes no text, no lamp and no safety content.
    ///
    /// Switch it with the QUALITY button on the first screen of a drill, or in the Editor with the menu
    /// CoalMineVR/VR/Quality. The choice is kept on the device. Objects read it while they are built, so
    /// Scenario 1 shows a new choice the next time it is opened.
    /// </summary>
    public static class ScenarioQuality
    {
        private const string PrefsKey = "CMVR_VrQuality";

        private static DetailLevel? level;

        /// <summary>Used until somebody chooses. Phones start with Low, which suits a mid-range phone.</summary>
        public static DetailLevel DefaultLevel => Application.isMobilePlatform ? DetailLevel.Low : DetailLevel.High;

        /// <summary>For previews and tests: used instead of the saved choice, and never saved. Null switches it off.</summary>
        public static DetailLevel? Temporary { get; set; }

        /// <summary>The level in use. Setting it saves the choice.</summary>
        public static DetailLevel Level
        {
            get
            {
                if (Temporary.HasValue) return Temporary.Value;
                if (!level.HasValue)
                    level = PlayerPrefs.GetInt(PrefsKey, (int)DefaultLevel) == (int)DetailLevel.Low ? DetailLevel.Low : DetailLevel.High;
                return level.Value;
            }
            set
            {
                level = value;
                PlayerPrefs.SetInt(PrefsKey, (int)value);
                PlayerPrefs.Save();
            }
        }

        public static bool IsLow => Level == DetailLevel.Low;

        // What Low changes.
        /// <summary>Share of the dust, sparks and coal lumps that stays.</summary>
        public static float Amount => IsLow ? 0.5f : 1f;

        /// <summary>Sides of a round part. Small parts keep theirs, because fewer would show.</summary>
        public static int Sides(int sides)
        {
            return IsLow && sides > 10 ? Mathf.Max(10, sides * 5 / 8) : sides;
        }
    }
}
