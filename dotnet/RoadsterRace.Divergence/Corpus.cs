using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using RoadsterRace.Core.Geometry;
using RoadsterRace.Core.Simulation;
using RoadsterRace.Core.Track;

namespace RoadsterRace.Divergence
{
    // NET-02.3.1: the full-corpus run, one per CI leg. It replays every race of both U2 fixture sets, goes on after a
    // failure, and writes a report that lists each race that does not match. The other fixture sets (CPU routes, rules,
    // checkpoints, math and query vectors) are checked by the tests of the same leg.
    public static partial class Program
    {
        // The races each set must hold, so that a shortened index cannot pass as a full run.
        private static readonly (string Set, int Races)[] Sets = { ("corpus-u2", 46), ("solo-u2", 34) };
        private const int TamperedTick = 100;

        private sealed class Outcome
        {
            public string Set, Id, Detail, Expected, Actual;
            /// <summary>"match", "divergence", "incomplete", "cpu-presses" or "error".</summary>
            public string Status = "match";
            public double? Tick;
            public double Hashes;
            public int ComputerPresses;
        }

        private static int Corpus(string[] args)
        {
            string output = Path.Combine(Path.GetTempPath(), "roadster-corpus"), expectArch = null;
            bool control = false;
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "--negative-control") { control = true; continue; }
                string value = i + 1 < args.Length ? args[i + 1] : throw new ArgumentException(args[i] + " needs a value");
                switch (args[i])
                {
                    case "--out": output = value; break;
                    case "--expect-arch": expectArch = value; break;
                    default: throw new ArgumentException("unknown option " + args[i]);
                }
                i++;
            }
            string root = Root();
            Directory.CreateDirectory(output);
            var problems = new List<string>();
            string architecture = RuntimeInformation.ProcessArchitecture.ToString();
            if (expectArch != null && !string.Equals(architecture, expectArch, StringComparison.OrdinalIgnoreCase))
                problems.Add($"this process is {architecture}, not the expected {expectArch}");
            if (control) return NegativeControl(root, output, problems);

