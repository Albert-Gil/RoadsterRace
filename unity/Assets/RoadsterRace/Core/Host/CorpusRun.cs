using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using RoadsterRace.Core.Computer;
using RoadsterRace.Core.Determinism;
using RoadsterRace.Core.Route;
using RoadsterRace.Core.Simulation;

namespace RoadsterRace.Core.Host
{
    /// <summary>One replayed race, with the statuses of the .NET runner (NET-02.3.1).</summary>
    public sealed class CorpusOutcome
    {
        public string Set, Id, Detail, Expected, Actual;
        /// <summary>"match", "divergence", "incomplete", "cpu-presses" or "error".</summary>
        public string Status = "match";
        /// <summary>The first tick that differs.</summary>
        public int? Tick;
        /// <summary>Hashes computed here, one for the start and one per step.</summary>
        public int Hashes;
        public int ComputerPresses;
        /// <summary>SHA-256 of all computed hashes as one lowercase hex text. The PC compares it with the fixture's.</summary>
        public string HashesSha256;
        public string FinalHash;
        public double StepMicroseconds;
        /// <summary>Compact checkpoints (NET-02.4) of the differing tick and the one before, base64.</summary>
        public string Checkpoint, PreviousCheckpoint;
    }

    /// <summary>
    /// NET-02.3.2: the full-corpus run inside the app. It replays every race of the packs baked by
    /// unity/Tools/race-script.mjs through <see cref="FirstDivergence.ReplayFullRace(LocalRace, string, IEnumerable{RecordedPress}, double, Action)"/>,
    /// the check the CI legs use, and goes on after a failure. First it proves on this device that it can fail, then it
    /// checks the Q146 math. <see cref="Execute"/> is meant for one worker thread; the counters may be read from another.
    /// </summary>
    public sealed class CorpusRun
    {
        public const int Schema = 1;
        public const string Source = "net-02.3.2-corpus";
        public const int TamperedTick = 100;
        private const int MaxCheckpoints = 5;
        private const string ControlCircuit = "coastal-launch", MissingRace = "negative-control-missing";
        // The races each set must hold, so that a shortened pack cannot pass as a full run.
        private static readonly (string Set, int Races)[] Sets = { ("corpus-u2", 46), ("solo-u2", 34) };

        private readonly List<(string Name, byte[] Bytes)> _packs, _vectors;
        private readonly IReadOnlyList<KeyValuePair<string, string>> _runtime;
        private readonly Func<string, bool> _only;
        private readonly Action<string> _save;
        private readonly List<CorpusOutcome> _outcomes = new List<CorpusOutcome>(), _control = new List<CorpusOutcome>();
        private readonly List<string> _problems = new List<string>();
        private ProbeResult _probe;
        private int _vectorRows, _vectorMismatches;
        private string _firstVectorMismatch;
        private int _checkpoints;
        private volatile int _done, _failed;
        private volatile bool _cancel, _ended;

        /// <param name="packs">Gzip files by name: one race pack per circuit, and the Q146 vectors.</param>
        /// <param name="runtime">Where it runs, as ordered name and value pairs.</param>
        /// <param name="only">Keeps some race IDs, for tests. The export then says that it is not a full run.</param>
        /// <param name="save">Receives the export so far after every circuit.</param>
        public CorpusRun(IEnumerable<KeyValuePair<string, byte[]>> packs, IReadOnlyList<KeyValuePair<string, string>> runtime,
            Func<string, bool> only = null, Action<string> save = null)
        {
            var sorted = packs.OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => (p.Key, p.Value)).ToList();
            _packs = sorted.Where(p => p.Key != "Q146").ToList();
            _vectors = sorted.Where(p => p.Key == "Q146").ToList();
            _runtime = runtime;
            _only = only;
            _save = save;
        }

        public int Total => Sets.Sum(s => s.Races);
        public int Done => _done;
        /// <summary>Races that did not match, without the negative control.</summary>
        public int Failed => _failed;
        /// <summary>The worker has ended: finished, canceled or failed.</summary>
        public bool Ended => _ended;
        /// <summary>Ends the run at the next tick.</summary>
        public void Cancel() => _cancel = true;

