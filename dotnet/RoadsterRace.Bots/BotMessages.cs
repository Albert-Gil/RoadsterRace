using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using RoadsterRace.Room;

namespace RoadsterRace.Bots
{
    /// <summary>
    /// A client's side of the JSON (docs/NET_PROTOCOL_V1.md): writes client messages and checks server messages field by field,
    /// with the problem texts of tools/duel-audit/net-messages.ts.
    /// </summary>
    internal static class BotMessages
    {
        // ---- Client to server.

        public static byte[] Write(ClientMessage message)
        {
            var m = new JsonObject { ["ns"] = "rr-native", ["v"] = 2 };
            switch (message)
            {
                case Join j:
                    m["t"] = "join";
                    m["versions"] = new JsonObject { ["protocol"] = j.Versions.Protocol, ["rules"] = j.Versions.Rules, ["compiler"] = j.Versions.Compiler, ["contact"] = j.Versions.Contact,
                        ["track"] = new JsonObject { ["id"] = j.Versions.TrackId, ["version"] = j.Versions.TrackVersion }, ["stateHash"] = j.Versions.StateHash };
                    m["room"] = j.Room;
                    m["name"] = j.Name;
                    m["paint"] = j.Paint;
                    if (j.Circuit != null) m["circuit"] = j.Circuit;
                    if (j.Laps != null) m["laps"] = j.Laps;
                    if (j.Seats != null) m["seats"] = j.Seats;
                    if (j.SeatId != null) m["seatId"] = j.SeatId;
                    if (j.SeatKey != null) m["seatKey"] = j.SeatKey;
                    break;
                case Line l: m["t"] = "line"; m["round"] = l.Round; m["seat"] = l.Seat; m["samples"] = l.Samples; break;
                case Press p: m["t"] = "press"; m["round"] = p.Round; m["seat"] = p.Seat; m["tick"] = p.Tick; m["ability"] = p.Ability == Ability.Hop ? "hop" : "thrust"; m["sequence"] = p.Sequence; break;
                case Ping p: m["t"] = "ping"; m["id"] = p.Id; m["clientMs"] = p.ClientMs; break;
                case Resync r: m["t"] = "resync"; m["round"] = r.Round; m["tick"] = r.Tick; break;
                case Leave _: m["t"] = "leave"; break;
                default: throw new ArgumentException(message.GetType().Name);
            }
            return JsonSerializer.SerializeToUtf8Bytes(m);
        }

        // ---- Server to client.

        /// <summary>One failed check of <see cref="Read"/>.</summary>
        private sealed class Wrong : Exception { public Wrong(string problem) : base(problem) { } }

        private const int MaxStateChars = 8192, StateHeaderBytes = 16;
        private static readonly Regex Hash = new Regex("^[0-9a-f]{16}\\z"), Base64 = new Regex("^[A-Za-z0-9+/]+={0,2}\\z");
        private static readonly string[] Reasons = { "namespace", "version-mismatch", "room-full", "room-not-found", "invite-expired", "bad-message", "bad-line", "not-your-seat" };
        private static readonly string[] Outcomes = { "fired", "recharging", "unavailable", "too-late", "too-early", "duplicate", "not-racing" };

        /// <summary>The message, or null with the first check that failed.</summary>
        public static ServerMessage Read(ReadOnlySpan<byte> json, out string problem)
        {
            problem = null;
            try { return Read(JsonNode.Parse(json) as JsonObject ?? throw new Wrong("not an object")); }
            catch (Wrong e) { problem = e.Message; }
            catch (JsonException) { problem = "not JSON"; }
            return null;
        }