            var outcomes = new List<Outcome>();
            foreach (var (set, races) in Sets) RunSet(root, set, races, output, outcomes, problems);
            var report = Report(outcomes, problems);
            WriteReport(output, report, Markdown(report));
            return problems.Count == 0 && outcomes.All(o => o.Status == "match") ? 0 : 1;
        }

        private static void RunSet(string root, string set, int races, string output, List<Outcome> outcomes, List<string> problems)
        {
            string directory = Path.Combine(root, "fixtures", "net", set);
            List<string> listed;
            Dictionary<string, TrackDefinition> circuits;
            try
            {
                using var index = JsonDocument.Parse(File.ReadAllText(Path.Combine(directory, "index.json")));
                listed = Listed(index).ToList();
                circuits = Circuits(Tracks(root), index);
            }
            catch (Exception e)
            {
                problems.Add($"{set}: no race ran, the index or the tracks do not load: {e.GetType().Name}: {e.Message}");
                return;
            }
            if (listed.Count != races || listed.Distinct(StringComparer.Ordinal).Count() != races)
                problems.Add($"{set}: the index lists {listed.Count} races, expected {races} different ones");
            var unlisted = Directory.GetFiles(directory, "*.json.gz")
                .Select(f => Path.GetFileName(f).Replace(".json.gz", ""))
                .Except(listed, StringComparer.Ordinal).OrderBy(n => n, StringComparer.Ordinal).ToArray();
            if (unlisted.Length > 0) problems.Add($"{set}: recordings missing from the index: {string.Join(", ", unlisted)}");
            foreach (string id in listed)
            {
                var outcome = Run(root, set, id, circuits, output, null);
                outcomes.Add(outcome);
                Console.WriteLine(Describe(outcome));
            }
        }

        // One race. Any exception becomes a listed failure: a line that stops compiling on one architecture is a divergence
        // too, and must not hide the races after it.
        private static Outcome Run(string root, string set, string id, Dictionary<string, TrackDefinition> circuits, string output,
            Action<Recorded> tamper)
        {
            var outcome = new Outcome { Set = set, Id = id };
            try
            {
                string path = Path.Combine(root, "fixtures", "net", set, id + ".json.gz");
                var race = set == "solo-u2" ? LoadSolo(path) : Load(path);
                tamper?.Invoke(race);
                var track = circuits[race.Circuit];
                var (result, _, log) = ReplayRecorded(id, race, track, new TrackQueries(track));
                outcome.Hashes = result.Incomplete != null && result.Steps == 0 ? 0 : result.Steps + 1;
                outcome.ComputerPresses = log.Count;
                if (result.Incomplete != null)
                {
                    outcome.Status = "incomplete";
                    outcome.Detail = result.Incomplete;
                }
                else if (result.Divergence != null)
                {
                    var d = result.Divergence;
                    outcome.Status = "divergence";
                    outcome.Tick = d.Tick;
                    outcome.Expected = d.Expected;
                    outcome.Actual = d.Actual;
                    // The port's state on both sides of the divergent tick, for the compare command.
                    foreach (var snapshot in new[] { d.Previous, d.Snapshot })
                        if (snapshot != null)
                            File.WriteAllText(Path.Combine(output, $"{id}-tick{snapshot.Tick.ToString(CultureInfo.InvariantCulture)}.csharp.json"), Encode(snapshot));
                }
                else if (race.ComputerPresses != null && !log.SequenceEqual(race.ComputerPresses))
                {
                    int shared = Math.Min(log.Count, race.ComputerPresses.Count), at = 0;
                    while (at < shared && log[at] == race.ComputerPresses[at]) at++;
                    outcome.Status = "cpu-presses";
                    outcome.Tick = at < log.Count ? log[at].Tick : race.ComputerPresses[at].Tick;
                    outcome.Detail = $"{log.Count} CPU presses issued, {race.ComputerPresses.Count} recorded, first difference at press {at}";
                }
            }
            catch (Exception e)
            {
                outcome.Status = "error";
                outcome.Detail = $"{e.GetType().Name}: {e.Message}";
            }
            return outcome;
        }

        private static string Describe(Outcome o) => o.Status == "match"
            ? $"{o.Set}/{o.Id}: {o.Hashes.ToString(CultureInfo.InvariantCulture)} tick hashes match"
            : $"{o.Set}/{o.Id}: {o.Status.ToUpperInvariant()}" +
                (o.Tick == null ? "" : $" at tick {o.Tick.Value.ToString(CultureInfo.InvariantCulture)}") +
                (o.Expected == null ? "" : $" (expected {o.Expected}, actual {o.Actual})") +
                (o.Detail == null ? "" : $" {o.Detail}");

        private static JsonObject Entry(Outcome o)
        {
            var entry = new JsonObject { ["set"] = o.Set, ["id"] = o.Id, ["status"] = o.Status, ["tickHashes"] = o.Hashes };
            if (o.Tick != null) entry["tick"] = o.Tick.Value;
            if (o.Expected != null) { entry["expected"] = o.Expected; entry["actual"] = o.Actual; }
            if (o.Detail != null) entry["detail"] = o.Detail;
            return entry;
        }

        private static JsonObject Report(List<Outcome> outcomes, List<string> problems)
        {
            var sets = new JsonArray();
            foreach (var group in outcomes.GroupBy(o => o.Set))
                sets.Add(new JsonObject
                {
                    ["set"] = group.Key, ["races"] = group.Count(), ["matched"] = group.Count(o => o.Status == "match"),
                    ["tickHashes"] = group.Sum(o => o.Hashes), ["computerPresses"] = group.Sum(o => o.ComputerPresses),
                });
            return new JsonObject
            {
                ["runtime"] = RuntimeInformation.FrameworkDescription, ["os"] = RuntimeInformation.OSDescription,
                ["architecture"] = RuntimeInformation.ProcessArchitecture.ToString(), ["processors"] = Environment.ProcessorCount,
                ["commit"] = Environment.GetEnvironmentVariable("GITHUB_SHA"),
                ["races"] = outcomes.Count, ["matched"] = outcomes.Count(o => o.Status == "match"),
                ["tickHashes"] = outcomes.Sum(o => o.Hashes),
                ["sets"] = sets,
                ["problems"] = new JsonArray(problems.Select(p => (JsonNode)p).ToArray()),
                ["failures"] = new JsonArray(outcomes.Where(o => o.Status != "match").Select(o => (JsonNode)Entry(o)).ToArray()),
                ["list"] = new JsonArray(outcomes.Select(o => (JsonNode)Entry(o)).ToArray()),
            };
        }

        private static string Markdown(JsonObject report)
        {
            var text = new StringBuilder();
            var failures = report["failures"].AsArray();
            var problems = report["problems"].AsArray();
            text.Append($"## Full-corpus determinism report (NET-02.3.1): {report["architecture"]}\n\n");
            text.Append(failures.Count == 0 && problems.Count == 0
                ? $"**0 divergences**: all {report["races"]} races match, {report["tickHashes"]} tick hashes compared.\n\n"
                : $"**{failures.Count} of {report["races"]} races do not match; run problems: {problems.Count}.**\n\n");
            text.Append($"- OS: {report["os"]}\n- Runtime: {report["runtime"]}, {report["processors"]} logical processors\n");
            text.Append($"- Commit: {report["commit"]?.ToString() ?? "not set (local run)"}\n\n");
            text.Append("| Set | Races | Match | Tick hashes compared | CPU presses |\n| --- | --- | --- | --- | --- |\n");
            foreach (var set in report["sets"].AsArray())
                text.Append($"| {set["set"]} | {set["races"]} | {set["matched"]} | {set["tickHashes"]} | {set["computerPresses"]} |\n");
            if (problems.Count > 0)
            {
                text.Append("\n### Run problems\n\n");
                foreach (var problem in problems) text.Append($"- {Cell(problem)}\n");
            }
            text.Append("\n### Divergences\n\n");
            if (failures.Count == 0) text.Append("None.\n");
            else
            {
                text.Append("| Set | Race | Status | First tick | Expected | Actual | Detail |\n| --- | --- | --- | --- | --- | --- | --- |\n");
                foreach (var f in failures)
                    text.Append($"| {f["set"]} | {f["id"]} | {f["status"]} | {f["tick"]} | {f["expected"]} | {f["actual"]} | {Cell(f["detail"])} |\n");
            }
            return text.ToString();
        }

        // An exception message may hold line breaks or pipes, which would break the table.
        private static string Cell(JsonNode value) => value?.ToString().Replace("\r", " ").Replace("\n", " ").Replace("|", "\\|") ?? "";

        private static void WriteReport(string output, JsonObject report, string markdown)
        {
            File.WriteAllText(Path.Combine(output, "report.json"), report.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
            File.WriteAllText(Path.Combine(output, "report.md"), markdown);
            Console.WriteLine();
            Console.WriteLine(markdown);
            Console.WriteLine($"report: {Path.Combine(output, "report.json")}");
        }

        // The runner must be able to fail. Four tampered runs, then the written report is read back: it must list exactly
        // these four, with the altered tick of both hash cases. The process still has to be the expected architecture.
        private static int NegativeControl(string root, string output, List<string> problems)
        {
            string directory = Path.Combine(output, "negative-control");
            Directory.CreateDirectory(directory);
            var outcomes = new List<Outcome>();
            var expected = new List<(string Set, string Id, string Status)>();
            var altered = new Dictionary<string, (string Recorded, string Tampered)>(StringComparer.Ordinal);
            var loaded = new Dictionary<string, (List<string> Ids, Dictionary<string, TrackDefinition> Circuits)>();
            foreach (var (set, _) in Sets)
            {
                using var index = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "fixtures", "net", set, "index.json")));
                loaded[set] = (Listed(index).ToList(), Circuits(Tracks(root), index));
            }

            void Check(string set, string id, string status, Action<Recorded> tamper)
            {
                outcomes.Add(Run(root, set, id, loaded[set].Circuits, directory, tamper));
                expected.Add((set, id, status));
            }

            // One recorded hash of one race in each set.
            foreach (var (set, _) in Sets)
            {
                string id = loaded[set].Ids[0];
                Check(set, id, "divergence", race =>
                {
                    var hashes = race.Hashes.ToCharArray();
                    int at = TamperedTick * 16;
                    string recorded = race.Hashes.Substring(at, 16);
                    hashes[at] = hashes[at] == '0' ? '1' : '0';
                    race.Hashes = new string(hashes);
                    altered[set] = (recorded, race.Hashes.Substring(at, 16));
                });
            }
            // One recorded CPU press removed, from the next Solo race that has one.
            string pressed = loaded["solo-u2"].Ids.Skip(1)
                .First(id => LoadSolo(Path.Combine(root, "fixtures", "net", "solo-u2", id + ".json.gz")).ComputerPresses.Count > 0);
            Check("solo-u2", pressed, "cpu-presses", race => race.ComputerPresses.RemoveAt(0));
            // A recording that is not there.
            Check("corpus-u2", "negative-control-missing", "error", null);

            var report = Report(outcomes, problems);
            WriteReport(directory, report, Markdown(report));
            var written = JsonNode.Parse(File.ReadAllText(Path.Combine(directory, "report.json")));
            var listed = written["failures"].AsArray()
                .Select(f => ((string)f["set"], (string)f["id"], (string)f["status"])).ToList();
            var wrong = new List<string>(problems);
            if (!listed.SequenceEqual(expected))
                wrong.Add($"the report lists {listed.Count} failures, not exactly the {expected.Count} tampered runs: {string.Join("; ", listed)}");
            foreach (var f in written["failures"].AsArray().Where(f => (string)f["status"] == "divergence"))
            {
                var (recorded, tampered) = altered[(string)f["set"]];
                if ((double)f["tick"] != TamperedTick || (string)f["expected"] != tampered || (string)f["actual"] != recorded)
                    wrong.Add($"{f["set"]}/{f["id"]}: expected the altered hash at tick {TamperedTick}");
            }
            foreach (string line in wrong) Console.Error.WriteLine("negative control: " + line);
            Console.WriteLine(wrong.Count == 0
                ? $"negative control passed: the report lists exactly the {expected.Count} tampered runs"
                : "negative control FAILED");
            return wrong.Count == 0 ? 0 : 1;
        }
    }
}
