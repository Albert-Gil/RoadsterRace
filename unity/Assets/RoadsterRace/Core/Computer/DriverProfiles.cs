using System;
using System.Collections.Generic;

namespace RoadsterRace.Core.Computer
{
    /// <summary>Difficulty in src/core/session.ts ('easy', 'normal', 'hard').</summary>
    public enum Difficulty { Easy, Normal, Hard }

    /// <summary>One CPU driver of CPU_DRIVERS (src/core/session.ts): a display name and a paint role.</summary>
    public sealed class ComputerDriver
    {
        public string Name { get; }
        public string Paint { get; }

        internal ComputerDriver(string name, string paint)
        {
            Name = name;
            Paint = paint;
        }
    }

    /// <summary>
    /// NET-02.5.2: the CPU tuning of src/core/computer.ts (COMPUTER_VERSION 4): AI_TUNING, TRACK_AI_TUNING, AI_DRIVING
    /// and the per-circuit thrust share, plus the three driver profiles. Changing a value that alters CPU lines or
    /// decisions requires a computer version bump on both sides.
    /// </summary>
    public static class DriverProfiles
    {
        public const int ComputerVersion = 4;

        /// <summary>CPU_DRIVERS: opponent index 0, 1 and 2 (seats 1, 2 and 3 in a Solo Race).</summary>
        public static readonly IReadOnlyList<ComputerDriver> Drivers = Array.AsReadOnly(new[]
        {
            new ComputerDriver("Apex", "cobalt"), new ComputerDriver("Vector", "solar"), new ComputerDriver("Pulse", "verdant"),
        });

        // AI_DRIVING.
        public const int DecisionTicks = 12;
        public const double CornerGripShare = .64, BrakingShare = .65, ResponseSeconds = .45, FollowingSeconds = .65;
        public const double TrafficRange = 32, MinimumGap = 2.5, LineOffset = 1.8, LineVariation = .22;
        public const double GripSampleSpacing = 4, ThrustGripShare = .82;

        /// <summary>AI_TUNING, with TRACK_AI_TUNING overrides (San Diego Fleet's Easy and Normal pace).</summary>
        public static double Tuning(string trackId, Difficulty difficulty)
        {
            if (trackId == "san-diego-fleet")
            {
                if (difficulty == Difficulty.Easy) return .915;
                if (difficulty == Difficulty.Normal) return .975;
            }
            return difficulty == Difficulty.Easy ? .90 : difficulty == Difficulty.Normal ? .97 : 1;
        }

        /// <summary>THRUST_GRIP_SHARE: San Diego Fleet's crossings are taken airborne (0.92); otherwise AI_DRIVING's 0.82.</summary>
        public static double ThrustShare(string trackId) => trackId == "san-diego-fleet" ? .92 : ThrustGripShare;

        public static Difficulty Parse(string difficulty) => difficulty switch
        {
            "easy" => Difficulty.Easy,
            "normal" => Difficulty.Normal,
            "hard" => Difficulty.Hard,
            _ => throw new ArgumentException($"Unknown difficulty '{difficulty}'.", nameof(difficulty)),
        };
    }
}
