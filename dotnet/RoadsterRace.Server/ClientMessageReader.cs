using System;
using System.Text.Json;
using RoadsterRace.Room;

namespace RoadsterRace.Server
{
    /// <summary>
    /// Client messages from JSON (docs/NET_PROTOCOL_V1.md sections 2 and 4): the envelope and the type of every field, as
    /// tools/duel-audit/net-messages.ts checks them. The text of a line is checked with the line itself, on a worker.
    /// </summary>
    internal static class ClientMessageReader
    {
        private const double MaxSafeInteger = 9007199254740991;

        /// <summary>The message, or null with the `reject` to answer. Never throws, whatever the bytes are.</summary>
        public static ClientMessage Read(ReadOnlyMemory<byte> json, VersionSet server, out Reject problem)
        {
            problem = null;
            try
            {
                using var document = JsonDocument.Parse(json);
                var root = document.RootElement;
                if (root.ValueKind != JsonValueKind.Object) { problem = Bad("not an object"); return null; }
                var m = new Fields(root);
                if (m.Text("ns") != Protocol.Namespace) { problem = new Reject(RejectReason.Namespace, "ns"); return null; }
                if (m.Number("v") != Protocol.Version) { problem = new Reject(RejectReason.VersionMismatch, "v", server); return null; }
                string type = m.Text("t");
                m.Ok = true;
                ClientMessage message = type switch
                {
                    "join" => ReadJoin(ref m),
                    "line" => new Line(m.Integer("round", 1), m.Integer("seat"), m.Text("samples")),
                    "press" => new Press(m.Integer("round", 1), m.Integer("seat"), m.Integer("tick"), ReadAbility(ref m), m.Integer("sequence", 1)),
                    "ping" => new Ping(m.Text("id"), m.Number("clientMs")),
                    "resync" => new Resync(m.Integer("round", 1), m.Integer("tick")),
                    "leave" => new Leave(),
                    _ => null,
                };
                if (message != null && m.Ok) return message;
                problem = Bad(message == null ? "type" : "fields");
            }
            catch (JsonException) { problem = Bad("not JSON"); }
            // A string that is not valid Unicode, such as half of a surrogate pair.
            catch (InvalidOperationException) { problem = Bad("not JSON"); }
            return null;
        }

        private static Reject Bad(string detail) => new Reject(RejectReason.BadMessage, detail);

        private static Join ReadJoin(ref Fields m)
        {
            var versions = m.Object("versions");
            var track = versions.Object("track");
            var set = new VersionSet(versions.Small("protocol"), versions.Small("rules"), versions.Small("compiler"), versions.Small("contact"),
                track.Text("id"), track.Small("version"), versions.Small("stateHash"));
            var join = new Join(set, m.IsNull("room") ? null : m.Text("room"), m.Text("name"), m.Text("paint"),
                m.Has("circuit") ? m.Text("circuit") : null, m.Has("laps") ? m.Small("laps") : (int?)null, m.Has("seats") ? m.Small("seats") : (int?)null,
                m.Has("seatId") ? m.Text("seatId") : null, m.Has("seatKey") ? m.Text("seatKey") : null);
            m.Ok &= versions.Ok && track.Ok;
            return join;
        }

        private static Ability ReadAbility(ref Fields m)
        {
            string name = m.Text("ability");
            if (name == Abilities.Name(Ability.Hop)) return Ability.Hop;
            if (name != Abilities.Name(Ability.Thrust)) m.Ok = false;
            return Ability.Thrust;
        }

        /// <summary>Reads the fields of one object; <see cref="Ok"/> turns false at the first that is missing or of another type.</summary>
        private struct Fields
        {
            private readonly JsonElement o;
            public bool Ok;

            public Fields(JsonElement o) { this.o = o; Ok = o.ValueKind == JsonValueKind.Object; }

            public bool Has(string name) => o.ValueKind == JsonValueKind.Object && o.TryGetProperty(name, out _);
            public bool IsNull(string name) => Get(name, out var value) && value.ValueKind == JsonValueKind.Null;

            private bool Get(string name, out JsonElement value)
            {
                value = default;
                if (o.ValueKind == JsonValueKind.Object && o.TryGetProperty(name, out value)) return true;
                Ok = false;
                return false;
            }

            public Fields Object(string name) => new Fields(Get(name, out var value) ? value : default);

            /// <summary>Text that is not empty.</summary>
            public string Text(string name)
            {
                if (Get(name, out var value) && value.ValueKind == JsonValueKind.String && value.GetString() is string text && text.Length > 0) return text;
                Ok = false;
                return null;
            }

            public double Number(string name)
            {
                // 1e999 is legal JSON, but no number that can be echoed.
                if (Get(name, out var value) && value.ValueKind == JsonValueKind.Number && value.TryGetDouble(out double number) && double.IsFinite(number)) return number;
                Ok = false;
                return 0;
            }

            /// <summary>A whole number, as JavaScript sees it: 5.0 and 5e0 are 5.</summary>
            public long Integer(string name, long min = 0)
            {
                double number = Number(name);
                if (number >= min && number <= MaxSafeInteger && Math.Floor(number) == number) return (long)number;
                Ok = false;
                return 0;
            }

            /// <summary>A whole number from 1; one too large for an int is legal, and equals nothing the server knows.</summary>
            public int Small(string name) => (int)Math.Min(Integer(name, 1), int.MaxValue);
        }
    }
}
