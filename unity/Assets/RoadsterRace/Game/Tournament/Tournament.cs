using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using RoadsterRace.Core.Computer;
using RoadsterRace.Core.Host;
using RoadsterRace.Core.Route;
using RoadsterRace.Core.Rules;
using RoadsterRace.Core.Simulation;
using RoadsterRace.Core.Track;
using RoadsterRace.Core.Vehicle;
using RoadsterRace.Game.Progression;
using RoadsterRace.Game.Saves;
using RoadsterRace.Game.Session;

namespace RoadsterRace.Game.Tournaments
{
    /// <summary>One seat of a tournament, as it was when the tournament started.</summary>
    public sealed class TourDriver
    {
        public string Name { get; }
        public string Paint { get; }
        public string Badge { get; }
        public bool Computer { get; }

        public TourDriver(string name, string paint, string badge, bool computer)
        {
            Name = name;
            Paint = paint;
            Badge = badge;
            Computer = computer;
        }
    }

    /// <summary>
    /// U3.3.2: a local tournament between its rounds, as roadster-race.tournament.v1 keeps it (src/presentation/tournament-storage.ts).
    /// It never changes: a finished round gives a new one, so a round is in it whole or not at all. The scores are those of
    /// <see cref="RoadsterRace.Core.Rules.Series"/>; this class adds the versions, the drivers and the file.
    /// </summary>
    public sealed class Tournament
    {
        public const int MinRounds = 2, MaxRounds = 12, MinSeats = 2, MaxSeats = 4;

        public Series Series { get; private set; }
        public IReadOnlyList<TourDriver> Drivers { get; private set; }
        public GameMode Mode { get; private set; }
        public Difficulty Difficulty { get; private set; }
        public int Seed { get; private set; }
        /// <summary>The cup whose schedule this is; null for another schedule.</summary>
        public string CupId { get; private set; }
        /// <summary>The Frontier Champion challenge: true while it can still be won; null for an ordinary tournament.</summary>
        public bool? Challenge { get; private set; }
        /// <summary>Kept as it is in the file; nothing sets it.</summary>
        public string Identity { get; private set; }

        /// <summary>The next round to race, which is also the number of rounds counted.</summary>
        public int Round => Series.Results.Count;
        public bool Complete => Round == Series.Rounds.Count;

        private Tournament() { }

        /// <summary>The circuits of a Full Tour, a cup or the player's own list, in that order of preference.</summary>
        public static IReadOnlyList<string> Schedule(string cupId, IReadOnlyList<string> custom) =>
            cupId != null ? MedalCollection.FindCup(cupId)?.Rounds ?? Array.Empty<string>() : custom ?? RacePreferences.Circuits;

        public static Tournament Start(GameMode mode, Difficulty difficulty, int seed, int players, int laps, IReadOnlyList<string> circuits,
            Func<string, int?> trackVersion, RacePreferences preferences, string cupId = null, bool challenge = false)
        {
            if (mode != GameMode.SoloRace && mode != GameMode.Multiplayer) throw new ArgumentException("A tournament is a Solo Race or Multiplayer.");
            if (circuits.Count < MinRounds) throw new ArgumentException("A tournament has two to twelve races.");
            var rounds = circuits.Select(id => new TournamentRound(id, trackVersion(id) ?? throw new ArgumentException("Unknown circuit " + id))).ToArray();
            int seats = mode.Racers(players);
            if (seats > MaxSeats) throw new ArgumentException("A tournament has two to four drivers.");
            return new Tournament
            {
                Series = Series.Create(rounds, Enumerable.Range(0, seats).Select(SeatId).ToArray(), laps, PointsTable.Local),
                Drivers = Enumerable.Range(0, seats).Select(seat => Driver(mode, seat, preferences)).ToArray(),
                Mode = mode, Difficulty = difficulty, Seed = seed, CupId = cupId, Challenge = challenge ? true : (bool?)null,
            };
        }

        private static TourDriver Driver(GameMode mode, int seat, RacePreferences preferences)
        {
            if (mode.IsComputer(seat)) return new TourDriver(DriverProfiles.Drivers[seat - 1].Name, DriverProfiles.Drivers[seat - 1].Paint, null, true);
            var person = preferences.Drivers[seat];
            return new TourDriver(person.Name, person.Paint, person.Badge, false);
        }

