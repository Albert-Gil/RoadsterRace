using System.Collections.Generic;
using System.Linq;
using RoadsterRace.Core.Computer;
using RoadsterRace.Core.Route;
using RoadsterRace.Core.Rules;
using RoadsterRace.Core.Vehicle;
using RoadsterRace.Game.Saves;
using RoadsterRace.Game.Session;

namespace RoadsterRace.Game.Progression
{
    public sealed class Challenge
    {
        public string Id { get; internal set; }
        public string Name { get; internal set; }
        public string Venue { get; internal set; }
        public string CircuitId { get; internal set; }
        public GameMode Mode { get; internal set; }
        public string Objective { get; internal set; }
        public string Format { get; internal set; }
        public string Number { get; internal set; }
    }

    /// <summary>The three curated challenges of src/core/challenges.ts. They use ordinary rules and give no medals.</summary>
    public static class Challenges
    {
        public const string FleetExplorer = "fleet-explorer", AlpinePrecision = "alpine-precision", FrontierChampion = "frontier-champion";

        public static readonly IReadOnlyList<Challenge> All = new[]
        {
            new Challenge
            {
                Id = FleetExplorer, Name = "Fleet Explorer", Venue = "San Diego Fleet", CircuitId = "san-diego-fleet", Mode = GameMode.TimeTrial, Number = "01",
                Objective = "Complete one lap using both support vessels. Hop onto each vessel, then take its automatic return jump.", Format = "Time Trial · 1 lap",
            },
            new Challenge
            {
                Id = AlpinePrecision, Name = "Alpine Precision", Venue = "Snowy Tahoe", CircuitId = "snowy-tahoe", Mode = GameMode.TimeTrial, Number = "02",
                Objective = "Complete one lap without barrier contact or recovery. Drifting, Thrust and Hop are allowed.", Format = "Time Trial · 1 lap",
            },
            new Challenge
            {
                Id = FrontierChampion, Name = "Frontier Champion", Venue = "Frontier Cup", CircuitId = "canyon-south-rim", Mode = GameMode.SoloRace, Number = "03",
                Objective = "Win the three-round Frontier Cup against Hard computer drivers. A shared championship title counts.", Format = "Solo Race · Hard · 3 rounds · 1 lap each",
            },
        };

        public static Challenge Find(string id) => All.FirstOrDefault(c => c.Id == id);

        public static bool IsEvidence(string id, bool human, EvidenceSource source, bool completed) => Find(id) != null && human && source == EvidenceSource.Live && completed;

        /// <summary>Judges the schedule itself, never the cup's label alone.</summary>
        public static bool IsFrontier(GameMode mode, Difficulty? difficulty, int laps, string cupId, IReadOnlyList<TournamentRound> rounds)
        {
            var cup = MedalCollection.FindCup("frontier");
            return mode == GameMode.SoloRace && difficulty == Difficulty.Hard && laps == 1 && cupId == cup.Id && rounds.Select(r => r.CircuitId).SequenceEqual(cup.Rounds);
        }

        /// <summary>All rounds raced and the player first, alone or shared.</summary>
        public static bool FrontierWon(Series series, GameMode mode, Difficulty? difficulty, string cupId) =>
            IsFrontier(mode, difficulty, series.Laps, cupId, series.Rounds) && series.Results.Count == series.Rounds.Count &&
            series.Standings().Any(r => r.Seat == series.Seats[0] && r.Rank == 1);
    }

    /// <summary>
    /// Follows one attempt at a lap challenge by the car's events. Only landings that happened count: not a line that would have
    /// crossed, a missed deck or another Hop. It allocates nothing while racing.
    /// </summary>
    public sealed class ChallengeLap
    {
        private static readonly string[] Entry = { "support-a-hop", "support-b-hop" }, Return = { "support-a-return", "support-b-return" };
        private readonly string _id;
        private readonly bool[] _approved = new bool[Entry.Length], _entered = new bool[Entry.Length], _crossed = new bool[Entry.Length];