        private static ServerMessage Read(JsonObject m)
        {
            if (Kind(m["ns"]) != JsonValueKind.String || (string)m["ns"] != "rr-native") throw new Wrong("ns");
            if (Kind(m["v"]) != JsonValueKind.Number || (double)m["v"] != 2) throw new Wrong("v");
            switch (Kind(m["t"]) == JsonValueKind.String ? (string)m["t"] : null)
            {
                case "welcome":
                    return new Welcome(Small(m["seat"]), Text(m["seatId"]), Text(m["seatKey"]), Text(m["room"]), Small(m["host"]), Small(m["round"]), Whole(m["lastSequence"]), Versions(m["versions"]));
                case "reject":
                    return new Reject(OneOf(m["reason"], Reasons), m.ContainsKey("detail") ? Text(m["detail"]) : null, m.ContainsKey("server") ? Versions(m["server"]) : null);
                case "start": return ReadStart(m);
                case "pong":
                    double fraction = Number(m["fraction"]);
                    if (!(fraction >= 0 && fraction < 1)) throw new Wrong("fields");
                    return new Pong(Text(m["id"]), Number(m["clientMs"]), Whole(m["tick"], long.MinValue), fraction);
                case "relay": return new Relay(Small(m["round"], 1), Small(m["seat"]), ReadAbility(m["ability"]), Whole(m["sequence"], 1), Whole(m["tick"]));
                case "press-result":
                    return new PressResult(Whole(m["round"], 1), Whole(m["sequence"], 1), ReadAbility(m["ability"]), OneOf(m["outcome"], Outcomes), Whole(m["tick"]));
                case "checksum": return new Checksum(Small(m["round"], 1), Whole(m["tick"]), ReadHash(m["hash"]));
                case "checkpoint": return ReadCheckpoint(m);
                case "finish":
                    var places = List(m["standings"], 1).Select(p => new FinishPlace(Small(p["seat"]), Small(p["rank"], 1),
                        p.ContainsKey("finishMs") && p["finishMs"] == null ? (long?)null : Whole(p["finishMs"]), Whole(p["progressCm"]))).ToArray();
                    return new Finish(Small(m["round"], 1), Whole(m["tick"]), places);
                default: throw new Wrong("type");
            }
        }

        private static Start ReadStart(JsonObject m)
        {
            int round = Small(m["round"], 1), laps = Small(m["laps"], 1), countdown = Small(m["countdownTicks"]), rotation = Small(m["gridRotation"]);
            string circuit = Text(m["circuit"]);
            var t = Object(m["timing"]);
            var timing = new Timing(Small(t["lateTicks"]), Small(t["earlyTicks"]), Small(t["checksumEvery"], 1), Small(t["checkpointEvery"], 1), Small(t["marginTicks"]));
            var lines = List(m["lines"], 1).Select(l => (Seat: Small(l["seat"]), Samples: Text(l["samples"]))).ToArray();
            if (timing.LateTicks < 1 || timing.EarlyTicks < 1 || timing.MarginTicks >= timing.EarlyTicks) throw new Wrong("timing");
            for (int seat = 0; seat < lines.Length; seat++) if (lines[seat].Seat != seat) throw new Wrong("lines: one per seat, in seat order");
            foreach (var (_, samples) in lines) if (DrawnLine.Decode(samples, out string problem) == null) throw new Wrong(problem);
            return new Start(round, circuit, laps, countdown, rotation, timing, lines.Select(l => l.Samples).ToArray());
        }