        private static string SeatId(int seat) => "p" + seat.ToString(CultureInfo.InvariantCulture);

        private Tournament With(Series series)
        {
            var next = (Tournament)MemberwiseClone();
            next.Series = series;
            return next;
        }

        /// <summary>The race of the next round. The starting row turns by one seat and the CPU drivers draw other lines every round.</summary>
        public RaceSetup NextRace(TrackDefinition track, params CompiledRoute[] lines) => new RaceSetup(track, lines)
        {
            Rivals = Drivers.Count(d => d.Computer), Difficulty = Difficulty, Seed = unchecked(Seed + Round), Laps = Series.Laps, GridRotation = Round % Drivers.Count,
        };

        /// <summary>The tournament with this result as its next round. It throws for another round or circuit and for impossible places.</summary>
        public Tournament Commit(int round, TrackDefinition track, IReadOnlyList<Standing> standings) => With(Series.FinalizeRound(round, new TournamentRound(track.Id, track.Version),
            standings.Select(s => new SeriesFinish(SeatId(s.Player), s.Finished ? s.Rank : (int?)null, s.Finished ? s.FinishTime : null)).ToArray()));

        /// <summary>The same schedule, drivers, paints and laps from the start.</summary>
        public Tournament Replay()
        {
            var next = With(Series.Create(Series.Rounds, Series.Seats, Series.Laps, Series.Table));
            if (Challenge.HasValue) next.Challenge = true;
            return next;
        }

        /// <summary>Gives the people of the tournament their names, paints and laps back.</summary>
        public void Restore(RacePreferences preferences)
        {
            preferences.Laps = Series.Laps;
            for (int seat = 0; seat < Drivers.Count; seat++)
            {
                if (Drivers[seat].Computer) continue;
                preferences.Drivers[seat].Name = Drivers[seat].Name;
                preferences.Drivers[seat].Paint = Drivers[seat].Paint;
                preferences.Drivers[seat].Badge = Drivers[seat].Badge;
            }
        }

        // -------------------------------------------------------------------------------------------------- the file

        /// <summary>
        /// The tournament in a stored text, or null when it cannot go on: a damaged text, changed points, or another version of
        /// the rules, the compiler, the contacts, the CPU drivers or one of its circuits. Every round is counted again from its
        /// finishes. A text of version 1 gives the same tournament; <paramref name="migrated"/> asks to store it in the new form.
        /// </summary>
        public static Tournament Parse(string text, Func<string, int?> trackVersion, out bool migrated)
        {
            migrated = false;
            if (!JsonText.TryParse(text, out object data)) return null;
            try
            {
                var tournament = Read(data, trackVersion, out migrated);
                if (tournament == null) migrated = false;
                return tournament;
            }
            // The scoring rules refuse what cannot have happened.
            catch (Exception e) when (e is InvalidOperationException || e is ArgumentException) { migrated = false; return null; }
        }

