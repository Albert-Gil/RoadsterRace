namespace RoadsterRace.Game.Session
{
    /// <summary>src/core/session.ts. A tutorial is a guided lap with one car; it never creates records or tournaments.</summary>
    public enum GameMode { SoloRace, Multiplayer, TimeTrial, Tutorial }

    public static class GameModes
    {
        private static readonly string[] Ids = { "solo-race", "multiplayer", "time-trial", "tutorial" };

        /// <summary>The name in the save files.</summary>
        public static string Id(this GameMode mode) => Ids[(int)mode];

        public static bool TryParse(string id, out GameMode mode)
        {
            int index = System.Array.IndexOf(Ids, id);
            mode = (GameMode)System.Math.Max(0, index);
            return index >= 0;
        }

        /// <summary>People who draw and drive. The number of players counts only in Multiplayer.</summary>
        public static int Humans(this GameMode mode, int players) => mode == GameMode.Multiplayer ? players : 1;

        /// <summary>Cars on the road.</summary>
        public static int Racers(this GameMode mode, int players) => mode == GameMode.SoloRace ? 4 : mode.Humans(players);

        public static bool IsComputer(this GameMode mode, int seat) => mode == GameMode.SoloRace && seat > 0;
    }
}