        // Read these after the run has ended.
        public IReadOnlyList<CorpusOutcome> Outcomes => _outcomes;
        public IReadOnlyList<CorpusOutcome> Control => _control;
        public IReadOnlyList<string> Problems => _problems;
        public int VectorRows => _vectorRows;
        public int VectorMismatches => _vectorMismatches;
        /// <summary>Everything ran and matched, the negative control included.</summary>
        public bool Passed => _ended && _problems.Count == 0 && _vectorMismatches == 0 && _outcomes.All(o => o.Status == "match");

        /// <summary>Runs everything. Never throws: what goes wrong is a listed problem.</summary>
        public void Execute()
        {
            try
            {
                NegativeControl();
                CheckMath();
                foreach (var (name, bytes) in _packs)
                {
                    RaceScript script;
                    try
                    {
                        script = Unpack(bytes);
                    }
                    catch (Exception e)
                    {
                        _problems.Add($"{name}: no race ran, the pack does not load: {e.GetType().Name}: {e.Message}");
                        continue;
                    }
                    if (script.HashEvery != 1) _problems.Add($"{name}: the pack does not hold every tick hash");
                    foreach (var race in script.Races)
                    {
                        if (_only != null && !_only(race.Id)) continue;
                        var outcome = Replay(script, race.Set, race.Id);
                        _outcomes.Add(outcome);
                        if (outcome.Status != "match") _failed++;
                        _done++;
                    }
                    _save?.Invoke(ToJson(false, null));
                }
                foreach (var (set, races) in Sets)
                {
                    int ran = _outcomes.Where(o => o.Set == set).Select(o => o.Id).Distinct().Count();
                    if (ran != races) _problems.Add($"{set}: {ran} different races ran, expected {races}");
                }
                if (_outcomes.Count != Total) _problems.Add($"{_outcomes.Count} races ran, expected {Total}");
            }
            catch (OperationCanceledException)
            {
                _problems.Add("the run was stopped");
            }
            catch (Exception e)
            {
                _problems.Add($"the run failed: {e.GetType().Name}: {e.Message}");
            }
            finally
            {
                _ended = true;
            }
        }

        private static RaceScript Unpack(byte[] bytes)
        {
            using var stream = new GZipStream(new MemoryStream(bytes), CompressionMode.Decompress);
            return RaceScript.Read(stream);
        }

        /// <summary>One race on its own simulation, driven tick by tick by <see cref="FirstDivergence"/>.</summary>
        private sealed class Attempt
        {
            private readonly CorpusRun _run;
            private readonly ScriptedRace _race;
            private readonly ComputerController _computers;
            private readonly List<(int Seat, string Ability)> _pressed = new List<(int Seat, string Ability)>();
            private int _press;

            public readonly LocalRace Sim;
            public readonly StringBuilder Hashes = new StringBuilder();
            public readonly List<RecordedPress> Log = new List<RecordedPress>();

            public Attempt(CorpusRun run, RaceScript script, ScriptedRace race, CompiledRoute[] routes)
            {
                _run = run;
                _race = race;
                Sim = new LocalRace(routes, script.Track, script.Queries, race.Laps, race.GridRotation);
                if (race.Difficulty.HasValue) _computers = new ComputerController(Sim);
            }

            // Before each step. The hash comes first because queued presses are part of it, so the presses are applied here
            // and not by FirstDivergence, in the same order: recorded presses, CPU drivers, step (Q180 A).
            public void BeforeStep()
            {
                if (_run._cancel) throw new OperationCanceledException();
                Hashes.Append(Sim.Hash());
                for (; _press < _race.Presses.Count && _race.Presses[_press].Tick <= Sim.Tick; _press++)
                {
                    var press = _race.Presses[_press];
                    if (press.Ability == "hop") Sim.PressHop(press.Seat);
                    else Sim.PressThrust(press.Seat);
                }
                if (_computers == null) return;
                _pressed.Clear();
                _computers.Step(_pressed);
                foreach (var (seat, ability) in _pressed) Log.Add(new RecordedPress(Sim.Tick, ability, seat));
            }
        }

