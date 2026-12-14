namespace RoadsterRace.Core
{
    /// <summary>
    /// Identity of the engine-free Core assembly (ADR-0012). It references no UnityEngine API and holds
    /// no game logic until the simulation port (NET-02/U2).
    /// </summary>
    public static class CoreInfo
    {
        public const string Name = "RoadsterRace.Core";
    }
}
