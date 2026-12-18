using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Xml.Linq;
using static RoadsterRace.Core.Track.TrackContractReader;

namespace RoadsterRace.Core.Track
{
    public sealed class TrackCatalog
    {
        public const int ContractVersion = 1;

        public GateRules GateRules { get; }
        public int DefaultPhoneDrawingSectors { get; }
        public IReadOnlyList<CanonicalTrack> Circuits { get; }

        private TrackCatalog(GateRules gateRules, int defaultPhoneDrawingSectors, CanonicalTrack[] circuits)
        {
            GateRules = gateRules;
            DefaultPhoneDrawingSectors = defaultPhoneDrawingSectors;
            Circuits = Array.AsReadOnly(circuits);
        }

        /// <summary>
        /// Imports the U0.5 contracts in registry order. Supply the trackChecksums map from the matching corpus-2
        /// index and a reader for filenames from the track index. Both indexes are trusted inputs.
        /// </summary>
        public static TrackCatalog Load(string indexJson, IReadOnlyDictionary<string, string> expectedChecksums,
            Func<string, string> readTrack)
        {
            var index = Parse(indexJson);
            CheckVersion(index);
            var entries = Required(index, "circuits").Elements().ToArray();
            if (entries.Length == 0 || entries.Length != expectedChecksums.Count)
                throw new InvalidDataException("The track and checksum indexes must cover the same circuits.");

            var tracks = new CanonicalTrack[entries.Length];
            var ids = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < entries.Length; i++)
            {
                var entry = entries[i];
                string id = Required(entry, "id").Value;
                if (!ids.Add(id) || !expectedChecksums.TryGetValue(id, out string expected))
                    throw new InvalidDataException($"Missing or duplicate track index entry for {id}.");

                string content = readTrack(Required(entry, "file").Value).Replace("\r\n", "\n");
                string actual = Checksum(content);
                if (!string.Equals(expected, actual, StringComparison.Ordinal))
                    throw new InvalidDataException($"Canonical track checksum mismatch for {id}: expected {expected}, got {actual}.");

                var contract = Parse(content);
                CheckVersion(contract);
                var track = ReadTrack(Required(contract, "track"));
                if (Required(contract, "id").Value != id || track.Id != id ||
                    Integer(contract, "version") != track.Version || Integer(entry, "version") != track.Version ||
                    Required(entry, "name").Value != track.Name)
                    throw new InvalidDataException($"Track contract identity disagrees with the index for {id}.");

                var derived = Required(contract, "derived");
                tracks[i] = new CanonicalTrack(track, Integer(contract, "phoneDrawingSectors"),
                    ReadEdges(Required(derived, "roadEdges")), Map(Required(derived, "branchEdges"), ReadEdges), actual);
            }

            var gate = Required(index, "gateRules");
            var rules = new GateRules
            {
                LeadIn = Number(gate, "leadIn"),
                LongitudinalTolerance = Number(gate, "longitudinalTolerance"),
                LateralTolerance = Number(gate, "lateralTolerance"),
                StartBeyond = Number(gate, "startBeyond"),
                FinishLateral = Number(gate, "finishLateral"),
                CloseDistance = Number(gate, "closeDistance"),
                BlendDistance = Number(gate, "blendDistance"),
            };
            return new TrackCatalog(rules, Integer(index, "defaultPhoneDrawingSectors"), tracks);
        }

        private static void CheckVersion(XElement root)
        {
            int version = Integer(root, "contract");
            if (version != ContractVersion)
                throw new InvalidDataException($"Track contract {version}, expected {ContractVersion}.");
        }

        private static string Checksum(string content)
        {
            using var sha = SHA256.Create();
            byte[] digest = sha.ComputeHash(Encoding.UTF8.GetBytes(content));
            var hex = new StringBuilder(digest.Length * 2);
            foreach (byte value in digest)
                hex.Append(value.ToString("x2", CultureInfo.InvariantCulture));
            return hex.ToString();
        }
    }

    public sealed class CanonicalTrack
    {
        public TrackDefinition Definition { get; }
        public int PhoneDrawingSectors { get; }
        public RoadEdges RoadEdges { get; }
        public IReadOnlyDictionary<string, RoadEdges> BranchEdges { get; }
        public string Checksum { get; }

        internal CanonicalTrack(TrackDefinition definition, int phoneDrawingSectors, RoadEdges roadEdges,
            IReadOnlyDictionary<string, RoadEdges> branchEdges, string checksum)
        {
            Definition = definition;
            PhoneDrawingSectors = phoneDrawingSectors;
            RoadEdges = roadEdges;
            BranchEdges = branchEdges;
            Checksum = checksum;
        }
    }

    public sealed class GateRules
    {
        public double LeadIn { get; internal set; }
        public double LongitudinalTolerance { get; internal set; }
        public double LateralTolerance { get; internal set; }
        public double StartBeyond { get; internal set; }
        public double FinishLateral { get; internal set; }
        public double CloseDistance { get; internal set; }
        public double BlendDistance { get; internal set; }
    }

    public sealed class RoadEdges
    {
        public IReadOnlyList<TrackPoint> Left { get; }
        public IReadOnlyList<TrackPoint> Right { get; }

        internal RoadEdges(IReadOnlyList<TrackPoint> left, IReadOnlyList<TrackPoint> right)
        {
            Left = left;
            Right = right;
        }
    }
}
