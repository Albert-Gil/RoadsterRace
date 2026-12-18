using System;
using System.Collections.Generic;

namespace RoadsterRace.Core.Track
{
    public readonly struct TrackPoint
    {
        public double X { get; }
        public double Z { get; }
        public double? Y { get; }
        public string SectionId { get; }
        public double? CourseProgress { get; }

        public TrackPoint(double x, double z, double? y = null, string sectionId = null, double? courseProgress = null)
        {
            X = x;
            Z = z;
            Y = y;
            SectionId = sectionId;
            CourseProgress = courseProgress;
        }
    }

    public sealed class TrackDefinition
    {
        public string Id { get; internal set; }
        public int Version { get; internal set; }
        public string Name { get; internal set; }
        public IReadOnlyList<TrackPoint> Centerline { get; internal set; }
        public double RoadWidth { get; internal set; }
        public double CarWidth { get; internal set; }
        public double CarLength { get; internal set; }
        public IReadOnlyList<TrackBarrier> Barriers { get; internal set; }
        public double Length { get; internal set; }
        public IReadOnlyList<double> Distances { get; internal set; }
        public TrackPoint Start { get; internal set; }
        public StartFinishGate StartFinish { get; internal set; }
        public IReadOnlyList<TrackBridge> Bridges { get; internal set; }
        public IReadOnlyList<SupportSurface> Supports { get; internal set; }
        public IReadOnlyList<SupportSurface> WaterOpenings { get; internal set; }
        public IReadOnlyList<TrackJump> Jumps { get; internal set; }
        public IReadOnlyList<HopShortcut> HopShortcuts { get; internal set; }
        public IReadOnlyList<RoadSection> Sections { get; internal set; }
        public string Surface { get; internal set; }
        public TerrainSurface Terrain { get; internal set; }
        public IReadOnlyList<TerrainTakeoff> TerrainTakeoffs { get; internal set; }
        public IReadOnlyList<DeckSurface> Decks { get; internal set; }
        public IReadOnlyList<IReadOnlyList<TrackPoint>> PavedAreas { get; internal set; }
    }

    public class SupportSurface
    {
        public string Id { get; internal set; }
        public IReadOnlyList<TrackPoint> Footprint { get; internal set; }
    }

    public sealed class TrackBarrier : SupportSurface
    {
        public double Height { get; internal set; }
        public double? BaseHeight { get; internal set; }
        public bool? TerrainAnchor { get; internal set; }
        public string SectionId { get; internal set; }
        public string Kind { get; internal set; }
        public string BridgeId { get; internal set; }
        public string RunoffException { get; internal set; }
        public string DeckSurfaceId { get; internal set; }
        public string VesselSurfaceId { get; internal set; }
        public string EquipmentKind { get; internal set; }
        public SlopedFace SlopedFace { get; internal set; }
    }

    public sealed class SlopedFace
    {
        public TrackPoint Lip { get; internal set; }
        public TrackPoint Toe { get; internal set; }
        public double LipWidth { get; internal set; }
        public double ToeWidth { get; internal set; }
        public double LipHeight { get; internal set; }
        public double ToeHeight { get; internal set; }
    }

    public sealed class StartFinishGate
    {
        public TrackPoint Center { get; internal set; }
        public TrackPoint Forward { get; internal set; }
        public double Width { get; internal set; }
        public double LeadIn { get; internal set; }
    }

    public sealed class TrackBridge
    {
        public string Id { get; internal set; }
        public TrackPoint From { get; internal set; }
        public TrackPoint To { get; internal set; }
        public double Width { get; internal set; }
    }

    public sealed class DeckSurface : SupportSurface
    {
        public double Elevation { get; internal set; }
        public double? ToElevation { get; internal set; }
        public TrackPoint? From { get; internal set; }
        public TrackPoint? To { get; internal set; }
        public TrackPoint? GradeNormal { get; internal set; }
        public string Kind { get; internal set; }
        public bool? RacingSurface { get; internal set; }
        public string RampId { get; internal set; }
        public VesselAxes Vessel { get; internal set; }
    }

