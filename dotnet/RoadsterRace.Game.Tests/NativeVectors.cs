using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using RoadsterRace.Core.Host;
using RoadsterRace.Core.Route;
using RoadsterRace.Core.Track;
using Xunit;

namespace RoadsterRace.Game.Tests
{
    /// <summary>
    /// The answers recorded from the web in fixtures/native (format: its README) and the published circuits. Numbers are
    /// compared bit for bit, because the shortest text in those files reads back to the same double.
    /// </summary>
    internal static class NativeVectors
    {
        internal sealed class Case
        {
            public string Id, Kind, Function, Difference;
            public JsonElement Input, Expected;
        }

        private static readonly Lazy<string> Repository = new Lazy<string>(() =>
        {
            for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
                if (Directory.Exists(Path.Combine(dir.FullName, "fixtures", "native"))) return dir.FullName;
            throw new DirectoryNotFoundException("fixtures/native not found above " + AppContext.BaseDirectory);
        });

        internal static string FilePath(params string[] parts) => Path.Combine(parts.Prepend(Repository.Value).ToArray());

        internal static string Unzip(params string[] parts)
        {
            using var gzip = new GZipStream(File.OpenRead(FilePath(parts)), CompressionMode.Decompress);
            using var reader = new StreamReader(gzip, new UTF8Encoding(false));
            return reader.ReadToEnd();
        }