        private static Tournament Read(object data, Func<string, int?> trackVersion, out bool migrated)
        {
            object state = JsonText.Member(data, "state");
            migrated = Is(state, "version", 1);
            if (!migrated && !Is(state, "version", 2)) return null;
            var series = ReadSeries(state, migrated, trackVersion);
            if (series == null || !(JsonText.Member(data, "drivers") is List<object> drivers) || drivers.Count != series.Seats.Count) return null;

            object options = JsonText.Member(data, "options");
            var tournament = new Tournament { Series = series, Mode = GameMode.Multiplayer, Difficulty = Difficulty.Normal, Seed = 1 };
            if (options != null)
            {
                if (!GameModes.TryParse(JsonText.Member(options, "mode") as string, out var mode) || mode != GameMode.SoloRace && mode != GameMode.Multiplayer ||
                    !JsonText.Whole(JsonText.Member(options, "seed"), out int seed)) return null;
                int level = Array.IndexOf(Levels, JsonText.Member(options, "difficulty") as string);
                if (level < 0) return null;
                tournament.Mode = mode;
                tournament.Difficulty = (Difficulty)level;
                tournament.Seed = seed;
            }
            if (!migrated && JsonText.Member(state, "identity") is string identity && identity != "") tournament.Identity = identity;
            if (tournament.Mode == GameMode.SoloRace && (drivers.Count != 4 || !Is(data, "computerVersion", DriverProfiles.ComputerVersion))) return null;

            var seats = new TourDriver[drivers.Count];
            for (int seat = 0; seat < seats.Length; seat++)
            {
                bool computer = tournament.Mode.IsComputer(seat);
                if (JsonText.Has(drivers[seat], "controller") && !Controller(computer).Equals(JsonText.Member(drivers[seat], "controller")) ||
                    !(JsonText.Member(drivers[seat], "name") is string name) || !(JsonText.Member(drivers[seat], "paint") is string paint) || !RacePreferences.IsPaint(paint)) return null;
                seats[seat] = new TourDriver(DriverNames.Clean(name, seat), paint, JsonText.Member(drivers[seat], "badge") as string, computer);
            }
            tournament.Drivers = seats;

            var cup = MedalCollection.FindCup(JsonText.Member(data, "cupId") as string);
            if (cup != null && Is(data, "cupVersion", 1) && cup.Rounds.SequenceEqual(series.Rounds.Select(r => r.CircuitId))) tournament.CupId = cup.Id;
            if (JsonText.Member(data, "challengeId") as string == Challenges.FrontierChampion && JsonText.Member(data, "challengeEligible") is bool eligible &&
                Challenges.IsFrontier(tournament.Mode, tournament.Difficulty, series.Laps, tournament.CupId, series.Rounds)) tournament.Challenge = eligible;
            return tournament;
        }

        private static readonly string[] Levels = { "easy", "normal", "hard" };
        private static string Controller(bool computer) => computer ? "computer" : "human";
        private static bool Is(object value, string name, int number) => JsonText.Member(value, name) is double stored && stored == number;

        private static Series ReadSeries(object state, bool first, Func<string, int?> trackVersion)
        {
            if (!(JsonText.Member(state, "rounds") is List<object> storedRounds) || storedRounds.Count < MinRounds || storedRounds.Count > MaxRounds ||
                !(JsonText.Member(state, "results") is List<object> results) || results.Count > storedRounds.Count) return null;
            // Contact rules are missing in the oldest texts, which go on under the current ones (owner, 2026-12-06).
            if (!Is(state, "rulesVersion", VehicleRules.Version) || !Is(state, "compilerVersion", RouteCompiler.CompilerVersion) ||
                !first && JsonText.Member(state, "contactRules") != null && !Is(state, "contactRules", ContactRules.Version)) return null;
            var rounds = new List<TournamentRound>();
            foreach (object round in storedRounds)
            {
                if (!(JsonText.Member(round, "circuitId") is string circuit) || !JsonText.Whole(JsonText.Member(round, "trackVersion"), out int version) || trackVersion(circuit) != version) return null;
                rounds.Add(new TournamentRound(circuit, version));
            }
            int seats;
            if (first) JsonText.Whole(JsonText.Member(state, "playerCount"), out seats);
            else
            {
                if (!(JsonText.Member(state, "seats") is List<object> names) || names.Where((name, i) => name as string != SeatId(i)).Any() ||
                    JsonText.Member(state, "table") as string != "local" || JsonText.Has(state, "identity") && !(JsonText.Member(state, "identity") is string)) return null;
                seats = names.Count;
            }
            if (seats < MinSeats || seats > MaxSeats || !JsonText.Whole(JsonText.Member(state, "laps"), out int laps)) return null;

            var series = Series.Create(rounds, Enumerable.Range(0, seats).Select(SeatId).ToArray(), laps, PointsTable.Local);
            foreach (object result in results)
            {
                if (!JsonText.Whole(JsonText.Member(result, "round"), out int number) || !(JsonText.Member(result, "finishes") is List<object> stored) || number < 0 || number >= rounds.Count) return null;
                var finishes = new List<SeriesFinish>();
                foreach (object finish in stored)
                {
                    int player = 0, rank = 0;
                    if (first && !JsonText.Whole(JsonText.Member(finish, "player"), out player)) return null;
                    string seat = first ? SeatId(player) : JsonText.Member(finish, "seat") as string;
                    object place = JsonText.Member(finish, "rank"), time = JsonText.Member(finish, "finishTime");
                    bool placed = place != null;
                    if (seat == null || !JsonText.Has(finish, "rank") || !JsonText.Has(finish, "finishTime") || time != null && !(time is double) ||
                        placed && !JsonText.Whole(place, out rank) || !placed && (first || time != null)) return null;
                    finishes.Add(new SeriesFinish(seat, placed ? rank : (int?)null, time as double?));
                }
                series = series.FinalizeRound(number, rounds[number], finishes);
                object points = JsonText.Member(result, "points");
                if (first)
                {
                    if (!(points is List<object>)) return null;
                }
                else if (!(points is Dictionary<string, object> stand) || stand.Count != seats || series.Results[number].Points.Any(p => !Is(points, p.Key, p.Value))) return null;
            }
            return series;
        }