        // Any exception becomes a listed failure: a line that stops compiling on this device is a divergence too, and must
        // not hide the races after it. The negative control passes altered hashes or CPU presses.
        private CorpusOutcome Replay(RaceScript script, string set, string id, string hashes = null,
            IReadOnlyList<RecordedPress> computerPresses = null, bool keepCheckpoints = true)
        {
            var outcome = new CorpusOutcome { Set = set, Id = id };
            try
            {
                var race = script.Races.FirstOrDefault(r => r.Set == set && r.Id == id)
                    ?? throw new InvalidDataException("the pack does not hold this race");
                hashes ??= Hex(race);
                computerPresses ??= race.ComputerPresses;
                var routes = RaceHost.Plan(script, race);
                var attempt = new Attempt(this, script, race, routes);
                var result = FirstDivergence.ReplayFullRace(attempt.Sim, hashes, Array.Empty<RecordedPress>(), race.Ticks, attempt.BeforeStep);
                attempt.Hashes.Append(attempt.Sim.Hash());
                string computed = attempt.Hashes.ToString();
                outcome.Hashes = computed.Length / 16;
                outcome.FinalHash = computed.Substring(computed.Length - 16);
                outcome.HashesSha256 = Sha256(Encoding.ASCII.GetBytes(computed));
                outcome.ComputerPresses = attempt.Log.Count;
                if (result.Steps > 0) outcome.StepMicroseconds = result.StepTicks * 1e6 / Stopwatch.Frequency / result.Steps;
                if (result.Incomplete != null)
                {
                    outcome.Status = "incomplete";
                    outcome.Detail = result.Incomplete;
                }
                else if (result.Divergence != null)
                {
                    outcome.Status = "divergence";
                    outcome.Tick = (int)result.Divergence.Tick;
                    outcome.Expected = result.Divergence.Expected;
                    outcome.Actual = result.Divergence.Actual;
                    if (keepCheckpoints && _checkpoints++ < MaxCheckpoints) AddCheckpoints(outcome, attempt, new Attempt(this, script, race, routes));
                }
                else if (computerPresses != null) ComparePresses(outcome, attempt.Log, computerPresses);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception e)
            {
                outcome.Status = "error";
                outcome.Detail = $"{e.GetType().Name}: {e.Message}";
            }
            return outcome;
        }

        private static void ComparePresses(CorpusOutcome outcome, List<RecordedPress> issued, IReadOnlyList<RecordedPress> recorded)
        {
            int shared = Math.Min(issued.Count, recorded.Count), at = 0;
            while (at < shared && issued[at].Tick == recorded[at].Tick && issued[at].Seat == recorded[at].Seat && issued[at].Ability == recorded[at].Ability) at++;
            if (at == issued.Count && at == recorded.Count) return;
            outcome.Status = "cpu-presses";
            outcome.Tick = (int)(at < issued.Count ? issued[at] : recorded[at]).Tick;
            outcome.Detail = $"{issued.Count} CPU presses issued, {recorded.Count} recorded, first difference at press {at}";
        }

        // The simulation still stands at the differing tick. A second one runs to the tick before it.
        private static void AddCheckpoints(CorpusOutcome outcome, Attempt stopped, Attempt again)
        {
            try
            {
                outcome.Checkpoint = Convert.ToBase64String(CompactCheckpoint.Encode(stopped.Sim));
                double before = stopped.Sim.Tick - 1;
                if (before < 0) return;
                while (again.Sim.Tick < before && !again.Sim.Finished)
                {
                    again.BeforeStep();
                    again.Sim.Step();
                    again.Sim.DrainEvents();
                }
                outcome.PreviousCheckpoint = Convert.ToBase64String(CompactCheckpoint.Encode(again.Sim));
            }
            catch (Exception e) when (!(e is OperationCanceledException))
            {
                outcome.Detail = $"no checkpoint: {e.GetType().Name}: {e.Message}";
            }
        }

        // The run must be able to fail on this device: one altered hash in each set, one removed CPU press and a missing race.
        private void NegativeControl()
        {
            try
            {
                var script = Unpack(_packs.First(p => p.Name == ControlCircuit).Bytes);
                var expected = new List<(string Id, string Status, int? Tick)>();
                foreach (var (set, _) in Sets)
                {
                    var race = script.Races.First(r => r.Set == set);
                    var hashes = Hex(race).ToCharArray();
                    int at = TamperedTick * 16;
                    hashes[at] = hashes[at] == '0' ? '1' : '0';
                    _control.Add(Replay(script, set, race.Id, new string(hashes), keepCheckpoints: false));
                    expected.Add((race.Id, "divergence", TamperedTick));
                }
                var pressed = script.Races.Where(r => r.ComputerPresses?.Count > 0).Skip(1).First();
                _control.Add(Replay(script, pressed.Set, pressed.Id, computerPresses: pressed.ComputerPresses.Skip(1).ToArray()));
                expected.Add((pressed.Id, "cpu-presses", (int)pressed.ComputerPresses[0].Tick));
                _control.Add(Replay(script, Sets[0].Set, MissingRace));
                expected.Add((MissingRace, "error", null));
                if (!_control.Select(o => (o.Id, o.Status, o.Tick)).SequenceEqual(expected))
                    _problems.Add("negative control: the altered runs were not reported as expected");
            }
            catch (Exception e) when (!(e is OperationCanceledException))
            {
                _problems.Add($"negative control: {e.GetType().Name}: {e.Message}");
            }
        }

