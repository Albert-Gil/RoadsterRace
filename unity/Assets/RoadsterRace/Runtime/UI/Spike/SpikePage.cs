using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// U3.1.5: UI framework test. This whole folder is deleted in U3.2.5.
namespace RoadsterRace.Runtime.UI.Spike
{
    public enum SpikeKind { Header, Text, Card, Segment, Swatch, Field, Button, Primary, Pad }

    /// <summary>One thing on a page: what it shows, what a screen reader says and what it does. Both frameworks draw the same items.</summary>
    public sealed class SpikeItem
    {
        public SpikeKind Kind;
        public string Text = "", Detail = "";
        /// <summary>What a screen reader says, if not <see cref="Text"/>.</summary>
        public string Spoken;
        /// <summary>The live part: a field's text, or what a label says now.</summary>
        public Func<string> Value;
        public Color Color;
        public Func<bool> Selected, Enabled;
        public Action Press;
        public Action<string> Type;

        // Set by the screen that draws the item.
        /// <summary>Where it is now, in screen pixels from the bottom left.</summary>
        public Func<Rect> Frame;
        public Action Reveal;

        public string Label => Spoken ?? Text;
        public bool IsSelected => Selected != null && Selected();
        public bool IsEnabled => Enabled == null || Enabled();
        public bool IsButton => Kind >= SpikeKind.Card && Kind != SpikeKind.Field;
        /// <summary>The narrowest it may get at the normal text size, in points.</summary>
        public float Narrowest => Kind == SpikeKind.Card ? 150 : Kind == SpikeKind.Segment && Text.Length > 1 ? 88 : 44;
    }

    public sealed class SpikeSection
    {
        public string Title, Note = "";
        public readonly List<SpikeItem> Items = new List<SpikeItem>();
    }

    public enum SpikeLayout { List, Panel, Race }

    public sealed class SpikePage
    {
        public SpikeLayout Layout;
        public SpikeItem Title;
        /// <summary>List: beside the title. Race: Pause.</summary>
        public SpikeItem Corner;
        public readonly List<SpikeSection> Sections = new List<SpikeSection>();
        /// <summary>List: the summary and the main button under the list. Panel: its buttons. Race: time, lap, place, Thrust, Hop.</summary>
        public readonly List<SpikeItem> Footer = new List<SpikeItem>();
        public Color Paint = Color.white;

        /// <summary>In reading order.</summary>
        public IEnumerable<SpikeItem> Items
        {
            get
            {
                if (Title != null) yield return Title;
                if (Corner != null) yield return Corner;
                foreach (var section in Sections)
                    foreach (var item in section.Items) yield return item;
                foreach (var item in Footer) yield return item;
            }
        }
    }

    /// <summary>The screen a page is laid out for. One point is <see cref="Scale"/> pixels, as in UIKit.</summary>
    public readonly struct SpikeFrame : IEquatable<SpikeFrame>
    {
        public readonly Vector2 Screen;
        /// <summary>Pixels from the bottom left, like the pads.</summary>
        public readonly Rect Safe, Thrust, Hop;
        /// <summary><see cref="Text"/> is the player's text size (Dynamic Type), 1 for the normal one.</summary>
        public readonly float Scale, Text;

        public SpikeFrame(Vector2 screen, Rect safe, float scale, float text, Rect thrust, Rect hop)
        {
            Screen = screen; Safe = safe; Scale = scale; Text = text; Thrust = thrust; Hop = hop;
        }

        public bool Landscape => Screen.x > Screen.y;
        public float Width => Screen.x/Scale;
        public float Height => Screen.y/Scale;
        public float Left => Safe.xMin/Scale;
        public float Right => (Screen.x-Safe.xMax)/Scale;
        public float Top => (Screen.y-Safe.yMax)/Scale;
        public float Bottom => Safe.yMin/Scale;

        /// <summary>Points from the top left.</summary>
        public Rect Points(Rect pixels) => new Rect(pixels.x/Scale,(Screen.y-pixels.yMax)/Scale,pixels.width/Scale,pixels.height/Scale);
        public Rect Pixels(Rect points) => new Rect(points.x*Scale,Screen.y-points.yMax*Scale,points.width*Scale,points.height*Scale);

        /// <summary>How many equal columns fit without squeezing the text.</summary>
        public int Columns(SpikeSection section)
        {
            float width = Width-Left-Right-2*SpikeStyle.Margin, narrowest = section.Items[0].Narrowest;
            foreach (var item in section.Items) narrowest = Mathf.Max(narrowest,item.Narrowest);
            if (section.Items[0].Kind != SpikeKind.Swatch) narrowest = Mathf.Max(44,narrowest*Text);
            int most = section.Items[0].Kind == SpikeKind.Card ? 4 : section.Items.Count;
            return Mathf.Clamp((int)((width+SpikeStyle.Gap)/(narrowest+SpikeStyle.Gap)),1,most);
        }

        public bool Equals(SpikeFrame other) => Screen == other.Screen && Safe == other.Safe && Scale == other.Scale && Text == other.Text
            && Thrust == other.Thrust && Hop == other.Hop;
        public override bool Equals(object other) => other is SpikeFrame frame && Equals(frame);
        public override int GetHashCode() => Screen.GetHashCode();
    }