    public sealed class VesselAxes
    {
        public TrackPoint Origin { get; internal set; }
        public TrackPoint Forward { get; internal set; }
    }

    public sealed class TrackJump
    {
        public string Id { get; internal set; }
        public TrackPoint From { get; internal set; }
        public TrackPoint Forward { get; internal set; }
        public double Width { get; internal set; }
        public double RampLength { get; internal set; }
        public double LipHeight { get; internal set; }
        public double Gap { get; internal set; }
        public double Runout { get; internal set; }
        public double CorridorLength { get; internal set; }
        public IReadOnlyList<TrackPoint> Branch { get; internal set; }
        public double EntryProgress { get; internal set; }
        public double ExitProgress { get; internal set; }
        public string Kind { get; internal set; }
        public double? TakeoffElevation { get; internal set; }
        public double? LandingElevation { get; internal set; }
        public double? LaunchBoost { get; internal set; }
        public double? LaunchSlope { get; internal set; }
        public double? PlanningSpeed { get; internal set; }
        public bool? Mandatory { get; internal set; }
        public string Activation { get; internal set; }
        public string TakeoffSurfaceId { get; internal set; }
        public string LandingSurfaceId { get; internal set; }
    }

    public sealed class HopShortcut
    {
        public string Id { get; internal set; }
        public IReadOnlyList<TrackPoint> Branch { get; internal set; }
        public double Width { get; internal set; }
        public string ObstacleId { get; internal set; }
        public IReadOnlyList<string> Crossings { get; internal set; }
        public double? ClearanceWidth { get; internal set; }
        public double EntryProgress { get; internal set; }
        public double ExitProgress { get; internal set; }
    }

    public sealed class RoadSection
    {
        public string Id { get; internal set; }
        public double From { get; internal set; }
        public double To { get; internal set; }
        public IReadOnlyList<ProfileSample> Heights { get; internal set; }
        public double SupportWidth { get; internal set; }
        public IReadOnlyList<ProfileSample> SupportWidths { get; internal set; }
        public bool? Flight { get; internal set; }
    }

    public readonly struct ProfileSample
    {
        public double Distance { get; }
        public double Value { get; }

        public ProfileSample(double distance, double value)
        {
            Distance = distance;
            Value = value;
        }
    }

    public sealed class TerrainSurface
    {
        private readonly float[] _heights;

        public double MinX { get; internal set; }
        public double MinZ { get; internal set; }
        public double Cell { get; internal set; }
        public int Cols { get; }
        public int Rows { get; }
        public IReadOnlyList<ProfileSample> RoadHeights { get; internal set; }
        public IReadOnlyDictionary<string, double> BranchHeights { get; internal set; }

        internal TerrainSurface(int cols, int rows, float[] heights)
        {
            Cols = cols;
            Rows = rows;
            _heights = heights;
        }

        // The contract is row-major float32. Raise to binary64 where geometry reads a cell.
        public double ReadHeight(int col, int row)
        {
            if ((uint)col >= (uint)Cols) throw new ArgumentOutOfRangeException(nameof(col));
            if ((uint)row >= (uint)Rows) throw new ArgumentOutOfRangeException(nameof(row));
            return _heights[row * Cols + col];
        }
    }

    public sealed class TerrainTakeoff
    {
        public string Id { get; internal set; }
        public TrackPoint Center { get; internal set; }
        public TrackPoint Forward { get; internal set; }
        public double Width { get; internal set; }
        public double Progress { get; internal set; }
        public double LaunchBoost { get; internal set; }
        public double LaunchSlope { get; internal set; }
        public double MinimumSpeed { get; internal set; }
        public double PlanningSpeed { get; internal set; }
    }
}
