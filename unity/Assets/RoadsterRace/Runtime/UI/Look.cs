using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace RoadsterRace.Runtime.UI
{
    /// <summary>
    /// The one style of the app (UX-14.1 to 14.3 and 14.8): colours, type and sizes from docs/plans/pending/ux-14-layouts/kit.css.
    /// Red means go, white means chosen or first, steel means available. Sizes are points.
    /// </summary>
    public static class Look
    {
        public const float Gap = 8, Edge = 16, Slant = .21f, Target = 44, Choice = 48, Plate = 56, Main = 68;
        public const float Caption = 13, Body = 16, PlateText = 20, Head = 28, Title = 38;

        public static readonly Color Night = Hex(0x0b1016), Panel = Hex(0x131b24), Steel = Hex(0x202b36), SteelHigh = Hex(0x334250), Line = Hex(0x3b4855),
            Text = Hex(0xf4f5f6), Muted = Hex(0xb6c0ca), Soft = Hex(0xdfe5ea), Red = Hex(0xd9303a), RedDeep = Hex(0xa9222b), White = Hex(0xf4f5f6), Ink = Hex(0x0b1016),
            InkSoft = Hex(0x3c4752), Gold = Hex(0xf1be37), Off = Hex(0x161e27), OffText = Hex(0x76828e);

        private static Font _regular, _semi, _display;
        public static FontDefinition Regular => FontDefinition.FromFont(_regular ? _regular : _regular = Resources.Load<Font>("UI/Barlow-Regular"));
        public static FontDefinition Semi => FontDefinition.FromFont(_semi ? _semi : _semi = Resources.Load<Font>("Newport/Barlow-SemiBold"));
        /// <summary>Barlow Condensed Bold Italic: names, titles and numbers.</summary>
        public static FontDefinition Display => FontDefinition.FromFont(_display ? _display : _display = Resources.Load<Font>("UI/BarlowCondensed-BoldItalic"));

        public static Color Hex(int rgb) => new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255);

        /// <summary>
        /// Night over a picture. Unity blends in linear light, where the same share of a dark colour looks much weaker than in the
        /// mockup; this share looks the same.
        /// </summary>
        public static Color Dark(float share) => new Color(Night.r,Night.g,Night.b,1-Mathf.Pow(1-share,2.2f));

        /// <summary>White over a colour of this brightness (0 to 1, as seen), for the same reason.</summary>
        public static Color Light(float share, float over)
        {
            float below = Mathf.GammaToLinearSpace(over), seen = Mathf.GammaToLinearSpace(over+share*(1-over));
            return new Color(1,1,1,(seen-below)/(1-below));
        }

        /// <summary>A mix as the eye sees it, like CSS color-mix in sRGB.</summary>
        public static Color Mix(Color a, Color b, float share) => new Color(a.r+(b.r-a.r)*share,a.g+(b.g-a.g)*share,a.b+(b.b-a.b)*share,1);
    }

    /// <summary>One of the paints a driver can choose. Id is the stored name (RacePreferences), Picture the file of its car.</summary>
    public sealed class Paint
    {
        public static readonly IReadOnlyList<Paint> All = new[]
        {
            new Paint("glacier","Stainless steel gray","steel",0xaeb4b8,0x0b1016), new Paint("crimson","Crimson","crimson",0xd51f35,0xffffff),
            new Paint("cobalt","Cobalt blue","cobalt",0x3b79e6,0x0b1016), new Paint("solar","Solar yellow","solar",0xf1be37,0x0b1016),
            new Paint("verdant","Verdant green","verdant",0x45a77b,0x0b1016), new Paint("ultraviolet","Ultraviolet","ultraviolet",0xa477e5,0x0b1016),
        };

        public readonly string Id, Name, Picture;
        public readonly Color Color, On;

        private Paint(string id, string name, string picture, int color, int on)
        {
            Id = id; Name = name; Picture = picture; Color = Look.Hex(color); On = Look.Hex(on);
        }

        /// <summary>The steel car for a paint this version does not have yet, such as a reward from a later one.</summary>
        public static Paint Of(string id)
        {
            foreach (var paint in All) if (paint.Id == id) return paint;
            return All[0];
        }
    }

    /// <summary>What a menu says about a circuit: name, class and length from src/content/circuits.ts, the outline of its map from the web.</summary>
    public sealed class Venue
    {
        public static readonly Venue Newport = new Venue("coastal-launch","Newport Island","CLUB / 2",351,1,
            "67.2 82 72.3 82 77.4 82 82.4 82 87.5 82 92.6 82 97.7 82 102.8 82 104.1 81.9 109.1 81.4 114.1 80.8 119.1 80.3 124.1 79.8 129 79.2 134 78.7 139 78.1 143.6 76.2 147.1 72.7 149.5 69 151.3 64.3 151 59.2 148.6 54.8 145 51.4 141.5 48.3 137.3 46.2 132.5 45.7 127.5 45.7 122.5 45.7 117.5 45.7 112.6 44.7 108.5 41.9 105.7 37.8 104.7 32.9 104.7 27.8 104.5 22.7 102.6 18.1 99.1 14.6 94.6 12.6 90.1 11.2 85.5 10 80.6 10.4 75.7 11.8 70.9 13.1 66 14.5 61.2 15.9 57.6 16.9 54.3 18.5 50 20.7 45.6 22.8 41.3 25 37.1 27.3 34 30.8 32.2 35.2 30.9 39.8 29.6 44.4 28.5 49.1 29 54 30.9 58.7 32.8 63.4 34.8 68.1 36.7 72.9 39.2 77.3 43 80.4 47.8 81.9 52.7 82 57.5 82 62.4 82 67.2 82");

        private static readonly Venue[] All = { Newport };

        public readonly string Id, Name, Class;
        public readonly int Metres;
        /// <summary>phoneDrawingSectors on the web; 1 when the circuit has none.</summary>
        public readonly int Sectors;
        /// <summary>The lap from the start line on, y down.</summary>
        public readonly Vector2[] Outline;

        private Venue(string id, string name, string grade, int metres, int sectors, string outline)
        {
            Id = id; Name = name; Class = grade; Metres = metres; Sectors = sectors;
            var numbers = outline.Split(' ');
            Outline = new Vector2[numbers.Length/2];
            for (int i = 0; i < Outline.Length; i++) Outline[i] = new Vector2(Number(numbers[2*i]),Number(numbers[2*i+1]));
        }

        private static float Number(string text) => float.Parse(text,System.Globalization.CultureInfo.InvariantCulture);
        /// <summary>Newport Island for a circuit that this version does not have.</summary>
        public static Venue Of(string id)
        {
            foreach (var venue in All) if (venue.Id == id) return venue;
            return Newport;
        }

        public string Facts => Class + " · " + Metres + " m";
        public string Spoken => Name + ", " + Class.Replace(" /","") + ", " + Metres + " metres";
    }

    /// <summary>A driver in the race. The CPU drivers' names and paints are the web's.</summary>
    public readonly struct Racer
    {
        public readonly string Name;
        public readonly Paint Paint;
        public readonly bool Cpu;
        public Racer(string name, string paint, bool cpu) { Name = name; Paint = Paint.Of(paint); Cpu = cpu; }
    }

    /// <summary>Texts that change while racing, made once so that a racing frame creates none (Q216 A).</summary>
    public static class Words
    {
        private static readonly string[] Seconds = Table(1001,t => t/10 + "." + t%10 + " s"), Crashes = Table(601,t => "Crashed · +" + t/10 + "." + t%10 + " s"),
            Ghosts = Table(51,t => "Ghost start · " + t/10 + "." + t%10 + " s"), Numbers = Table(100,n => n.ToString()), Shares = Table(10,n => "/" + n),
            // What a screen reader says while racing. Twenty minutes are far more than six laps take.
            Clock = Table(1200,Minutes), Parts = Table(100,i => i%10 + " of " + i/10), Starts = Table(4,n => "Starts in " + n);

        private static string Minutes(int seconds)
        {
            int whole = seconds/60, rest = seconds%60;
            string minutes = whole + (whole == 1 ? " minute" : " minutes"), left = rest + (rest == 1 ? " second" : " seconds");
            return whole == 0 ? left : rest == 0 ? minutes : minutes + " " + left;
        }

        private static string[] Table(int count, Func<int,string> text)
        {
            var table = new string[count];
            for (int i = 0; i < count; i++) table[i] = text(i);
            return table;
        }

        private static int Tenths(double seconds, string[] table) => Math.Min(table.Length-1,Math.Max(0,(int)Math.Floor(seconds*10+.5)));
        /// <summary>"2.3 s"</summary>
        public static string Left(double seconds) => Seconds[Tenths(seconds,Seconds)];
        public static string Crashed(double penalty) => Crashes[Tenths(penalty,Crashes)];
        public static string Ghost(double seconds) => Ghosts[Tenths(seconds,Ghosts)];
        public static string Number(int value) => Numbers[Math.Min(99,Math.Max(0,value))];
        /// <summary>"/4"</summary>
        public static string Of(int whole) => Shares[Math.Min(9,Math.Max(0,whole))];
        /// <summary>"1 of 6", for one digit each</summary>
        public static string Part(int part, int whole) => Parts[Math.Min(9,Math.Max(0,whole))*10+Math.Min(9,Math.Max(0,part))];
        /// <summary>"Starts in 3"</summary>
        public static string StartsIn(int seconds) => Starts[Math.Min(3,Math.Max(0,seconds))];
        /// <summary>"1 minute 5 seconds": the whole seconds of what <see cref="Time(double, char[])"/> shows.</summary>
        public static string Spoken(double seconds)
        {
            int whole = Hundredths(seconds)/100;
            return whole < Clock.Length ? Clock[whole] : "Over 20 minutes";
        }
        private static int Hundredths(double seconds) => Math.Max(0,(int)Math.Floor(seconds*100+.5));
        private static readonly string[] Corners = { "bottom left","bottom right","top right","top left" };
        /// <summary>Where a player sits around the phone.</summary>
        public static string Corner(int seat) => Corners[seat];
        public static string Laps(int laps) => laps + (laps == 1 ? " lap" : " laps");
        public static string Place(int rank) => rank + (rank == 1 ? "st" : rank == 2 ? "nd" : rank == 3 ? "rd" : "th");

        /// <summary>mm:ss.hh, rounded to the shown hundredth as on the web (formatTime); 8 characters.</summary>
        public static void Time(double seconds, char[] into)
        {
            int cs = Hundredths(seconds), minutes = cs/6000%100;
            into[0] = (char)('0'+minutes/10); into[1] = (char)('0'+minutes%10); into[2] = ':';
            into[3] = (char)('0'+cs%6000/1000); into[4] = (char)('0'+cs%1000/100); into[5] = '.';
            into[6] = (char)('0'+cs%100/10); into[7] = (char)('0'+cs%10);
        }

        public static string Time(double seconds)
        {
            var text = new char[8];
            Time(seconds,text);
            return new string(text);
        }
    }
}
