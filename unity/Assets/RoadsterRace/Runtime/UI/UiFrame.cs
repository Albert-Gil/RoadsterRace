using System;
using UnityEngine;

namespace RoadsterRace.Runtime.UI
{
    /// <summary>The screen a page is laid out for. One point is <see cref="Scale"/> pixels, as in UIKit.</summary>
    public readonly struct UiFrame : IEquatable<UiFrame>
    {
        /// <summary>Text grows with iOS's text size up to the size the approved layouts were checked at.</summary>
        public const float LargestText = 1.35f;

        public readonly Vector2 Screen;
        /// <summary>Pixels from the bottom left, like touches.</summary>
        public readonly Rect Safe;
        /// <summary><see cref="Text"/> is the player's text size (Dynamic Type), 1 for the normal one.</summary>
        public readonly float Scale, Text;

        public UiFrame(Vector2 screen, Rect safe, float scale, float text)
        {
            Screen = screen; Safe = safe; Scale = scale; Text = Mathf.Clamp(text,1,LargestText);
        }

        public bool Landscape => Screen.x > Screen.y;
        public float Width => Screen.x/Scale;
        public float Height => Screen.y/Scale;
        /// <summary>An iPhone SE, or another phone with as little height.</summary>
        public bool Short => Landscape ? Height < 400 : Height < 700;
        public bool Large => Text > 1.2f;

        // The space a page keeps free, inside the safe area (drawPhone in kit.js).
        public float Left => Mathf.Max(16,Safe.xMin/Scale);
        public float Right => Mathf.Max(16,(Screen.x-Safe.xMax)/Scale);
        public float Top => Mathf.Max(12,(Screen.y-Safe.yMax)/Scale);
        public float Bottom => Mathf.Max(Landscape ? 8 : 16,Safe.yMin/Scale);

        /// <summary>A text size that grows with the player's, up to <paramref name="most"/> times.</summary>
        public float Grown(float size, float most = LargestText) => size*Mathf.Min(Text,most);

        public Rect Pixels(Rect points) => new Rect(points.x*Scale,Screen.y-points.yMax*Scale,points.width*Scale,points.height*Scale);

        public bool Equals(UiFrame other) => Screen == other.Screen && Safe == other.Safe && Scale == other.Scale && Text == other.Text;
        public override bool Equals(object other) => other is UiFrame frame && Equals(frame);
        public override int GetHashCode() => (Screen,Safe,Scale,Text).GetHashCode();
    }
}
