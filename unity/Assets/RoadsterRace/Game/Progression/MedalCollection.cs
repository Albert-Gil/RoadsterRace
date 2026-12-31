using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using RoadsterRace.Core.Computer;
using RoadsterRace.Core.Vehicle;
using RoadsterRace.Game.Saves;
using RoadsterRace.Game.Session;

namespace RoadsterRace.Game.Progression
{
    [Flags]
    public enum Medals { None = 0, Finish = 1, Clean = 2, Rival = 4 }

    /// <summary>Three circuits raced in this order. Finishing all three gives its badge.</summary>
    public sealed class Cup
    {
        public string Id { get; }
        public string Name { get; }
        public IReadOnlyList<string> Rounds { get; }
        internal Cup(string id, string name, params string[] rounds) { Id = id; Name = name; Rounds = rounds; }
    }

    /// <summary>A paint or badge that a number of medals unlocks.</summary>
    public sealed class Reward
    {
        public string Id { get; }
        public string Name { get; }
        public bool IsPaint { get; }
        public int Medals { get; }
        internal Reward(string id, string name, bool isPaint, int medals) { Id = id; Name = name; IsPaint = isPaint; Medals = medals; }
    }

    /// <summary>Where a result comes from. Only a race that the player really drove counts.</summary>
    public enum EvidenceSource { Live, Tutorial, Practice, Ghost }

    /// <summary>What one car did, to judge medals and cups by.</summary>
    public struct ProgressEvidence
    {
        public string TrackId, CupId;
        public bool Human, Finished, CupComplete;
        public EvidenceSource Source;
        public GameMode Mode;
        public Difficulty? Difficulty;
        public LapSummary? Lap;
        public int? Rank;

        internal bool Counts => Human && Source == EvidenceSource.Live && Mode != GameMode.Tutorial;
    }

    /// <summary>
    /// U3.3.2: the medals and cup badges of src/core/progression.ts. It never changes: awards give a new collection, and joining
    /// two loses nothing, so the same result can be awarded again without a second medal.
    /// </summary>
    public sealed class MedalCollection
    {
        private const int MostCircuits = 500;

        public static readonly IReadOnlyList<Cup> CupList = new[]
        {
            new Cup("pacific", "Pacific Cup", "coastal-launch", "santa-monica", "golden-gate"),
            new Cup("frontier", "Frontier Cup", "canyon-south-rim", "capitan-yosemite", "snowy-tahoe"),
            new Cup("fleet", "Fleet Cup", "orbital-launchyard", "la-nights", "san-diego-fleet"),
        };
        public static readonly IReadOnlyList<Reward> Rewards = new[]
        {
            new Reward("reward-pearl", "Pearl White", true, 3), new Reward("explorer", "Explorer", false, 5), new Reward("reward-obsidian", "Obsidian", true, 8),
            new Reward("reward-copper", "Copper Alloy", true, 15), new Reward("precision", "Precision", false, 15),
            new Reward("reward-titanium", "Champagne Titanium", true, 24), new Reward("master", "Master", false, 30),
        };
        public static readonly MedalCollection Empty = new MedalCollection(new List<KeyValuePair<string, Medals>>(), new string[0]);

        private static readonly Medals[] Each = { Medals.Finish, Medals.Clean, Medals.Rival };

        /// <summary>The circuits in the order in which they came in. One can be there without a medal.</summary>
        public IReadOnlyList<KeyValuePair<string, Medals>> Circuits { get; }
        /// <summary>Cup IDs in the order of <see cref="CupList"/>.</summary>
        public IReadOnlyList<string> Cups { get; }

        private MedalCollection(IReadOnlyList<KeyValuePair<string, Medals>> circuits, IReadOnlyList<string> cups)
        {
            Circuits = circuits;
            Cups = cups;
        }

        public static Cup FindCup(string id) => CupList.FirstOrDefault(c => c.Id == id);

        public Medals Of(string trackId)
        {
            foreach (var circuit in Circuits)
                if (circuit.Key == trackId) return circuit.Value;
            return Medals.None;
        }

        public int Count => Circuits.Sum(c => Each.Count(m => (c.Value & m) != 0));
        public IEnumerable<Reward> Unlocked => Rewards.Where(r => Count >= r.Medals);
        public bool PaintUnlocked(string id) => !id.StartsWith("reward-", StringComparison.Ordinal) || Unlocked.Any(r => r.IsPaint && r.Id == id);

        /// <summary>The badges to choose from, by ID and name. "none" is the choice of no badge.</summary>
        public IReadOnlyList<(string Id, string Name)> Badges() => new[] { ("none", "No badge") }
            .Concat(Unlocked.Where(r => !r.IsPaint).Select(r => (r.Id, r.Name)))
            .Concat(CupList.Where(c => Cups.Contains(c.Id)).Select(c => ("cup-" + c.Id, c.Name))).ToArray();

        public MedalCollection Merge(MedalCollection other)
        {
            var circuits = Circuits.Concat(other.Circuits).Select(c => c.Key).Distinct(StringComparer.Ordinal)
                .Select(id => new KeyValuePair<string, Medals>(id, Of(id) | other.Of(id))).ToArray();
            return new MedalCollection(circuits, CupList.Where(c => Cups.Contains(c.Id) || other.Cups.Contains(c.Id)).Select(c => c.Id).ToArray());
        }