        /// <summary>All cases of a module, after checking its text against the digest in the index.</summary>
        internal static (JsonElement Shared, List<Case> Cases) Load(string module)
        {
            string text = Unzip("fixtures", "native", module + ".json.gz");
            using var index = JsonDocument.Parse(File.ReadAllText(FilePath("fixtures", "native", "index.json")));
            string digest = index.RootElement.GetProperty("files").EnumerateArray()
                .Single(f => f.GetProperty("file").GetString() == module + ".json.gz").GetProperty("sha256").GetString();
            Assert.Equal(digest, Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text))));
            var root = JsonDocument.Parse(text).RootElement;
            var cases = root.GetProperty("cases").EnumerateArray().Select(c => new Case
            {
                Id = c.GetProperty("id").GetString(), Kind = c.GetProperty("kind").GetString(), Function = c.GetProperty("fn").GetString(),
                Difference = c.TryGetProperty("difference", out var d) ? d.GetString() : null,
                Input = c.GetProperty("input"), Expected = c.GetProperty("expected"),
            }).ToList();
            return (root.TryGetProperty("shared", out var shared) ? shared : default, cases);
        }

        private static readonly Lazy<TrackCatalog> Catalog = new Lazy<TrackCatalog>(() =>
        {
            string Read(string file) => File.ReadAllText(FilePath("fixtures", "reference", "tracks", file));
            using var index = JsonDocument.Parse(File.ReadAllText(FilePath("fixtures", "native", "index.json")));
            var sums = index.RootElement.GetProperty("trackChecksums").EnumerateObject().ToDictionary(e => e.Name, e => e.Value.GetString());
            return TrackCatalog.Load(Read("index.json"), sums, Read);
        });

        private static readonly ConcurrentDictionary<string, DrawingQueries> Queries = new ConcurrentDictionary<string, DrawingQueries>();
        private static readonly ConcurrentDictionary<string, RouteCompiler> Compilers = new ConcurrentDictionary<string, RouteCompiler>();

        internal static IReadOnlyList<CanonicalTrack> Circuits => Catalog.Value.Circuits;
        internal static CanonicalTrack Circuit(string id) => Circuits.Single(c => c.Definition.Id == id);
        internal static DrawingQueries Course(string id) => Queries.GetOrAdd(id, _ => new DrawingQueries(Circuit(id).Definition));
        internal static RouteCompiler Compiler(string id) => Compilers.GetOrAdd(id, _ => new RouteCompiler(Circuit(id).Definition));

        // -------------------------------------------------------------------------------------------------- values

        internal static bool Missing(JsonElement e) => e.ValueKind == JsonValueKind.Null || e.ValueKind == JsonValueKind.Undefined;

        internal static JsonElement Get(JsonElement e, string name) => e.TryGetProperty(name, out var value) ? value : default;

        /// <summary>A number, or the texts "Infinity" and "NaN", for which JSON has no form.</summary>
        internal static double Number(JsonElement e) => e.ValueKind != JsonValueKind.String ? e.GetDouble()
            : e.GetString() switch { "Infinity" => double.PositiveInfinity, "NaN" => double.NaN, var other => throw new FormatException(other) };

        internal static void Same(JsonElement expected, double? actual, string label)
        {
            if (Missing(expected)) { Assert.True(!actual.HasValue, $"{label}: expected nothing, got {actual:R}"); return; }
            Assert.True(actual.HasValue, label + ": missing");
            double wanted = Number(expected);
            Assert.True(BitConverter.DoubleToInt64Bits(wanted) == BitConverter.DoubleToInt64Bits(actual.Value), $"{label}: expected {wanted:R}, got {actual:R}");
        }

        internal static void Same(JsonElement expected, string actual, string label) =>
            Assert.True((Missing(expected) ? null : expected.GetString()) == actual, $"{label}: expected {expected}, got {actual}");

        internal static void Same(JsonElement expected, IReadOnlyList<int> actual, string label) =>
            Assert.True(expected.EnumerateArray().Select(e => e.GetInt32()).SequenceEqual(actual), $"{label}: expected {expected}, got [{string.Join(",", actual)}]");

        /// <summary>A row in sampleFields order: x, z, time, inputTime, y, courseProgress, sectionId. Trailing nulls are left out.</summary>
        internal static DrawSample Sample(JsonElement row, double? time = null)
        {
            int n = row.GetArrayLength();
            double? At(int i) => i < n && !Missing(row[i]) ? Number(row[i]) : (double?)null;
            return new DrawSample(new TrackPoint(At(0).Value, At(1).Value, At(4), n > 6 ? row[6].GetString() : null, At(5)), At(2) ?? time ?? 0, At(3));
        }

        internal static DrawSample[] Samples(JsonElement rows) => rows.EnumerateArray().Select(r => Sample(r)).ToArray();

        internal static void SameSamples(JsonElement rows, IReadOnlyList<DrawSample> actual, string label)
        {
            Assert.True(rows.GetArrayLength() == actual.Count, $"{label}: expected {rows.GetArrayLength()} samples, got {actual.Count}");
            for (int i = 0; i < actual.Count; i++)
            {
                var wanted = Sample(rows[i]);
                var got = actual[i];
                Assert.True(Bits(wanted).SequenceEqual(Bits(got)) && wanted.Point.SectionId == got.Point.SectionId, $"{label}: sample {i} expected {rows[i]}, got {got.Point.X:R}, {got.Point.Z:R}, {got.Time:R}");
            }
        }

        private static IEnumerable<long> Bits(DrawSample s) => new double?[] { s.Point.X, s.Point.Z, s.Time, s.InputTime, s.Point.Y, s.Point.CourseProgress }
            .Select(v => v.HasValue ? BitConverter.DoubleToInt64Bits(v.Value) : 0x7ff8000000000000L);

        // -------------------------------------------------------------------------------------------------- digests

        /// <summary>digest in tools/drawing-traces.ts: each used column in a fixed order, as little-endian doubles.</summary>
        private static (int Count, string[] Fields, string Sha256) Digest(int count, (string Name, Func<int, double?> Value)[] numbers, Func<int, string> section)
        {
            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            var fields = new List<string>();
            foreach (var (name, value) in numbers)
            {
                if (!Enumerable.Range(0, count).Any(i => value(i).HasValue)) continue;
                fields.Add(name);
                hash.AppendData(Encoding.UTF8.GetBytes(name + "\0"));
                for (int i = 0; i < count; i++)
                    hash.AppendData(BitConverter.GetBytes(value(i) is double v ? BitConverter.DoubleToInt64Bits(v) : 0x7ff8000000000000L));
            }
            if (Enumerable.Range(0, count).Any(i => section(i) != null))
            {
                fields.Add("sectionId");
                hash.AppendData(Encoding.UTF8.GetBytes("sectionId\0" + string.Join("\n", Enumerable.Range(0, count).Select(i => section(i) ?? "")) + "\0"));
            }
            return (count, fields.ToArray(), Convert.ToHexStringLower(hash.GetHashAndReset()));
        }

        internal static (int Count, string[] Fields, string Sha256) Digest(IReadOnlyList<DrawSample> s) => Digest(s.Count, new (string, Func<int, double?>)[]
        {
            ("x", i => s[i].Point.X), ("z", i => s[i].Point.Z), ("y", i => s[i].Point.Y), ("courseProgress", i => s[i].Point.CourseProgress),
            ("time", i => s[i].Time), ("inputTime", i => s[i].InputTime),
        }, i => s[i].Point.SectionId);

        private static (int Count, string[] Fields, string Sha256) Digest(IReadOnlyList<RoutePoint> p) => Digest(p.Count, new (string, Func<int, double?>)[]
        {
            ("x", i => p[i].Point.X), ("z", i => p[i].Point.Z), ("y", i => p[i].Point.Y), ("courseProgress", i => p[i].Point.CourseProgress),
            ("distance", i => p[i].Distance), ("desiredSpeed", i => p[i].DesiredSpeed), ("curvature", i => p[i].Curvature),
        }, i => p[i].Point.SectionId);

        internal static void SameDigest(JsonElement expected, (int Count, string[] Fields, string Sha256) actual, string label)
        {
            Assert.True(expected.GetProperty("count").GetInt32() == actual.Count, $"{label}: expected {expected.GetProperty("count")} points, got {actual.Count}");
            if (expected.TryGetProperty("fields", out var fields))
                Assert.True(fields.EnumerateArray().Select(f => f.GetString()).SequenceEqual(actual.Fields), $"{label}: expected {fields}, got {string.Join(",", actual.Fields)}");
            Assert.True(expected.GetProperty("sha256").GetString() == actual.Sha256, label + ": digest");
        }

        /// <summary>A compiler answer against the web's: the outcome, the message, and digests of the line and its trims.</summary>
        internal static void SameCompiled(JsonElement expected, RouteResult actual, string label)
        {
            Assert.True(expected.GetProperty("ok").GetBoolean() == actual.Ok, $"{label}: {actual.Message ?? "accepted"}");
            if (!actual.Ok)
            {
                Same(expected.GetProperty("message"), actual.Message, label + " message");
                SamePoint(Get(expected, "point"), actual.Point, label + " point");
                return;
            }
            var route = actual.Route;
            foreach (var field in expected.GetProperty("route").EnumerateObject())
            {
                string name = label + " " + field.Name;
                var value = field.Value;
                switch (field.Name)
                {
                    case "version": Assert.Equal(value.GetInt32(), route.Version); break;
                    case "trackId": Same(value, route.TrackId, name); break;
                    case "trackVersion": Assert.Equal(value.GetInt32(), route.TrackVersion); break;
                    case "length": Same(value, route.Length, name); break;
                    case "drawingDuration": Same(value, route.DrawingDuration, name); break;
                    case "points": SameDigest(value, Digest(route.Points), name); break;
                    case "cleanup":
                        Assert.Equal(value.GetProperty("removedPoints").GetInt32(), route.RemovedPoints);
                        Same(value.GetProperty("removedSeconds"), route.RemovedSeconds, name);
                        break;
                    case "jumps": Assert.Equal(value.EnumerateArray().Select(j => j.GetString()), route.Jumps); break;
                    case "hopShortcuts": SameList(value, route.HopShortcuts, (e, h) => { Same(e.GetProperty("id"), h.Id, name); Same(e.GetProperty("entryDistance"), h.EntryDistance, name); Same(e.GetProperty("exitDistance"), h.ExitDistance, name); }); break;
                    case "hazards": SameList(value, route.Hazards, (e, h) => { Same(e.GetProperty("from"), h.From, name); Same(e.GetProperty("to"), h.To, name); Same(e.GetProperty("course"), h.Course, name); Same(e.GetProperty("kind"), h.Kind, name); }); break;
                    case "crossings": SameList(value, route.Crossings, (e, c) => { Same(e.GetProperty("id"), c.Id, name); Same(e.GetProperty("entryDistance"), c.EntryDistance, name); Same(e.GetProperty("exitDistance"), c.ExitDistance, name); Same(e.GetProperty("activation"), c.Activation, name); }); break;
                    default: throw new InvalidOperationException("Unknown route field " + field.Name);
                }
            }
            var trim = expected.GetProperty("trim");
            SameDigest(trim.GetProperty("leadIn"), Digest(actual.Drawing.LeadIn), label + " lead-in");
            SameDigest(trim.GetProperty("tail"), Digest(actual.Drawing.Tail), label + " tail");
            Assert.Equal(trim.GetProperty("joined").GetBoolean(), actual.Drawing.Joined);
        }

        private static void SameList<T>(JsonElement expected, IReadOnlyList<T> actual, Action<JsonElement, T> compare)
        {
            Assert.Equal(expected.GetArrayLength(), actual?.Count ?? 0);
            int i = 0;
            foreach (var e in expected.EnumerateArray()) compare(e, actual[i++]);
        }

        /// <summary>The web also keeps the time of some rejected points, which nothing reads.</summary>
        internal static void SamePoint(JsonElement expected, TrackPoint? actual, string label)
        {
            if (Missing(expected)) { Assert.True(!actual.HasValue, label + ": expected none"); return; }
            Assert.True(actual.HasValue, label + ": missing");
            Same(expected.GetProperty("x"), actual.Value.X, label + ".x");
            Same(expected.GetProperty("z"), actual.Value.Z, label + ".z");
        }
    }
}
