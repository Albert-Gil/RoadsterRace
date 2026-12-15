using RoadsterRace.Runtime.Diagnostics;
using UnityEngine;

namespace RoadsterRace.Runtime.Determinism
{
    /// <summary>
    /// Where the U1.6 button and its result sit: between the build text at the top of the safe area and the U1.3 controls at
    /// the bottom, in both orientations. IMGUI coordinates (top-left origin). Pure.
    /// </summary>
    public readonly struct MathProbeLayout
    {
        /// <summary>Height kept free for the build text (BootstrapInfo: four lines), in font sizes.</summary>
        public const float HeaderLines = 6f;

        private const float ResultLines = 4f;

        public MathProbeLayout(Rect safeArea, int screenWidth, int screenHeight)
        {
            var diagnostics = new DiagnosticsOverlayLayout(safeArea, screenWidth, screenHeight);
            ScreenHeight = screenHeight;
            FontSize = diagnostics.FontSize;
            float padding = DiagnosticsOverlayLayout.Padding;
            float top = screenHeight - safeArea.yMax + padding + HeaderLines * FontSize;
            float bottom = diagnostics.Label.yMin - padding;
            float resultHeight = ResultLines * FontSize;
            float buttonHeight = diagnostics.Export.height;
            float start = top + (bottom - top - buttonHeight - padding - resultHeight) / 2f;
            float width = Mathf.Min(safeArea.width - 2f * padding, FontSize * 20f);
            Button = new Rect(safeArea.x + (safeArea.width - width) / 2f, start, width, buttonHeight);
            Result = new Rect(safeArea.x + padding, Button.yMax + padding, safeArea.width - 2f * padding, resultHeight);
        }

        public int ScreenHeight { get; }
        public int FontSize { get; }
        public Rect Button { get; }
        public Rect Result { get; }

        /// <summary>Whether a tap starts and ends on the button (Input System coordinates: bottom-left origin).</summary>
        public bool Tapped(Vector2 start, Vector2 end)
        {
            return Button.Contains(new Vector2(start.x, ScreenHeight - start.y)) && Button.Contains(new Vector2(end.x, ScreenHeight - end.y));
        }
    }
}
