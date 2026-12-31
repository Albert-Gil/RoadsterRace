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

        // On the web circuitMapPath gives the outline of every circuit; here are every fourth and every fifth point of it.
        public static readonly Venue Fleet = new Venue("san-diego-fleet","San Diego Fleet","EXPERT / 4",737,3,
            "71.4 80.3 74.4 79.6 77.4 78.9 80.3 78.1 83.3 77.4 86.3 76.7 89.2 76 92.2 75.2 95.1 75.2 98.1 75.7 101.1 76.2 104.1 76.7 107.1 76.5 109.8 75.2 112.4 73.8 115 72.4 117.1 70.4 118.1 67.7 118.2 64.6 118.4 61.5 118.5 58.5 118.7 55.4 118.9 52.4 119 49.3 119.2 46.2 119.3 43.2 119.5 40.1 119.6 37 119.8 34 120 30.9 120.1 27.8 120.3 24.8 120.4 21.7 120.6 18.6 120.6 15.6 119.6 12.8 117.4 10.8 114.6 10 111.7 10.6 109 11.9 106.4 13.3 103.7 14.7 100.9 15.9 97.9 16 94.8 15.8 91.8 15.7 88.8 15.5 85.7 15.3 82.8 15.2 80.1 16 77.3 17 74.5 18.1 71.7 19.1 69 20.4 66.6 22 64.1 23.7 62.3 26.1 61.8 29 61.6 32.1 61.5 35.1 61.3 38.2 61.2 41.2 61 44.3 60.9 47.3 60.7 50.4 60.5 53.4 60.4 56.5 60.2 59.6 60.1 62.6 59.9 65.7 59.8 68.7 59.6 71.8 59.4 74.8 59.3 77.9 60.6 80.5 63.2 81.9 66.1 81.6 69 80.9 71.4 80.3");
        public static readonly Venue Lax = new Venue("lax","LAX","EXPERT / 4",1313,4,
            "70 52.8 70 49.9 70 47 70 44 70 41.1 70 38.2 70 35.3 70 32.4 70 29.5 70 26.6 70 23.7 70 20.9 70.2 18.1 71.6 15.7 73.4 13.5 75.3 11.3 77.9 10.1 80.6 10.4 82.9 12.2 84.9 14.2 87 16.2 89.7 17.2 92.5 16.6 94.7 14.6 96.7 12.6 98.9 10.7 101.6 10 104.2 10.9 106.2 13 108.1 15.2 109.7 17.6 110 20.4 110 23.1 110 26 110 28.9 110 31.8 110 34.7 110 37.6 110 40.5 110 43.5 110 46.4 110 49.3 110 52.2 110 55.1 110 58 110 60.9 110 63.8 110 66.8 110 69.7 110 72.6 110 75.5 110 78.4 108.7 81 106.1 82 103.2 82 100.2 82 97.6 81 96.3 78.4 96.3 75.5 96.3 72.6 96.3 69.6 96.3 66.7 96.3 63.8 96.3 60.9 96.3 58 96.3 55 96.3 52.1 96.3 49.2 96.3 46.3 96.3 43.4 96.3 40.5 96.3 37.5 96.3 34.6 96.3 31.7 95.7 28.9 93.3 27.3 90.4 27.2 87.6 27.2 84.9 28.3 83.7 30.8 83.7 33.7 83.7 36.7 83.7 39.6 83.7 42.5 83.7 45.4 83.7 48.3 83.7 51.3 83.7 54.2 83.7 57.1 83.7 60 83.7 62.9 83.7 65.8 83.7 68.8 83.7 71.7 83.7 74.6 83.7 77.5 83 80.3 80.6 81.9 77.7 82 74.8 82 72 81.5 70.2 79.3 70 76.4 70 73.5 70 70.5 70 67.6 70 64.7 70 61.8 70 58.9 70 56 70 53.1 70 52.8");

        // The simple choice of build C (Q301 A). U3.4.4 brings all ten.
        private static readonly Venue[] All = { Newport,Fleet,Lax };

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

        /// <summary>The one that race setup offers after this one.</summary>
        public Venue Next => All[(Array.IndexOf(All,this)+1)%All.Length];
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
