using UnityEngine;

namespace BaseGame.Core
{
    public enum AgeGroup { NotAsked, Under13, GrownUp }

    /// <summary>
    /// The answer to "What year were you born?", asked once with the name, before the first room. It decides about free
    /// text chat and voice. Only the group is kept, never the year, and only on this device.
    /// </summary>
    public static class AgeAnswer
    {
        private const string Key = "age-group";
        private const int OldestAge = 120;
        private const int ChatAge = 13;

        public static AgeGroup Current => (AgeGroup)PlayerPrefs.GetInt(Key, (int)AgeGroup.NotAsked);

        /// <summary>False for years that cannot be right.</summary>
        public static bool IsPossible(int birthYear, int thisYear) => birthYear <= thisYear && birthYear >= thisYear - OldestAge;

        /// <summary>Reads a typed year. False when it is no year of birth.</summary>
        public static bool IsYear(string typed, int thisYear, out int birthYear)
        {
            birthYear = 0;
            return typed != null && typed.Length == 4 && int.TryParse(typed, out birthYear) && IsPossible(birthYear, thisYear);
        }

        /// <summary>Someone who turns 13 this year may still be 12, so that year counts as under 13.</summary>
        public static AgeGroup GroupOf(int birthYear, int thisYear) => thisYear - birthYear > ChatAge ? AgeGroup.GrownUp : AgeGroup.Under13;

        public static void Save(AgeGroup group)
        {
            PlayerPrefs.SetInt(Key, (int)group);
            PlayerPrefs.Save();
        }

        public static void Forget()
        {
            PlayerPrefs.DeleteKey(Key);
            PlayerPrefs.Save();
        }
    }
}
