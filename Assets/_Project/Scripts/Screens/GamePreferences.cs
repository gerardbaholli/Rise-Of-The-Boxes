using UnityEngine;

namespace RiseOfTheBoxes.Monolith
{
    /// <summary>What the player chooses once and finds again the next time. Kept in PlayerPrefs, next to the best score.</summary>
    public static class GamePreferences
    {
        private const string MusicKey = "rotb.music";
        private const string EffectsKey = "rotb.fx";
        private const string QualityKey = "rotb.quality";
        private const string TaughtKey = "rotb.taught";

        /// <summary>From 0 to 100.</summary>
        public static int MusicVolume
        {
            get => PlayerPrefs.GetInt(MusicKey, 50);
            set => PlayerPrefs.SetInt(MusicKey, Mathf.Clamp(value, 0, 100));
        }

        /// <summary>From 0 to 100.</summary>
        public static int EffectsVolume
        {
            get => PlayerPrefs.GetInt(EffectsKey, 70);
            set => PlayerPrefs.SetInt(EffectsKey, Mathf.Clamp(value, 0, 100));
        }

        /// <summary>Index of the quality level of the project. Without a choice of the player it is the one already in use.</summary>
        public static int Quality
        {
            get => Mathf.Clamp(PlayerPrefs.GetInt(QualityKey, QualitySettings.GetQualityLevel()), 0, QualitySettings.names.Length - 1);
            set => PlayerPrefs.SetInt(QualityKey, value);
        }

        public static bool HasSeenTutorial
        {
            get => PlayerPrefs.GetInt(TaughtKey, 0) != 0;
            set => PlayerPrefs.SetInt(TaughtKey, value ? 1 : 0);
        }

        public static void Save() => PlayerPrefs.Save();
    }
}