    /// <summary>
    /// The web's colours and sizes (themes.ts, style.css), once for both frameworks. Sizes are points. The web's thin whites over
    /// the page are given as the opaque result, because Unity blends in linear light and would show them lighter.
    /// </summary>
    public static class SpikeStyle
    {
        public const float Margin = 16, Gap = 8, Target = 44, Main = 48, Radius = 10;
        public const float TitleSize = 22, HeadingSize = 13, NoteSize = 12, NameSize = 17, DetailSize = 11, ButtonSize = 14, FieldSize = 16;

        public static readonly Color Surface = Hex(0x111820), Panel = Hex(0x0c1118), Text = Hex(0xf4f5f6), Muted = Hex(0xa9b4be),
            Accent = Hex(0xf0444b), Fill = Hex(0xd9303a), Line = Hex(0x262d34), Soft = Hex(0x1c232a), Chosen = Hex(0x3e2129),
            Track = new Color(1,1,1,.16f), Glass = new Color(.047f,.067f,.094f,.95f);

        public static Color Hex(int rgb) => new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255);

        /// <summary>A pad while it recharges: 62% of its colour on near black.</summary>
        public static Color Dim(Color paint) => Color.Lerp(Hex(0x05080b),paint,.62f);
        public static Color Ink(Color fill) => .2126f*fill.r+.7152f*fill.g+.0722f*fill.b > .42f ? Hex(0x0c1118) : Color.white;
    }

    /// <summary>What the race page shows this frame.</summary>
    public struct SpikeHud
    {
        public double Time;
        public int Lap, Laps, Place, Cars, Countdown;
        public Pad Thrust, Hop;

        public struct Pad
        {
            /// <summary>0 to 1; 1 is ready.</summary>
            public float Charge;
            public bool Held;
            public string Status;
        }
    }

    /// <summary>One UI framework. It draws the page and reports menu touches through the items; it never handles a pad.</summary>
    public interface ISpikeScreen : IDisposable
    {
        string Name { get; }
        /// <summary>How far the list is scrolled, in points.</summary>
        float Scroll { get; }
        void Show(SpikePage page, SpikeFrame frame);
        /// <summary>After a choice, or when something became available.</summary>
        void Refresh();
        /// <summary>Every frame while the race page shows.</summary>
        void Draw(in SpikeHud hud);
    }

    /// <summary>Text for the race page without creating strings.</summary>
    public static class SpikeText
    {
        // Made at once, so that a race creates none.
        private static readonly string[] Tenths = Enumerable.Range(0,101).Select(t => t/10 + "." + t%10 + "s").ToArray();

        private static readonly string[] Parts = Enumerable.Range(0,100).Select(n => n/10 + "/" + n%10).ToArray();

        /// <summary>"3/4", from a table; both below 10.</summary>
        public static string Of(int part, int whole) => Parts[part*10+whole];

        /// <summary>mm:ss.hh, rounded to the shown hundredth as on the web; 8 characters.</summary>
        public static void Time(double seconds, char[] into)
        {
            int cs = Math.Max(0,(int)Math.Floor(seconds*100+.5)), minutes = cs/6000%100;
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

        /// <summary>"3.2s", from a table.</summary>
        public static string Left(double seconds) => Tenths[Mathf.Clamp((int)Math.Floor(seconds*10+.5),0,100)];
    }
}
