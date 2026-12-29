using System.Collections.Generic;

namespace RoadsterRace.Game.Tournaments
{
    /// <summary>
    /// The version of every circuit in this app. A saved tournament goes on only with the circuits it was started on, and Home asks
    /// before any circuit is read. A test compares this list with the circuits themselves.
    /// </summary>
    public static class CircuitVersions
    {
        private static readonly Dictionary<string, int> Versions = new Dictionary<string, int>
        {
            ["coastal-launch"] = 8, ["orbital-launchyard"] = 12, ["golden-gate"] = 8, ["santa-monica"] = 5, ["canyon-south-rim"] = 3,
            ["la-nights"] = 5, ["snowy-tahoe"] = 6, ["capitan-yosemite"] = 5, ["san-diego-fleet"] = 6, ["lax"] = 6,
        };

        /// <summary>Null for an unknown circuit.</summary>
        public static int? Of(string circuit) => Versions.TryGetValue(circuit, out int version) ? version : (int?)null;
    }
}
