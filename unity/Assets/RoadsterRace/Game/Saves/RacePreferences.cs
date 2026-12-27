using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using RoadsterRace.Game.Drawings;

namespace RoadsterRace.Game.Saves
{
    /// <summary>The player-facing choices of one seat. They never enter the route compiler or the simulation.</summary>
    public sealed class DriverProfile
    {
        public string Name { get; set; }
        /// <summary>One of <see cref="RacePreferences.Paints"/> or <see cref="RacePreferences.RewardPaints"/>.</summary>
        public string Paint { get; set; }
        /// <summary>A reward or cup badge; null for none.</summary>
        public string Badge { get; set; }
    }

    /// <summary>roadster-race.preferences.v1 (src/presentation/race-settings.ts): driver names, paints, laps, circuit and views.</summary>
    public sealed class RacePreferences
    {
        public const int MinLaps = 1, MaxLaps = 6, DefaultLaps = 2, Seats = 4;
        public const string DefaultCircuit = "coastal-launch";

        public static readonly IReadOnlyList<string> Paints = new[] { "glacier", "crimson", "cobalt", "solar", "verdant", "ultraviolet" };
        public static readonly IReadOnlyList<string> RewardPaints = new[] { "reward-pearl", "reward-obsidian", "reward-copper", "reward-titanium" };

        private static readonly string[] SeatPaints = { "glacier", "cobalt", "solar", "verdant" };
        /// <summary>Every circuit, in the order of the menu and of the Full Tour.</summary>
        public static readonly IReadOnlyList<string> Circuits = new[]
        {
            "coastal-launch", "orbital-launchyard", "golden-gate", "santa-monica", "canyon-south-rim", "la-nights", "snowy-tahoe",
            "capitan-yosemite", "san-diego-fleet", "lax",
        };
        private static readonly Dictionary<string, string> Aliases = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["grand-canyon"] = "canyon-south-rim", ["south-rim"] = "canyon-south-rim", ["launchsite"] = "orbital-launchyard",
            ["newport"] = "coastal-launch", ["newport-island"] = "coastal-launch", ["tahoe"] = "snowy-tahoe", ["lake-tahoe"] = "snowy-tahoe",
            ["yosemite"] = "capitan-yosemite", ["el-capitan"] = "capitan-yosemite",
        };

        public int Laps { get; set; } = DefaultLaps;
        public string CircuitId { get; set; } = DefaultCircuit;
        /// <summary>Show the Time Trial ghost.</summary>
        public bool Ghost { get; set; } = true;
        public DrawingMode DrawingMode { get; set; } = DrawingMode.Auto;
        public IReadOnlyList<DriverProfile> Drivers { get; } =
            SeatPaints.Select((paint, seat) => new DriverProfile { Name = DriverNames.Default(seat), Paint = paint }).ToArray();

        /// <summary>The registered circuit of an id or an older name; the default circuit for anything else.</summary>
        public static string FindCircuit(string id)
        {
            if (id != null && Aliases.TryGetValue(id, out string current)) id = current;
            return Circuits.Contains(id) ? id : DefaultCircuit;
        }

        public static bool IsPaint(string id) => Paints.Contains(id) || RewardPaints.Contains(id);

        /// <summary>Every value that cannot be used gets its default; a damaged text or another version gives all defaults.</summary>
        public static RacePreferences Parse(string text)
        {
            var preferences = new RacePreferences();
            if (!JsonText.TryParse(text, out object data) || !(JsonText.Member(data, "version") is double version) || version != 1) return preferences;
            if (JsonText.Member(data, "laps") is double laps && laps >= MinLaps && laps <= MaxLaps && laps == Math.Floor(laps)) preferences.Laps = (int)laps;
            preferences.Ghost = !(JsonText.Member(data, "ghost") is false);
            string mode = JsonText.Member(data, "drawingMode") as string;
            preferences.DrawingMode = mode == "whole" ? DrawingMode.Whole : mode == "sectors" ? DrawingMode.Sectors : DrawingMode.Auto;
            preferences.CircuitId = FindCircuit(JsonText.Member(data, "circuitId") as string);
            if (!(JsonText.Member(data, "drivers") is List<object> drivers)) return preferences;
            for (int seat = 0; seat < Math.Min(Seats, drivers.Count); seat++)
            {
                var driver = preferences.Drivers[seat];
                if (JsonText.Member(drivers[seat], "name") is string name) driver.Name = DriverNames.Clean(name, seat);
                if (JsonText.Member(drivers[seat], "paint") is string paint && IsPaint(paint)) driver.Paint = paint;
                driver.Badge = JsonText.Member(drivers[seat], "badge") as string;
            }
            return preferences;
        }

        /// <summary>The text that the web would store for the same choices.</summary>
        public string ToJson()
        {
            var text = new StringBuilder("{\"version\":1,\"laps\":").Append(Laps.ToString(CultureInfo.InvariantCulture))
                .Append(",\"ghost\":").Append(Ghost ? "true" : "false");
            if (DrawingMode != DrawingMode.Auto) text.Append(",\"drawingMode\":").Append(DrawingMode == DrawingMode.Whole ? "\"whole\"" : "\"sectors\"");
            text.Append(",\"circuitId\":").AppendQuoted(CircuitId).Append(",\"drivers\":[");
            for (int seat = 0; seat < Drivers.Count; seat++)
            {
                var driver = Drivers[seat];
                text.Append(seat > 0 ? ",{\"name\":" : "{\"name\":").AppendQuoted(driver.Name).Append(",\"paint\":").AppendQuoted(driver.Paint);
                if (driver.Badge != null) text.Append(",\"badge\":").AppendQuoted(driver.Badge);
                text.Append('}');
            }
            return text.Append("]}").ToString();
        }
    }
}
