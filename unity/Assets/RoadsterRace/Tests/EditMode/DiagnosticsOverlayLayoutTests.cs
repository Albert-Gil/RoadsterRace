using NUnit.Framework;
using RoadsterRace.Runtime.Diagnostics;
using UnityEngine;

namespace RoadsterRace.Tests.EditMode
{
    /// <summary>The buttons sit inside the safe area, are large enough to tap, and touch positions map onto them.</summary>
    public sealed class DiagnosticsOverlayLayoutTests
    {
        // iPhone 16 Pro Max at native resolution: portrait 1320 × 2868, safe area below the Dynamic Island and above the home bar.
        private static readonly Rect PortraitSafe = new Rect(0, 102, 1320, 2868 - 102 - 186);
        private static readonly Rect LandscapeSafe = new Rect(186, 63, 2868 - 2 * 186, 1320 - 63);

        private static void AssertInside(Rect outer, Rect inner, string name)
        {
            Assert.IsTrue(inner.xMin >= outer.xMin && inner.xMax <= outer.xMax && inner.yMin >= outer.yMin && inner.yMax <= outer.yMax,
                $"{name} {inner} is outside {outer}");
        }

        [TestCase(1320, 2868, true)]
        [TestCase(2868, 1320, false)]
        public void ButtonsAreInsideTheSafeAreaLargeAndApart(int width, int height, bool portrait)
        {
            Rect safe = portrait ? PortraitSafe : LandscapeSafe;
            var layout = new DiagnosticsOverlayLayout(safe, width, height);
            var guiSafe = new Rect(safe.x, height - safe.yMax, safe.width, safe.height);

            AssertInside(guiSafe, layout.Export, "Export");
            AssertInside(guiSafe, layout.Copy, "Copy");
            AssertInside(guiSafe, layout.Label, "Label");
            Assert.IsFalse(layout.Export.Overlaps(layout.Copy));
            Assert.IsFalse(layout.Label.Overlaps(layout.Export));
            Assert.GreaterOrEqual(layout.Export.height, 132f, "44 pt at 3x");
            Assert.GreaterOrEqual(layout.Export.width, 132f);
            Assert.AreEqual(layout.Export.size, layout.Copy.size);
            Assert.Less(layout.Export.center.y, height, "near the bottom");
            Assert.Greater(layout.Export.center.y, height / 2f);
        }

        [Test]
        public void TouchPositionsUseABottomLeftOriginAndMapOntoTheButtons()
        {
            var layout = new DiagnosticsOverlayLayout(PortraitSafe, 1320, 2868);
            Vector2 export = new Vector2(layout.Export.center.x, 2868 - layout.Export.center.y);
            Vector2 copy = new Vector2(layout.Copy.center.x, 2868 - layout.Copy.center.y);

            Assert.AreEqual(DiagnosticsOverlayLayout.ExportButton, layout.ButtonAt(export));
            Assert.AreEqual(DiagnosticsOverlayLayout.CopyButton, layout.ButtonAt(copy));
            Assert.AreEqual(DiagnosticsOverlayLayout.None, layout.ButtonAt(new Vector2(660, 2000)), "the top of the screen");
            // The same point read without flipping y would land at the top of the screen, on no button.
            Assert.AreEqual(DiagnosticsOverlayLayout.None, layout.ButtonAt(new Vector2(layout.Export.center.x, layout.Export.center.y)));
        }

        [Test]
        public void ATapMustStartAndEndOnTheSameButton()
        {
            var layout = new DiagnosticsOverlayLayout(PortraitSafe, 1320, 2868);
            Vector2 export = new Vector2(layout.Export.center.x, 2868 - layout.Export.center.y);
            Vector2 copy = new Vector2(layout.Copy.center.x, 2868 - layout.Copy.center.y);
            Vector2 elsewhere = new Vector2(660, 2000);

            Assert.AreEqual(DiagnosticsOverlayLayout.ExportButton, layout.Tapped(export, export + new Vector2(5, -5)));
            Assert.AreEqual(DiagnosticsOverlayLayout.CopyButton, layout.Tapped(copy, copy));
            Assert.AreEqual(DiagnosticsOverlayLayout.None, layout.Tapped(export, copy), "slid to the other button");
            Assert.AreEqual(DiagnosticsOverlayLayout.None, layout.Tapped(export, elsewhere), "slid off");
            Assert.AreEqual(DiagnosticsOverlayLayout.None, layout.Tapped(elsewhere, export), "slid on");
        }

        [Test]
        public void SmallScreensKeepTheMinimumButtonHeight()
        {
            var layout = new DiagnosticsOverlayLayout(new Rect(0, 0, 320, 568), 320, 568);
            Assert.AreEqual(80f, layout.Export.height);
            Assert.GreaterOrEqual(layout.FontSize, 14);
        }
    }
}
