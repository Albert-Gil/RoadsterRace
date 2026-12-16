using NUnit.Framework;
using RoadsterRace.Core.Diagnostics;

namespace RoadsterRace.Tests.EditMode
{
    /// <summary>U1.7.3: 60 is the default; native-max is diagnostic and asks for the display's own maximum.</summary>
    public sealed class RefreshModesTests
    {
        [Test]
        public void SixtyIsTheDefaultTargetAndMode()
        {
            Assert.AreEqual("capped-60", RefreshModes.Capped60);
            Assert.AreEqual(60, RefreshModes.DefaultTarget);
            Assert.AreEqual(60, RefreshModes.TargetFor(RefreshModes.Capped60, 120));
            Assert.AreEqual(60, RefreshModes.TargetFor(null, 120));
        }

        [Test]
        public void NativeMaxFollowsTheDisplayAndNeverDropsBelowSixty()
        {
            Assert.AreEqual(120, RefreshModes.TargetFor(RefreshModes.NativeMax, 120));
            Assert.AreEqual(60, RefreshModes.TargetFor(RefreshModes.NativeMax, 60));
            Assert.AreEqual(60, RefreshModes.TargetFor(RefreshModes.NativeMax, 0));
            Assert.AreEqual(60, RefreshModes.TargetFor(RefreshModes.NativeMax, null));
        }

        [Test]
        public void TheSwitchTogglesBetweenTheTwoModes()
        {
            Assert.AreEqual(RefreshModes.NativeMax, RefreshModes.Next(RefreshModes.Capped60));
            Assert.AreEqual(RefreshModes.Capped60, RefreshModes.Next(RefreshModes.NativeMax));
            Assert.AreEqual(RefreshModes.NativeMax, RefreshModes.Next(null));
            Assert.AreEqual("60", RefreshModes.Label(RefreshModes.Capped60, 60));
            Assert.AreEqual("MAX 120", RefreshModes.Label(RefreshModes.NativeMax, 120));
        }
    }
}
