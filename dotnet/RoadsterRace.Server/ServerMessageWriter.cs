using System;
using System.Buffers;
using System.Text.Encodings.Web;
using System.Text.Json;
using RoadsterRace.Room;

namespace RoadsterRace.Server
{
    /// <summary>Server messages as UTF-8 JSON (docs/NET_PROTOCOL_V1.md sections 2 and 5).</summary>
    internal static class ServerMessageWriter
    {
        // The default encoder writes every + of a base64 text as six characters.
        private static readonly JsonWriterOptions Options = new JsonWriterOptions { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

        public static byte[] Write(ServerMessage message)
        {
            var buffer = new ArrayBufferWriter<byte>(256);
            using (var w = new Utf8JsonWriter(buffer, Options))
            {
                w.WriteStartObject();
                w.WriteString("ns", Protocol.Namespace);
                w.WriteNumber("v", Protocol.Version);
                Fields(w, message);
                w.WriteEndObject();
            }
            return buffer.WrittenSpan.ToArray();
        }

        private static void Fields(Utf8JsonWriter w, ServerMessage message)
        {
            switch (message)
            {
                case Welcome m:
                    w.WriteString("t", "welcome");
                    w.WriteNumber("seat", m.Seat);
                    w.WriteString("seatId", m.SeatId);
                    w.WriteString("seatKey", m.SeatKey);
                    w.WriteString("room", m.Room);
                    w.WriteNumber("host", m.Host);
                    w.WriteNumber("round", m.Round);
                    w.WriteNumber("lastSequence", m.LastSequence);
                    Versions(w, "versions", m.Versions);
                    break;
                case Reject m:
                    w.WriteString("t", "reject");
                    w.WriteString("reason", m.Reason);
                    if (m.Detail != null) w.WriteString("detail", m.Detail);
                    if (m.Server != null) Versions(w, "server", m.Server);
                    break;
                case Start m:
                    w.WriteString("t", "start");
                    w.WriteNumber("round", m.Round);
                    w.WriteString("circuit", m.Circuit);
                    w.WriteNumber("laps", m.Laps);
                    w.WriteNumber("countdownTicks", m.CountdownTicks);
                    w.WriteNumber("gridRotation", m.GridRotation);
                    w.WriteStartObject("timing");
                    w.WriteNumber("lateTicks", m.Timing.LateTicks);
                    w.WriteNumber("earlyTicks", m.Timing.EarlyTicks);
                    w.WriteNumber("checksumEvery", m.Timing.ChecksumEvery);
                    w.WriteNumber("checkpointEvery", m.Timing.CheckpointEvery);
                    w.WriteNumber("marginTicks", m.Timing.MarginTicks);
                    w.WriteEndObject();
                    w.WriteStartArray("lines");
                    for (int seat = 0; seat < m.Lines.Count; seat++)
                    {
                        w.WriteStartObject();
                        w.WriteNumber("seat", seat);
                        w.WriteString("samples", m.Lines[seat]);
                        w.WriteEndObject();
                    }
                    w.WriteEndArray();
                    break;
                case Pong m:
                    w.WriteString("t", "pong");
                    w.WriteString("id", m.Id);
                    w.WriteNumber("clientMs", m.ClientMs);
                    w.WriteNumber("tick", m.Tick);
                    w.WriteNumber("fraction", m.Fraction);
                    break;
                case Relay m:
                    w.WriteString("t", "relay");
                    w.WriteNumber("round", m.Round);
                    Press(w, m.Seat, m.Ability, m.Sequence, m.Tick);
                    break;
                case PressResult m:
                    w.WriteString("t", "press-result");
                    w.WriteNumber("round", m.Round);
                    w.WriteNumber("sequence", m.Sequence);
                    w.WriteString("ability", Abilities.Name(m.Ability));
                    w.WriteString("outcome", m.Outcome);
                    w.WriteNumber("tick", m.Tick);
                    break;
                case Checksum m:
                    w.WriteString("t", "checksum");
                    w.WriteNumber("round", m.Round);
                    w.WriteNumber("tick", m.Tick);
                    w.WriteString("hash", m.Hash);
                    break;
                case Checkpoint m:
                    w.WriteString("t", "checkpoint");
                    w.WriteNumber("round", m.Round);
                    w.WriteString("reason", m.Reason);
                    w.WriteNumber("tick", m.Tick);
                    w.WriteString("hash", m.Hash);
                    w.WriteString("state", m.State);
                    w.WriteStartArray("acks");
                    for (int seat = 0; seat < m.Acks.Count; seat++)
                    {
                        w.WriteStartObject();
                        w.WriteNumber("seat", seat);
                        w.WriteNumber("sequence", m.Acks[seat]);
                        w.WriteEndObject();
                    }
                    w.WriteEndArray();
                    w.WriteStartArray("pending");
                    foreach (var p in m.Pending)
                    {
                        w.WriteStartObject();
                        Press(w, p.Seat, p.Ability, p.Sequence, p.Tick);
                        w.WriteEndObject();
                    }
                    w.WriteEndArray();
                    break;
                case Finish m:
                    w.WriteString("t", "finish");
                    w.WriteNumber("round", m.Round);
                    w.WriteNumber("tick", m.Tick);
                    w.WriteStartArray("standings");
                    foreach (var place in m.Standings)
                    {
                        w.WriteStartObject();
                        w.WriteNumber("seat", place.Seat);
                        w.WriteNumber("rank", place.Rank);
                        if (place.FinishMs is long ms) w.WriteNumber("finishMs", ms); else w.WriteNull("finishMs");
                        w.WriteNumber("progressCm", place.ProgressCm);
                        w.WriteEndObject();
                    }
                    w.WriteEndArray();
                    break;
                default: throw new ArgumentException(message.GetType().Name);
            }
        }

        private static void Press(Utf8JsonWriter w, int seat, Ability ability, long sequence, long tick)
        {
            w.WriteNumber("seat", seat);
            w.WriteString("ability", Abilities.Name(ability));
            w.WriteNumber("sequence", sequence);
            w.WriteNumber("tick", tick);
        }

        internal static void Versions(Utf8JsonWriter w, string name, VersionSet v)
        {
            w.WriteStartObject(name);
            w.WriteNumber("protocol", v.Protocol);
            w.WriteNumber("rules", v.Rules);
            w.WriteNumber("compiler", v.Compiler);
            w.WriteNumber("contact", v.Contact);
            w.WriteStartObject("track");
            w.WriteString("id", v.TrackId);
            w.WriteNumber("version", v.TrackVersion);
            w.WriteEndObject();
            w.WriteNumber("stateHash", v.StateHash);
            w.WriteEndObject();
        }
    }
}
