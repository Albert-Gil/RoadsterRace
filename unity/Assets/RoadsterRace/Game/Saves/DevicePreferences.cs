using System;
using System.Globalization;

namespace RoadsterRace.Game.Saves
{
    /// <summary>The player's graphics choice. Ultra has no native tier yet (PAR-142): it draws as High.</summary>
    public enum GraphicsChoice { Auto, Low, Medium, High, Ultra }

    /// <summary>
    /// The choices that belong to this device: graphics, race camera and race zoom. Their texts are those of the web's keys
    /// roadster-race.graphics.v1, roadster.raceCamera and roadster.raceZoomFactor; the web's renderer switch does not exist here.
    /// </summary>
    public static class DevicePreferences
    {
        private static readonly string[] Choices = { "auto", "low", "medium", "high", "ultra" };

        public static GraphicsChoice ParseGraphics(string text) =>
            JsonText.TryParse(text, out object data) && JsonText.Member(data, "choice") is string choice
                ? (GraphicsChoice)Math.Max(0, Array.IndexOf(Choices, choice)) : GraphicsChoice.Auto;

        public static string GraphicsToJson(GraphicsChoice choice) => "{\"choice\":\"" + Choices[(int)choice] + "\"}";

        /// <summary>True for the Follow camera, the default; false for Whole course.</summary>
        public static bool ParseFollow(string text) => text != "course";

        public static string FollowToText(bool follow) => follow ? "follow" : "course";

        /// <summary>The zoom as a factor of each circuit's default view; 1 for anything that is not a positive number.</summary>
        public static double ParseZoom(string text)
        {
            double factor = text == null ? 0 : Number(text);
            return factor > 0 && !double.IsInfinity(factor) ? factor : 1;
        }

        public static string ZoomToText(double factor) => (Math.Floor(factor * 1000 + .5) / 1000).ToString("R", CultureInfo.InvariantCulture);

        /// <summary>Number(text) in JavaScript, for positive numbers; 0 for everything else.</summary>
        private static double Number(string text)
        {
            int from = 0, to = text.Length;
            while (from < to && DriverNames.IsSpace(text[from])) from++;
            while (to > from && DriverNames.IsSpace(text[to - 1])) to--;
            string s = text.Substring(from, to - from);
            if (s.Length > 2 && s[0] == '0' && "xXoObB".IndexOf(s[1]) >= 0)
            {
                int radix = s[1] == 'x' || s[1] == 'X' ? 16 : s[1] == 'o' || s[1] == 'O' ? 8 : 2;
                double value = 0;
                for (int i = 2; i < s.Length; i++)
                {
                    int digit = "0123456789abcdef".IndexOf(char.ToLowerInvariant(s[i]));
                    if (digit < 0 || digit >= radix) return 0;
                    value = value * radix + digit;
                }
                return value;
            }
            int at = 0, digits = 0;
            if (at < s.Length && s[at] == '+') at++;
            for (; at < s.Length && s[at] >= '0' && s[at] <= '9'; at++) digits++;
            if (at < s.Length && s[at] == '.')
                for (at++; at < s.Length && s[at] >= '0' && s[at] <= '9'; at++) digits++;
            if (digits == 0) return 0;
            if (at < s.Length && (s[at] == 'e' || s[at] == 'E'))
            {
                at++;
                if (at < s.Length && (s[at] == '+' || s[at] == '-')) at++;
                int exponent = at;
                while (at < s.Length && s[at] >= '0' && s[at] <= '9') at++;
                if (at == exponent) return 0;
            }
            return at == s.Length ? JsonText.ToDouble(s) : 0;
        }
    }
}