        /// <summary>A lap without a barrier, another car or a recovery.</summary>
        public static bool IsClean(in LapSummary lap) => lap.Duration > 0 && lap.BarrierContacts == 0 && lap.CarContacts == 0 && lap.Recoveries == 0;

        public MedalCollection Award(in ProgressEvidence e)
        {
            if (!e.Counts) return this;
            var earned = Medals.None;
            if (e.Lap is LapSummary lap && IsClean(lap)) earned |= Medals.Clean;
            if (e.Finished) earned |= Medals.Finish;
            if (e.Finished && e.Mode == GameMode.SoloRace && (e.Difficulty == Difficulty.Normal || e.Difficulty == Difficulty.Hard) && e.Rank == 1) earned |= Medals.Rival;
            var circuits = earned == Medals.None ? Empty.Circuits : new[] { new KeyValuePair<string, Medals>(e.TrackId, earned) };
            return Merge(new MedalCollection(circuits, e.CupComplete && FindCup(e.CupId) != null ? new[] { e.CupId } : Empty.Cups));
        }

        /// <summary>What to tell the player that this collection has and the earlier one had not.</summary>
        public IReadOnlyList<string> NewSince(MedalCollection before)
        {
            var news = new List<string>();
            foreach (var circuit in Circuits)
                foreach (var medal in Each)
                    if ((circuit.Value & ~before.Of(circuit.Key) & medal) != 0) news.Add(medal + " medal");
            news.AddRange(Unlocked.Except(before.Unlocked).Select(r => r.Name + " unlocked"));
            news.AddRange(CupList.Where(c => Cups.Contains(c.Id) && !before.Cups.Contains(c.Id)).Select(c => c.Name + " badge"));
            return news;
        }

        /// <summary>A watched run of another driver is never the player's own.</summary>
        public static EvidenceSource SourceOf(GameMode mode, bool practice, bool watching) =>
            watching ? EvidenceSource.Ghost : mode == GameMode.Tutorial ? EvidenceSource.Tutorial : practice ? EvidenceSource.Practice : EvidenceSource.Live;

        /// <summary>roadster-race.progression.v1 (src/presentation/progression-storage.ts). Unknown medals and cups are left out.</summary>
        public static MedalCollection Parse(string text)
        {
            if (!JsonText.TryParse(text, out object data) || !(JsonText.Member(data, "version") is double version) || version != 1 ||
                !(JsonText.Member(data, "cups") is List<object> cups)) return Empty;
            object medals = JsonText.Member(data, "medals");
            // The web reads a list as an object with the members "0", "1" and so on.
            var stored = medals is Dictionary<string, object> members ? members
                : (medals as List<object>)?.Select((item, i) => new KeyValuePair<string, object>(i.ToString(System.Globalization.CultureInfo.InvariantCulture), item));
            if (stored == null) return Empty;
            var circuits = new List<KeyValuePair<string, Medals>>();
            foreach (var member in stored.Take(MostCircuits))
                if (IsId(member.Key) && member.Value is List<object> names)
                    circuits.Add(new KeyValuePair<string, Medals>(member.Key, Each.Where(m => names.Contains(NameOf(m))).Aggregate(Medals.None, (all, m) => all | m)));
            return new MedalCollection(circuits, CupList.Where(c => cups.Contains(c.Id)).Select(c => c.Id).ToArray());
        }

        private static bool IsId(string id) => id.Length >= 1 && id.Length <= 64 && id.All(c => c >= 'a' && c <= 'z' || c >= '0' && c <= '9' || c == '-');
        private static string NameOf(Medals medal) => medal == Medals.Finish ? "finish" : medal == Medals.Clean ? "clean" : "rival";

        public string ToJson()
        {
            var text = new StringBuilder("{\"version\":1,\"medals\":{");
            for (int i = 0; i < Circuits.Count; i++)
            {
                var circuit = Circuits[i];
                if (i > 0) text.Append(',');
                text.AppendQuoted(circuit.Key).Append(":[").Append(string.Join(",", Each.Where(m => (circuit.Value & m) != 0).Select(m => "\"" + NameOf(m) + "\""))).Append(']');
            }
            return text.Append("},\"cups\":[").Append(string.Join(",", Cups.Select(c => "\"" + c + "\""))).Append("]}").ToString();
        }
    }

    /// <summary>The player's collection on this device. Record a result when the race pauses or ends, not while racing: it writes a file.</summary>
    public sealed class MedalStore
    {
        internal const string File = "progression.v1.json";
        private readonly SaveFolder _folder;

        public MedalCollection Collection { get; private set; }
        /// <summary>False once something could not be stored; the collection then holds until the app closes.</summary>
        public bool Persistent { get; private set; }

        public MedalStore(SaveFolder folder)
        {
            _folder = folder;
            Collection = MedalCollection.Parse(folder.Read(File));
            Persistent = folder.CanWrite();
        }

        /// <summary>Awards what a result has earned and returns the news for the player.</summary>
        public IReadOnlyList<string> Record(in ProgressEvidence evidence)
        {
            if (!evidence.Counts) return new string[0];
            var before = Collection;
            Collection = before.Merge(MedalCollection.Parse(_folder.Read(File))).Award(evidence);
            if (!_folder.Write(File, Collection.ToJson())) Persistent = false;
            return Collection.NewSince(before);
        }
    }
}