        // U2.R.3: the probe's operations (compared on the PC) and the edge and corpus rows of the Q146 vectors (compared here).
        private void CheckMath()
        {
            try
            {
                _probe = MathProbe.Run();
                if (_vectors.Count != 1) throw new InvalidDataException("the Q146 vectors are missing");
                using var reader = new BinaryReader(new GZipStream(new MemoryStream(_vectors[0].Bytes), CompressionMode.Decompress));
                if (Encoding.ASCII.GetString(reader.ReadBytes(8)) != "Q146VEC1") throw new InvalidDataException("not a Q146 vector file");
                foreach (string section in new[] { "edges", "corpus" })
                {
                    uint count = reader.ReadUInt32();
                    for (uint row = 0; row < count; row++)
                    {
                        if (_cancel) throw new OperationCanceledException();
                        int operation = reader.ReadByte();
                        var args = new double[reader.ReadUInt16()];
                        for (int i = 0; i < args.Length; i++) args[i] = reader.ReadDouble();
                        double expected = reader.ReadDouble();
                        _vectorRows++;
                        CheckVector(expected, Evaluate(operation, args), section, row, operation);
                        if (operation >= 6 && (args.Length == 2 || args.Length == 3 || args.Length == 5))
                            CheckVector(expected, operation == 6 ? SharedMath.Min(args) : SharedMath.Max(args), section, row, operation);
                    }
                }
            }
            catch (Exception e) when (!(e is OperationCanceledException))
            {
                _problems.Add($"math: {e.GetType().Name}: {e.Message}");
            }
        }

        private void CheckVector(double expected, double actual, string section, uint row, int operation)
        {
            long a = BitConverter.DoubleToInt64Bits(expected), b = BitConverter.DoubleToInt64Bits(actual);
            // Every NaN is equal: its sign and payload may differ between runtimes (U2.R.1).
            if (a == b || double.IsNaN(expected) && double.IsNaN(actual)) return;
            _vectorMismatches++;
            _firstVectorMismatch ??= FormattableString.Invariant($"{section}/{row} operation {operation}: expected {a:x16}, got {b:x16}");
        }

        private static double Evaluate(int operation, double[] a)
        {
            switch (operation)
            {
                case 0: return SharedMath.Sin(a[0]);
                case 1: return SharedMath.Cos(a[0]);
                case 2: return SharedMath.Atan2(a[0], a[1]);
                case 3: return SharedMath.Exp(a[0]);
                case 4: return SharedMath.Hypot(a[0], a[1]);
                case 5: return SharedMath.Round(a[0]);
                case 6:
                    return a.Length == 2 ? SharedMath.Min(a[0], a[1]) : a.Length == 3 ? SharedMath.Min(a[0], a[1], a[2])
                        : a.Length == 5 ? SharedMath.Min(a[0], a[1], a[2], a[3], a[4]) : SharedMath.Min(a);
                case 7:
                    return a.Length == 2 ? SharedMath.Max(a[0], a[1]) : a.Length == 3 ? SharedMath.Max(a[0], a[1], a[2])
                        : a.Length == 5 ? SharedMath.Max(a[0], a[1], a[2], a[3], a[4]) : SharedMath.Max(a);
                default: throw new InvalidDataException("unknown Q146 operation " + operation);
            }
        }

        private static string Hex(ScriptedRace race)
        {
            var text = new StringBuilder(race.Hashes.Count * 16);
            foreach (ulong hash in race.Hashes) text.Append(hash.ToString("x16", CultureInfo.InvariantCulture));
            return text.ToString();
        }

        private static string Sha256(byte[] bytes)
        {
            using var sha = SHA256.Create();
            return string.Concat(sha.ComputeHash(bytes).Select(b => b.ToString("x2", CultureInfo.InvariantCulture)));
        }