        private static Checkpoint ReadCheckpoint(JsonObject m)
        {
            int round = Small(m["round"], 1);
            string reason = OneOf(m["reason"], "scheduled", "resync", "bootstrap"), hash = ReadHash(m["hash"]), state = Text(m["state"]);
            long tick = Whole(m["tick"]);
            var acks = List(m["acks"], 0).Select(a => (Seat: Small(a["seat"]), Sequence: Whole(a["sequence"]))).ToArray();
            var pending = List(m["pending"], 0).Select(p => new PendingPress(Small(p["seat"]), ReadAbility(p["ability"]), Whole(p["sequence"], 1), Whole(p["tick"]))).ToArray();

            // Section 7.1, step 2: what the 16 bytes before the state say.
            if (state.Length > MaxStateChars) throw new Wrong("state: too long");
            if (state.Length % 4 != 0 || !Base64.IsMatch(state)) throw new Wrong("state: not base64");
            byte[] bytes = Convert.FromBase64String(state);
            if (Convert.ToBase64String(bytes) != state) throw new Wrong("state: not base64");
            if (bytes.Length < StateHeaderBytes || bytes[0] != 0xc1) throw new Wrong("state: not a checkpoint");
            if (bytes[1] != 1) throw new Wrong("state: layout version");
            if (BinaryPrimitives.ReadUInt64LittleEndian(bytes.AsSpan(4)).ToString("x16") != hash) throw new Wrong("state: another hash");

            // Step 3: one cursor per car, and pending presses that fit them.
            int cars = bytes[2];
            if (acks.Length != cars) throw new Wrong("acks: one per seat");
            if (acks.Any(a => a.Seat >= cars) || acks.Select(a => a.Seat).Distinct().Count() != cars) throw new Wrong("acks: seat cursor");
            var bySeat = acks.OrderBy(a => a.Seat).Select(a => a.Sequence).ToArray();
            for (int i = 0; i < pending.Length; i++)
            {
                var p = pending[i];
                if (p.Seat >= cars) throw new Wrong("pending entry");
                if (p.Tick < tick) throw new Wrong("pending before checkpoint tick");
                if (p.Sequence > bySeat[p.Seat]) throw new Wrong("pending beyond its seat cursor");
                if (pending.Take(i).Any(q => q.Seat == p.Seat && (q.Ability == p.Ability || q.Sequence == p.Sequence))) throw new Wrong("pending duplicate");
                if (i > 0 && !Before(pending[i - 1], p)) throw new Wrong("pending order");
            }
            return new Checkpoint(round, reason, tick, hash, state, bySeat, pending);
        }

        /// <summary>Section 6.2: the order in which waiting presses act.</summary>
        internal static bool Before(PendingPress a, PendingPress b) =>
            a.Tick != b.Tick ? a.Tick < b.Tick : a.Seat != b.Seat ? a.Seat < b.Seat : a.Ability == Ability.Hop && b.Ability == Ability.Thrust;

        // ---- Fields.

        private static JsonValueKind Kind(JsonNode value) => value?.GetValueKind() ?? JsonValueKind.Null;
        private static JsonObject Object(JsonNode value) => value as JsonObject ?? throw new Wrong("fields");

        private static List<JsonObject> List(JsonNode value, int min) =>
            value is JsonArray list && list.Count >= min ? list.Select(Object).ToList() : throw new Wrong("fields");

        private static string Text(JsonNode value) => Kind(value) == JsonValueKind.String && (string)value is string text && text.Length > 0 ? text : throw new Wrong("fields");
        private static double Number(JsonNode value) => Kind(value) == JsonValueKind.Number && (double)value is double number && double.IsFinite(number) ? number : throw new Wrong("fields");
        private static string OneOf(JsonNode value, params string[] allowed) => allowed.Contains(Text(value)) ? (string)value : throw new Wrong("fields");
        private static string ReadHash(JsonNode value) => Hash.IsMatch(Text(value)) ? (string)value : throw new Wrong("fields");
        private static Ability ReadAbility(JsonNode value) => OneOf(value, "hop", "thrust") == "hop" ? Ability.Hop : Ability.Thrust;

        private static long Whole(JsonNode value, long min = 0)
        {
            double number = Number(value);
            return Math.Floor(number) == number && Math.Abs(number) <= 9007199254740991 && number >= min ? (long)number : throw new Wrong("fields");
        }

        private static int Small(JsonNode value, int min = 0) => (int)Math.Min(Whole(value, min), int.MaxValue);

        private static VersionSet Versions(JsonNode value)
        {
            var v = Object(value);
            var track = Object(v["track"]);
            return new VersionSet(Small(v["protocol"], 1), Small(v["rules"], 1), Small(v["compiler"], 1), Small(v["contact"], 1), Text(track["id"]), Small(track["version"], 1), Small(v["stateHash"], 1));
        }
    }
}
