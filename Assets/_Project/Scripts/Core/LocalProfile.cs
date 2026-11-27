using UnityEngine;

namespace Spy.Core
{
    /// <summary>The local player's saved preferences.</summary>
    public static class LocalProfile
    {
        public const int MaxNameLength = 16;
        const string NameKey = "player_name";

        public static string Name
        {
            get
            {
                var n = PlayerPrefs.GetString(NameKey, "");
                return string.IsNullOrWhiteSpace(n) ? $"Agent{Random.Range(100, 1000)}" : n;
            }
            set
            {
                PlayerPrefs.SetString(NameKey, Sanitize(value));
                PlayerPrefs.Save();
            }
        }

        /// <summary>Trims, strips control/markup characters and caps length. Used on both client and host.</summary>
        public static string Sanitize(string name)
        {
            if (string.IsNullOrEmpty(name)) return "";
            var sb = new System.Text.StringBuilder(MaxNameLength);
            foreach (var c in name.Trim())
            {
                if (char.IsControl(c) || c == '<' || c == '>') continue;
                sb.Append(c);
                if (sb.Length >= MaxNameLength) break;
            }
            return sb.ToString().Trim();
        }
    }
}
