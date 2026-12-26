using NUnit.Framework;
using RoadsterRace.Game.Saves;
using RoadsterRace.Runtime;

namespace RoadsterRace.Tests.PlayMode
{
    /// <summary>
    /// No test reads or writes the choices of the person at this PC: without a folder they last until the scene closes. A test about
    /// saves names a folder of its own.
    /// </summary>
    [SetUpFixture]
    public sealed class NoSaves
    {
        internal static readonly SaveFolder None = new SaveFolder(null);

        [OneTimeSetUp]
        public void Open() => BootstrapInfo.Saves = None;

        [OneTimeTearDown]
        public void Close() => BootstrapInfo.Saves = null;
    }
}