        /// <summary>
        /// The export, read by unity/Tools/corpus-result.mjs. <paramref name="complete"/> is false in the copies saved during the
        /// run. Call it from the worker while it runs, or from anywhere after it has ended.
        /// </summary>
        /// <param name="end">Readings at the end (thermal state, memory), or null.</param>
        public string ToJson(bool complete, IReadOnlyList<KeyValuePair<string, string>> end)
        {
            var b = new StringBuilder("{\n");
            void Field(string name, string value, bool last = false) => b.Append("  ").Append(Quote(name)).Append(": ").Append(value).Append(last ? "\n" : ",\n");
            string Pairs(IEnumerable<KeyValuePair<string, string>> pairs) =>
                pairs == null ? "null" : "{ " + string.Join(", ", pairs.Select(p => Quote(p.Key) + ": " + Quote(p.Value))) + " }";
            string List(IEnumerable<string> items)
            {
                string text = string.Join(",\n    ", items);
                return text.Length == 0 ? "[]" : "[\n    " + text + "\n  ]";
            }
            string Bits(IEnumerable<long> values) => Quote(string.Concat(values.Select(v => v.ToString("x16", CultureInfo.InvariantCulture))));

            Field("schema", Number(Schema));
            Field("source", Quote(Source));
            Field("complete", complete ? "true" : "false");
            Field("filtered", _only != null ? "true" : "false");
            Field("runtime", Pairs(_runtime));
            Field("end", Pairs(end));
            Field("packs", Pairs(_packs.Concat(_vectors).Select(p => new KeyValuePair<string, string>(p.Name, Sha256(p.Bytes)))));
            Field("problems", List(_problems.Select(Quote)));
            Field("matched", Number(_outcomes.Count(o => o.Status == "match")));
            Field("tickHashes", Number(_outcomes.Sum(o => o.Hashes)));
            Field("computerPresses", Number(_outcomes.Sum(o => o.ComputerPresses)));
            Field("negativeControl", List(_control.Select(Entry)));
            Field("vectors", $"{{ \"rows\": {Number(_vectorRows)}, \"mismatches\": {Number(_vectorMismatches)}, \"first\": {Quote(_firstVectorMismatch)} }}");
            if (_probe != null)
            {
                Field("probe", $"{{ \"version\": {Number(MathProbe.Version)}, \"blockSize\": {Number(MathProbe.BlockSize)}, " +
                    $"\"constants\": {Bits(_probe.Constants)}, \"witnesses\": {Bits(_probe.Witnesses)} }}");
                Field("operations", List(_probe.Operations.Select(o =>
                    $"{{ \"id\": {Quote(o.Id)}, \"inputHash\": {Quote(o.InputHash)}, \"blocks\": {Quote(string.Concat(o.BlockHashes))} }}")));
            }
            Field("races", List(_outcomes.Select(Entry)), true);
            return b.Append("}\n").ToString();
        }

        private static string Entry(CorpusOutcome o)
        {
            var b = new StringBuilder($"{{ \"set\": {Quote(o.Set)}, \"id\": {Quote(o.Id)}, \"status\": {Quote(o.Status)}, \"tickHashes\": {Number(o.Hashes)}, " +
                $"\"computerPresses\": {Number(o.ComputerPresses)}, \"finalHash\": {Quote(o.FinalHash)}, \"hashesSha256\": {Quote(o.HashesSha256)}, " +
                $"\"stepUs\": {o.StepMicroseconds.ToString("0.###", CultureInfo.InvariantCulture)}");
            if (o.Tick.HasValue) b.Append(", \"tick\": ").Append(Number(o.Tick.Value));
            void Optional(string name, string value)
            {
                if (value != null) b.Append(", ").Append(Quote(name)).Append(": ").Append(Quote(value));
            }
            Optional("expected", o.Expected);
            Optional("actual", o.Actual);
            Optional("detail", o.Detail);
            Optional("previousCheckpoint", o.PreviousCheckpoint);
            Optional("checkpoint", o.Checkpoint);
            return b.Append(" }").ToString();
        }

        private static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);

        private static string Quote(string value)
        {
            if (value == null) return "null";
            var b = new StringBuilder("\"");
            foreach (char c in value)
            {
                if (c == '"' || c == '\\') b.Append('\\').Append(c);
                else if (c < 0x20) b.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                else b.Append(c);
            }
            return b.Append('"').ToString();
        }
    }
}
