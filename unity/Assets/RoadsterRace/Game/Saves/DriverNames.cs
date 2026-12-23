using System.Globalization;
using System.Text;

namespace RoadsterRace.Game.Saves
{
    /// <summary>src/core/driver-name.ts: a driver's name is plain text of at most 18 characters.</summary>
    public static class DriverNames
    {
        public const int Longest = 18;

        public static string Default(int seat) => "Player " + (seat + 1).ToString(CultureInfo.InvariantCulture);

        /// <summary>The name to show and store; the default when nothing is left of it.</summary>
        public static string Clean(string value, int seat)
        {
            string name = Normalize(value);
            return name.Length > 0 ? name : Default(seat);
        }

        /// <summary>
        /// Without control and text-direction characters, with single spaces. While typing, use it with
        /// <see cref="Longest"/> as the field's limit; an empty field may stay empty until it is left.
        /// </summary>
        public static string Normalize(string value)
        {
            var name = new StringBuilder(value.Length);
            int characters = 0;
            bool space = false;
            for (int i = 0; i < value.Length && characters < Longest; i++)
            {
                char c = value[i];
                if (IsRemoved(c)) continue;
                if (IsSpace(c)) { space = true; continue; }
                if (space && name.Length > 0)
                {
                    // Like the web, the cut comes after the trim: a name can end in a space.
                    name.Append(' ');
                    if (++characters == Longest) break;
                }
                space = false;
                name.Append(c);
                characters++;
                // An emoji outside the basic plane is two chars but one character.
                if (char.IsHighSurrogate(c) && i + 1 < value.Length && char.IsLowSurrogate(value[i + 1])) name.Append(value[++i]);
            }
            return name.ToString();
        }

        private static bool IsRemoved(char c) =>
            c <= '\u001f' || c >= '\u007f' && c <= '\u009f' || c >= '\u202a' && c <= '\u202e' || c >= '\u2066' && c <= '\u2069';

        /// <summary>\s in JavaScript, which is not char.IsWhiteSpace.</summary>
        internal static bool IsSpace(char c) =>
            c >= '\t' && c <= '\r' || c == ' ' || c == '\u00a0' || c == '\u1680' || c >= '\u2000' && c <= '\u200a' ||
            c == '\u2028' || c == '\u2029' || c == '\u202f' || c == '\u205f' || c == '\u3000' || c == '\ufeff';
    }
}