        /// <summary>The text that the web would store for the same tournament.</summary>
        public string ToJson()
        {
            var text = new StringBuilder("{\"state\":{\"version\":2,\"rulesVersion\":").Append(Text(VehicleRules.Version)).Append(",\"compilerVersion\":").Append(Text(RouteCompiler.CompilerVersion))
                .Append(",\"contactRules\":").Append(Text(ContactRules.Version)).Append(",\"seats\":[").Append(string.Join(",", Series.Seats.Select(s => "\"" + s + "\"")))
                .Append("],\"laps\":").Append(Text(Series.Laps)).Append(",\"table\":\"local\",\"rounds\":[");
            Each(text, Series.Rounds, r => text.Append("{\"circuitId\":").AppendQuoted(r.CircuitId).Append(",\"trackVersion\":").Append(Text(r.TrackVersion)).Append('}'));
            text.Append("],\"results\":[");
            Each(text, Series.Results, r =>
            {
                text.Append("{\"round\":").Append(Text(r.Round)).Append(",\"finishes\":[");
                Each(text, r.Finishes, f => text.Append("{\"seat\":\"").Append(f.Seat).Append("\",\"rank\":").Append(f.Rank.HasValue ? Text(f.Rank.Value) : "null")
                    .Append(",\"finishTime\":").Append(f.FinishTime?.ToString("R", CultureInfo.InvariantCulture) ?? "null").Append('}'));
                text.Append("],\"points\":{");
                Each(text, r.Finishes, f => text.Append('"').Append(f.Seat).Append("\":").Append(Text(r.Points[f.Seat])));
                text.Append("}}");
            });
            text.Append(']');
            if (Identity != null) text.Append(",\"identity\":").AppendQuoted(Identity);
            text.Append("},\"drivers\":[");
            Each(text, Drivers, d =>
            {
                text.Append("{\"name\":").AppendQuoted(d.Name).Append(",\"paint\":").AppendQuoted(d.Paint);
                if (d.Badge != null) text.Append(",\"badge\":").AppendQuoted(d.Badge);
                text.Append(",\"controller\":\"").Append(Controller(d.Computer)).Append("\"}");
            });
            text.Append("],\"options\":{\"mode\":\"").Append(Mode.Id()).Append("\",\"difficulty\":\"").Append(Levels[(int)Difficulty]).Append("\",\"seed\":").Append(Text(Seed)).Append('}');
            if (Mode == GameMode.SoloRace) text.Append(",\"computerVersion\":").Append(Text(DriverProfiles.ComputerVersion));
            if (CupId != null) text.Append(",\"cupId\":\"").Append(CupId).Append("\",\"cupVersion\":1");
            if (Challenge.HasValue) text.Append(",\"challengeId\":\"").Append(Challenges.FrontierChampion).Append("\",\"challengeEligible\":").Append(Challenge.Value ? "true" : "false");
            return text.Append('}').ToString();
        }

        private static string Text(int number) => number.ToString(CultureInfo.InvariantCulture);

        private static void Each<T>(StringBuilder text, IReadOnlyList<T> items, Action<T> append)
        {
            for (int i = 0; i < items.Count; i++)
            {
                if (i > 0) text.Append(',');
                append(items[i]);
            }
        }
    }
}
