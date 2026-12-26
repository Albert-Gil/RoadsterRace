using System;

namespace RoadsterRace.Game.Cameras
{
    /// <summary>Space kept free at the edges of the screen, in points.</summary>
    public readonly struct Insets
    {
        public double Left { get; }
        public double Right { get; }
        public double Top { get; }
        public double Bottom { get; }

        public Insets(double left, double right, double top, double bottom)
        {
            Left = left;
            Right = right;
            Top = top;
            Bottom = bottom;
        }
    }

    /// <summary>
    /// The screen and the rectangle the course is fitted into, in points (web: CSS pixels). The scene is drawn edge to edge;
    /// drawing, preview, countdown and racing share one rectangle, so all of them show the course in the same place.
    /// </summary>
    public readonly struct ScreenArea : IEquatable<ScreenArea>
    {
        /// <summary>A phone's short side, in points.</summary>
        public const double PhoneShortSide = 500;
        // .playground and #course-space in src/style.css; UI_SCALE in src/app/ui-scale.ts.
        private const double ThrustSize = 73.6, RailGap = 4, ReferenceShortSide = 430, MaxScale = 1.6;
        private const double PortraitRailWidth = 650, ShortLandscape = 360, NarrowPortrait = 360, TopBand = 56, HudBand = 52;

        public double Width { get; }
        public double Height { get; }
        public Insets Course { get; }

        public ScreenArea(double width, double height, Insets course)
        {
            Width = width;
            Height = height;
            Course = course;
        }

        public bool Portrait => Width < Height;
        public bool Phone => Math.Min(Width, Height) <= PhoneShortSide;
        /// <summary>Room kept between the road and the rectangle: on phones an off-road touch must stay on the screen.</summary>
        public double Clearance => Phone ? 20 : 6;

        /// <summary>How much larger the controls are: 1 up to a short side of 430 points, 1.6 at most on an iPad.</summary>
        public static double UiScale(double width, double height) => Math.Min(MaxScale, Math.Max(1, Math.Min(width, height) / ReferenceShortSide));

        /// <summary>
        /// The safe insets that iOS gives the same device once it is turned. The camera housing of an iPhone moves from the top to both
        /// sides, and the home indicator takes 34 points upright and 21 on its side. An iPhone with a Home button has no insets, because
        /// the app hides the status bar, and an iPad keeps its own. A wrong guess costs time and nothing else: the real view is then
        /// calculated when the phone turns.
        /// </summary>
        public static Insets Turned(double width, double height, Insets safe)
        {
            if (Math.Min(width, height) > PhoneShortSide) return safe;
            if (height >= width) return safe.Bottom > 0 ? new Insets(safe.Top, safe.Top, 0, 21) : default;
            return safe.Bottom > 0 ? new Insets(0, 0, safe.Left, 34) : default;
        }

        /// <summary>#course-space: the safe area without the control rails, at the sides or, in narrow portrait, above and below.</summary>
        public static ScreenArea WithRails(double width, double height, Insets safe, int players = 1)
        {
            double rail = ThrustSize * UiScale(width, height) + RailGap;
            double left = safe.Left, right = safe.Right, top = safe.Top, bottom = safe.Bottom;
            if (height >= width && width <= PortraitRailWidth)
            {
                top += rail + (players > 2 ? HudBand : 0);
                bottom += rail + (players > 1 && width <= NarrowPortrait ? HudBand : 0);
            }
            else
            {
                left += rail;
                right += rail;
                if (players > 1 && width > height && height <= ShortLandscape) top += TopBand;
            }
            return new ScreenArea(width, height, new Insets(left, right, top, bottom));
        }

        public bool Equals(ScreenArea other) => Width == other.Width && Height == other.Height && Course.Left == other.Course.Left
            && Course.Right == other.Course.Right && Course.Top == other.Course.Top && Course.Bottom == other.Course.Bottom;
        public override bool Equals(object other) => other is ScreenArea area && Equals(area);
        public override int GetHashCode() => (Width, Height, Course.Left, Course.Right, Course.Top, Course.Bottom).GetHashCode();
    }
}