        public bool Eligible { get; }
        public bool Completed { get; private set; }
        /// <summary>Support vessels crossed in this lap.</summary>
        public int Vessels { get; private set; }

        public ChallengeLap(string id, string trackId, GameMode mode, int laps, bool human, EvidenceSource source, IEnumerable<string> crossings)
        {
            var challenge = Challenges.Find(id);
            _id = id;
            var line = new HashSet<string>(crossings);
            for (int i = 0; i < Entry.Length; i++) _approved[i] = line.Contains(Entry[i]) && line.Contains(Return[i]);
            Eligible = id != Challenges.FrontierChampion && human && source == EvidenceSource.Live && trackId == challenge.CircuitId && mode == challenge.Mode && laps == 1;
        }

        public static IEnumerable<string> CrossingsOf(CompiledRoute route) => route.Crossings?.Select(c => c.Id) ?? Enumerable.Empty<string>();

        /// <summary>True when this event completes the challenge.</summary>
        public bool Observe(in VehicleEvent e)
        {
            if (!Eligible) return false;
            if (e.Type == "recovery") System.Array.Clear(_entered, 0, _entered.Length);
            if (e.Type == "landing")
                for (int i = 0; i < Entry.Length; i++)
                {
                    if (!_approved[i]) continue;
                    if (e.CrossingId == Entry[i] && e.FlightOrigin == "hop") _entered[i] = true;
                    if (e.CrossingId != Return[i]) continue;
                    if (e.FlightOrigin == "ramp" && _entered[i]) _crossed[i] = true;
                    _entered[i] = false;
                }
            Vessels = (_crossed[0] ? 1 : 0) + (_crossed[1] ? 1 : 0);
            if (!(e.Lap is LapSummary lap)) return false;
            bool success = lap.Duration > 0 && !double.IsInfinity(lap.Duration) &&
                (_id == Challenges.FleetExplorer ? Vessels == Entry.Length : lap.BarrierContacts == 0 && lap.CarContacts == 0 && lap.Recoveries == 0);
            Completed |= success;
            System.Array.Clear(_entered, 0, _entered.Length);
            System.Array.Clear(_crossed, 0, _crossed.Length);
            return success;
        }
    }

    /// <summary>The completed challenges on this device, apart from the medals.</summary>
    public sealed class ChallengeStore
    {
        internal const string File = "challenges.v1.json";
        private readonly SaveFolder _folder;

        /// <summary>Challenge IDs in the order of <see cref="Challenges.All"/>.</summary>
        public IReadOnlyList<string> Completed { get; private set; }
        public bool Persistent { get; private set; }

        public ChallengeStore(SaveFolder folder)
        {
            _folder = folder;
            Completed = Parse(folder.Read(File));
            Persistent = folder.CanWrite();
        }

        /// <summary>True when the challenge is completed for the first time. Not while racing: it writes a file.</summary>
        public bool Record(string id, bool human, EvidenceSource source, bool completed)
        {
            if (!Challenges.IsEvidence(id, human, source, completed)) return false;
            var known = Completed.Union(Parse(_folder.Read(File))).ToArray();
            Completed = Ordered(known.Append(id));
            if (!_folder.Write(File, ToJson(Completed))) Persistent = false;
            return !known.Contains(id);
        }

        private static IReadOnlyList<string> Ordered(IEnumerable<object> ids) => Challenges.All.Select(c => c.Id).Where(id => ids.Contains(id)).ToArray();

        /// <summary>roadster-race.challenges.v1 (src/presentation/challenge-storage.ts).</summary>
        public static IReadOnlyList<string> Parse(string text) =>
            JsonText.TryParse(text, out object data) && JsonText.Member(data, "version") is double version && version == 1 && JsonText.Member(data, "completed") is List<object> ids
                ? Ordered(ids) : new string[0];

        public static string ToJson(IReadOnlyList<string> completed) => "{\"version\":1,\"completed\":[" + string.Join(",", completed.Select(id => "\"" + id + "\"")) + "]}";
    }
}
