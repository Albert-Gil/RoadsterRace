using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace RoadsterRace.Core.Track
{
    // The BCL's JSON reader exposes the JSON tree as XML elements, keeping numeric text available for bit-exact reads.
    // The contracts are checked against their corpus digests before decoding their geometry.
    internal static class TrackContractReader
    {
        internal static XElement Parse(string json)
        {
            using var reader = JsonReaderWriterFactory.CreateJsonReader(Encoding.UTF8.GetBytes(json), XmlDictionaryReaderQuotas.Max);
            return XDocument.Load(reader).Root;
        }

        internal static TrackDefinition ReadTrack(XElement track)
        {
            var result = new TrackDefinition
            {
                Id = Required(track, "id").Value,
                Version = Integer(track, "version"),
                Name = Required(track, "name").Value,
                Centerline = Points(Required(track, "centerline")),
                RoadWidth = Number(track, "roadWidth"),
                CarWidth = Number(track, "carWidth"),
                CarLength = Number(track, "carLength"),
                Barriers = List(Required(track, "barriers"), ReadBarrier),
                Length = Number(track, "length"),
                Distances = List(Required(track, "distances"), Number),
                Start = Point(Required(track, "start")),
                StartFinish = Optional(track.Element("startFinish"), ReadGate),
                Bridges = List(track.Element("bridges"), ReadBridge),
                Supports = List(track.Element("supports"), ReadSupport),
                WaterOpenings = List(track.Element("waterOpenings"), ReadSupport),
                Jumps = List(track.Element("jumps"), ReadJump),
                HopShortcuts = List(track.Element("hopShortcuts"), ReadHop),
                Sections = List(track.Element("sections"), ReadSection),
                Surface = track.Element("surface")?.Value,
                Terrain = Optional(track.Element("terrain"), ReadTerrain),
                TerrainTakeoffs = List(track.Element("terrainTakeoffs"), ReadTakeoff),
                Decks = List(track.Element("decks"), ReadDeck),
                PavedAreas = List(track.Element("pavedAreas"), Points),
            };
            if (result.Centerline.Count < 3 || result.Distances.Count != result.Centerline.Count)
                throw new InvalidDataException($"Centerline and station count do not match for {result.Id}.");
            return result;
        }

        private static TrackBarrier ReadBarrier(XElement barrier) => new TrackBarrier
        {
            Id = Required(barrier, "id").Value,
            Footprint = Points(Required(barrier, "footprint")),
            Height = Number(barrier, "height"),
            BaseHeight = OptionalNumber(barrier, "baseHeight"),
            TerrainAnchor = OptionalBool(barrier, "terrainAnchor"),
            SectionId = barrier.Element("sectionId")?.Value,
            Kind = barrier.Element("kind")?.Value,
            BridgeId = barrier.Element("bridgeId")?.Value,
            RunoffException = barrier.Element("runoffException")?.Value,
            DeckSurfaceId = barrier.Element("deckSurfaceId")?.Value,
            VesselSurfaceId = barrier.Element("vesselSurfaceId")?.Value,
            EquipmentKind = barrier.Element("equipmentKind")?.Value,
            SlopedFace = Optional(barrier.Element("slopedFace"), ReadSlopedFace),
        };

        private static SlopedFace ReadSlopedFace(XElement face) => new SlopedFace
        {
            Lip = Point(Required(face, "lip")),
            Toe = Point(Required(face, "toe")),
            LipWidth = Number(face, "lipWidth"),
            ToeWidth = Number(face, "toeWidth"),
            LipHeight = Number(face, "lipHeight"),
            ToeHeight = Number(face, "toeHeight"),
        };

        private static StartFinishGate ReadGate(XElement gate) => new StartFinishGate
        {
            Center = Point(Required(gate, "center")),
            Forward = Point(Required(gate, "forward")),
            Width = Number(gate, "width"),
            LeadIn = Number(gate, "leadIn"),
        };

        private static TrackBridge ReadBridge(XElement bridge) => new TrackBridge
        {
            Id = Required(bridge, "id").Value,
            From = Point(Required(bridge, "from")),
            To = Point(Required(bridge, "to")),
            Width = Number(bridge, "width"),
        };

        private static SupportSurface ReadSupport(XElement support) => new SupportSurface
        {
            Id = Required(support, "id").Value,
            Footprint = Points(Required(support, "footprint")),
        };

        private static DeckSurface ReadDeck(XElement deck) => new DeckSurface
        {
            Id = Required(deck, "id").Value,
            Footprint = Points(Required(deck, "footprint")),
            Elevation = Number(deck, "elevation"),
            ToElevation = OptionalNumber(deck, "toElevation"),
            From = OptionalPoint(deck, "from"),
            To = OptionalPoint(deck, "to"),
            GradeNormal = OptionalPoint(deck, "gradeNormal"),
            Kind = Required(deck, "kind").Value,
            RacingSurface = OptionalBool(deck, "racingSurface"),
            RampId = deck.Element("rampId")?.Value,
            Vessel = Optional(deck.Element("vessel"), ReadVessel),
        };

        private static VesselAxes ReadVessel(XElement vessel) => new VesselAxes
        {
            Origin = Point(Required(vessel, "origin")),
            Forward = Point(Required(vessel, "forward")),
        };

        private static TrackJump ReadJump(XElement jump) => new TrackJump
        {
            Id = Required(jump, "id").Value,
            From = Point(Required(jump, "from")),
            Forward = Point(Required(jump, "forward")),
            Width = Number(jump, "width"),
            RampLength = Number(jump, "rampLength"),
            LipHeight = Number(jump, "lipHeight"),
            Gap = Number(jump, "gap"),
            Runout = Number(jump, "runout"),
            CorridorLength = Number(jump, "corridorLength"),
            Branch = Points(Required(jump, "branch")),
            EntryProgress = Number(jump, "entryProgress"),
            ExitProgress = Number(jump, "exitProgress"),
            Kind = jump.Element("kind")?.Value,
            TakeoffElevation = OptionalNumber(jump, "takeoffElevation"),
            LandingElevation = OptionalNumber(jump, "landingElevation"),
            LaunchBoost = OptionalNumber(jump, "launchBoost"),
            LaunchSlope = OptionalNumber(jump, "launchSlope"),
            PlanningSpeed = OptionalNumber(jump, "planningSpeed"),
            Mandatory = OptionalBool(jump, "mandatory"),
            Activation = jump.Element("activation")?.Value,
            TakeoffSurfaceId = jump.Element("takeoffSurfaceId")?.Value,
            LandingSurfaceId = jump.Element("landingSurfaceId")?.Value,
        };

        private static HopShortcut ReadHop(XElement hop) => new HopShortcut
        {
            Id = Required(hop, "id").Value,
            Branch = Points(Required(hop, "branch")),
            Width = Number(hop, "width"),
            ObstacleId = hop.Element("obstacleId")?.Value,
            Crossings = List(hop.Element("crossings"), entry => entry.Value),
            ClearanceWidth = OptionalNumber(hop, "clearanceWidth"),
            EntryProgress = Number(hop, "entryProgress"),
            ExitProgress = Number(hop, "exitProgress"),
        };

        private static RoadSection ReadSection(XElement section) => new RoadSection
        {
            Id = Required(section, "id").Value,
            From = Number(section, "from"),
            To = Number(section, "to"),
            Heights = List(Required(section, "heights"), ReadSample),
            SupportWidth = Number(section, "supportWidth"),
            SupportWidths = List(section.Element("supportWidths"), ReadSample),
            Flight = OptionalBool(section, "flight"),
        };

        private static TerrainSurface ReadTerrain(XElement terrain)
        {
            int cols = Integer(terrain, "cols");
            int rows = Integer(terrain, "rows");
            var heights = Required(terrain, "heights");
            int count = Integer(heights, "count");
            if (cols < 2 || rows < 2 || (long)cols * rows != count ||
                Required(heights, "encoding").Value != "float32le-base64")
                throw new InvalidDataException("Invalid track heightfield dimensions or encoding.");

            byte[] bytes = Convert.FromBase64String(Required(heights, "data").Value);
            if (bytes.LongLength != (long)count * sizeof(float))
                throw new InvalidDataException("Track heightfield size does not match the grid.");

            var cells = new float[count];
            for (int i = 0; i < count; i++)
                cells[i] = BitConverter.Int32BitsToSingle(BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(i * sizeof(float))));

            return new TerrainSurface(cols, rows, cells)
            {
                MinX = Number(terrain, "minX"),
                MinZ = Number(terrain, "minZ"),
                Cell = Number(terrain, "cell"),
                RoadHeights = List(Required(terrain, "roadHeights"), ReadSample),
                BranchHeights = Map(terrain.Element("branchHeights"), Number),
            };
        }

        private static TerrainTakeoff ReadTakeoff(XElement takeoff) => new TerrainTakeoff
        {
            Id = Required(takeoff, "id").Value,
            Center = Point(Required(takeoff, "center")),
            Forward = Point(Required(takeoff, "forward")),
            Width = Number(takeoff, "width"),
            Progress = Number(takeoff, "progress"),
            LaunchBoost = Number(takeoff, "launchBoost"),
            LaunchSlope = Number(takeoff, "launchSlope"),
            MinimumSpeed = Number(takeoff, "minimumSpeed"),
            PlanningSpeed = Number(takeoff, "planningSpeed"),
        };

        internal static RoadEdges ReadEdges(XElement value)
        {
            var pair = Pair(value);
            return new RoadEdges(Points(pair[0]), Points(pair[1]));
        }

        private static ProfileSample ReadSample(XElement value)
        {
            var pair = Pair(value);
            return new ProfileSample(Number(pair[0]), Number(pair[1]));
        }

        private static XElement[] Pair(XElement value)
        {
            var items = value.Elements().ToArray();
            if (items.Length != 2) throw new InvalidDataException("A track contract pair must have two elements.");
            return items;
        }

        private static TrackPoint Point(XElement value) => new TrackPoint(
            Number(value, "x"), Number(value, "z"), OptionalNumber(value, "y"),
            value.Element("sectionId")?.Value, OptionalNumber(value, "courseProgress"));

        private static IReadOnlyList<TrackPoint> Points(XElement value) => List(value, Point);
        private static TrackPoint? OptionalPoint(XElement parent, string key) =>
            parent.Element(key) is XElement value ? Point(value) : (TrackPoint?)null;

        internal static XElement Required(XElement parent, string key) =>
            parent.Element(key) ?? throw new InvalidDataException($"Missing track contract field {key}.");

        internal static double Number(XElement parent, string key) => Number(Required(parent, key));
        private static double Number(XElement value) => ParseNumber(value.Value);

        /// <summary>
        /// The double nearest to a JSON number, ties to even, like JavaScript and .NET. double.Parse of Unity's class library
        /// can be one unit in the last place off (Q185), which is enough to change a race, so its result is only the start.
        /// </summary>
        private static double ParseNumber(string text)
        {
            bool negative = text[0] == '-';
            double value = Math.Abs(double.Parse(text, NumberStyles.Float, CultureInfo.InvariantCulture));
            if (value == 0 || double.IsInfinity(value)) return negative ? -value : value;
            int e = text.IndexOfAny(new[] { 'e', 'E' });
            int exponent = e < 0 ? 0 : int.Parse(text.Substring(e + 1), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture);
            string digits = (e < 0 ? text : text.Substring(0, e)).TrimStart('-');
            int dot = digits.IndexOf('.');
            if (dot >= 0)
            {
                exponent -= digits.Length - dot - 1;
                digits = digits.Remove(dot, 1);
            }
            var whole = BigInteger.Parse(digits, NumberStyles.None, CultureInfo.InvariantCulture);
            // Positive doubles are ordered like their bits. An odd significand gives a tie away to its even neighbour.
            long bits = BitConverter.DoubleToInt64Bits(value);
            while (true)
            {
                int odd = (int)(bits & 1);
                if (CompareToMidpoint(whole, exponent, bits) + odd > 0) bits++;
                else if (CompareToMidpoint(whole, exponent, bits - 1) - odd < 0) bits--;
                else break;
            }
            value = BitConverter.Int64BitsToDouble(bits);
            return negative ? -value : value;
        }

        /// <summary>The sign of whole * 10^exponent minus the midpoint between the double with these bits and the next one. Exact.</summary>
        private static int CompareToMidpoint(BigInteger whole, int exponent, long bits)
        {
            int biased = (int)(bits >> 52);
            long significand = bits & 0xFFFFFFFFFFFFFL;
            if (biased == 0) biased = 1;
            else significand |= 0x10000000000000L;
            var midpoint = 2 * (BigInteger)significand + 1;
            int shift = biased - 1076;
            if (exponent >= 0) whole *= BigInteger.Pow(10, exponent);
            else midpoint *= BigInteger.Pow(10, -exponent);
            if (shift >= 0) midpoint <<= shift;
            else whole <<= -shift;
            return whole.CompareTo(midpoint);
        }

        internal static int Integer(XElement parent, string key) =>
            int.Parse(Required(parent, key).Value, NumberStyles.Integer, CultureInfo.InvariantCulture);

        private static double? OptionalNumber(XElement parent, string key) =>
            parent.Element(key) is XElement value ? Number(value) : (double?)null;
        private static bool? OptionalBool(XElement parent, string key) =>
            parent.Element(key) is XElement value ? bool.Parse(value.Value) : (bool?)null;

        private static T Optional<T>(XElement value, Func<XElement, T> read) where T : class =>
            value == null ? null : read(value);

        private static IReadOnlyList<T> List<T>(XElement value, Func<XElement, T> read) =>
            value == null ? null : Array.AsReadOnly(value.Elements().Select(read).ToArray());

        internal static IReadOnlyDictionary<string, T> Map<T>(XElement value, Func<XElement, T> read) =>
            value == null ? null : new ReadOnlyDictionary<string, T>(value.Elements().ToDictionary(
                item => (string)item.Attribute("item") ?? item.Name.LocalName, read, StringComparer.Ordinal));
    }
}
