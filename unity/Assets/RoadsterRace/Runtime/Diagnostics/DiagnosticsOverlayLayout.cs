using UnityEngine;

namespace RoadsterRace.Runtime.Diagnostics
{
    /// <summary>
    /// Where the diagnostics status and its two buttons sit: the bottom of the safe area, buttons at least 80 px tall.
    /// Rects are in IMGUI coordinates (top-left origin), so drawing and touch hit tests use the same numbers. Pure.
    /// </summary>
    public readonly struct DiagnosticsOverlayLayout
    {
        public const float Padding = 12f;
        public const int None = -1;
        public const int ExportButton = 0;
        public const int CopyButton = 1;

        public DiagnosticsOverlayLayout(Rect safeArea, int screenWidth, int screenHeight)
        {
            ScreenHeight = screenHeight;
            // Screen.safeArea starts bottom-left; IMGUI starts top-left.
            var area = new Rect(safeArea.x, screenHeight - safeArea.yMax, safeArea.width, safeArea.height);
            float unit = Mathf.Min(screenWidth, screenHeight);
            FontSize = Mathf.Max(14, Mathf.RoundToInt(unit / 28f));
            float buttonHeight = Mathf.Clamp(unit * 0.11f, 80f, 200f);
            float buttonWidth = (area.width - 3f * Padding) / 2f;
            float top = area.yMax - Padding - buttonHeight;
            Export = new Rect(area.x + Padding, top, buttonWidth, buttonHeight);
            Copy = new Rect(Export.xMax + Padding, top, buttonWidth, buttonHeight);
            float labelHeight = FontSize * 5.5f;
            Label = new Rect(area.x + Padding, top - Padding - labelHeight, area.width - 2f * Padding, labelHeight);
        }

        public int ScreenHeight { get; }
        public int FontSize { get; }
        public Rect Export { get; }
        public Rect Copy { get; }
        public Rect Label { get; }

        /// <summary>The button under a screen position (Input System coordinates: bottom-left origin), or <see cref="None"/>.</summary>
        public int ButtonAt(Vector2 screenPosition)
        {
            var gui = new Vector2(screenPosition.x, ScreenHeight - screenPosition.y);
            if (Export.Contains(gui)) return ExportButton;
            if (Copy.Contains(gui)) return CopyButton;
            return None;
        }

        /// <summary>A tap presses a button when it starts and ends on the same one.</summary>
        public int Tapped(Vector2 startScreenPosition, Vector2 endScreenPosition)
        {
            int start = ButtonAt(startScreenPosition);
            return start == ButtonAt(endScreenPosition) ? start : None;
        }
    }
}
