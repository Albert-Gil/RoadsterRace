namespace RoadsterRace.Core.Diagnostics
{
    /// <summary>One instant on the display clock and on the wall clock. The host clock was read on both sides of the other.</summary>
    public struct ClockPair
    {
        public double HostMs;
        public double EpochMs;
        /// <summary>Host time between the two host readings: the most the pair can be off.</summary>
        public double SpreadMs;
    }

    /// <summary>
    /// The raw first frames of one launch, for the first stable frame (U2.0.2). Nothing is judged here: the definition is applied
    /// on the PC by <c>unity/Tools/first-stable-frame.mjs</c>. Host times are on the clock of the present reports (ms).
    /// </summary>
    public sealed class LaunchTrace
    {
        /// <summary>Process start on the wall clock, ms since the Unix epoch.</summary>
        public double? ProcessStartEpochMs;
        /// <summary>iOS started the process ahead of the tap, so process start is not the start of the launch.</summary>
        public bool Prewarmed;
        /// <summary>Read when the app loads UnityFramework: inside main(), before UIApplicationMain.</summary>
        public ClockPair? Loaded;
        /// <summary>Read when the first scene frame without the splash had been rendered, before it was submitted.</summary>
        public ClockPair? Ready;
        /// <summary>Index of that frame in the arrays.</summary>
        public int? ReadyFrame;
        /// <summary>Frames after this many are not kept.</summary>
        public int Capacity;
        /// <summary>One entry per submitted drawable, in submission order.</summary>
        public double[] DrawableIds;
        public double[] SubmittedMs;
        /// <summary>Null: no report arrived before the export. Zero: never shown.</summary>
        public double?[] PresentedMs;
        /// <summary>The first touch of the launch, when the app handled it.</summary>
        public double? TouchedMs;
        /// <summary>The first time the app lost focus or was paused.</summary>
        public double? InterruptedMs;
    }
}
