using System;
using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace RoadsterRace.Server
{
    /// <summary>
    /// One JSON line per event. An event holds counts and technical facts only: never a seat key or id, a room code, a name, an
    /// address or a drawn line. The message of an exception stays out too, because it may quote its input.
    /// </summary>
    internal sealed class ServerLog
    {
        private readonly TextWriter writer;
        public ServerLog(TextWriter writer) { this.writer = TextWriter.Synchronized(writer); }

        public void Event(string type, params (string Name, JsonNode Value)[] facts)
        {
            var line = new JsonObject { ["type"] = type };
            foreach (var (name, value) in facts) line[name] = value;
            writer.WriteLine(line.ToJsonString());
        }

        public void Fault(string type, Exception e) => Event(type, ("error", e.GetType().FullName), ("at", e.StackTrace));
    }
}
