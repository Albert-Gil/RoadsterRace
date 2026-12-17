using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RoadsterRace.Core.Diagnostics;

namespace RoadsterRace.Tests.EditMode
{
    /// <summary>U2.0: missed frames, stalls, display intervals, CPU/GPU times and the Q157 memory windows.</summary>
    public sealed class PerformanceSamplerTests
    {
        private static void Show(PresentSampler sampler, double submitted, double presented)
        {
            sampler.Add(new PresentSample { SubmittedMs = submitted, PresentedMs = presented });
        }

        private static PresentSampler Presents()
        {
            var sampler = new PresentSampler(60);
            sampler.Mark(0, IntervalKind.Active);
            return sampler;
        }

        [TestCase(60, 25.0)]
        [TestCase(120, 12.5)]
        public void AMissedFrameIsOverOneAndAHalfTargetPeriods(int target, double threshold)
        {
            var sampler = new FrameSampler(target);
            sampler.Record(threshold, IntervalKind.Active);
            sampler.Record(threshold + 0.001, IntervalKind.Active);
            sampler.Record(threshold * 10, IntervalKind.Hidden);
            FrameSummary s = sampler.Summary();
            Assert.AreEqual(threshold, s.MissedThresholdMs.Value, 1e-9);
            Assert.AreEqual(1, s.MissedFrames);
        }

        [TestCase(0)]
        [TestCase(-1)]
        public void WithoutATargetThereIsNoMissedCount(int target)
        {
            foreach (var sampler in new[] { new FrameSampler(target), new FrameSampler() })
            {
                sampler.Record(500, IntervalKind.Active);
                Assert.IsNull(sampler.Summary().MissedFrames);
                Assert.IsNull(sampler.Summary().MissedThresholdMs);
            }
        }

        [Test]
        public void StallsAreStampedWithRunTimeAndWallClock()
        {
            var sampler = new FrameSampler(60) { EpochOffsetMs = 1_000_000 };
            sampler.Frame(50);
            sampler.Frame(150);
            sampler.Frame(350.4);
            sampler.Frame(9_350.4, hidden: true);
            sampler.Record(101, IntervalKind.Active);
            FrameStall[] stalls = sampler.Summary().Stalls;
            Assert.AreEqual(2, stalls.Length, "100 ms is not over, and hidden time is not a stall");
            Assert.AreEqual(200.4, stalls[0].Ms, 1e-9);
            Assert.AreEqual(300.4, stalls[0].RunMs, 1e-9);
            Assert.AreEqual(1_000_350, stalls[0].EpochMs);
            Assert.IsNull(stalls[1].EpochMs, "no end time given");
        }

        [Test]
        public void StallsPastTheCapAreCounted()
        {
            var sampler = new FrameSampler(60);
            for (int i = 0; i < FrameSampler.MaxStalls + 3; i++) sampler.Record(101, IntervalKind.Active);
            Assert.AreEqual(FrameSampler.MaxStalls, sampler.Summary().Stalls.Length);
            Assert.AreEqual(3, sampler.Summary().StallsDropped);
        }

        [Test]
        public void DisplayIntervalsComeFromDisplayTimesNotSubmission()
        {
            PresentSampler sampler = Presents();
            // Submitted evenly, shown unevenly: an Update-based measure would call this smooth.
            Show(sampler, 0, 30);
            Show(sampler, 16, 46);
            Show(sampler, 32, 80);
            Show(sampler, 48, 96);
            PresentSummary s = sampler.Summary();
            Assert.AreEqual(3, s.Intervals.TotalFrames);
            Assert.AreEqual(34, s.Intervals.MaxMs);
            Assert.AreEqual(16, s.Intervals.P50Ms);
            Assert.AreEqual(1, s.Intervals.MissedFrames);
        }

        [Test]
        public void AFrameNeverShownIsCountedAndTheIntervalSpansIt()
        {
            PresentSampler sampler = Presents();
            Show(sampler, 0, 30);
            Show(sampler, 16, 0);
            Show(sampler, 32, 63);
            PresentSummary s = sampler.Summary();
            Assert.AreEqual(1, s.NotShown);
            Assert.AreEqual(1, s.Intervals.TotalFrames);
            Assert.AreEqual(33, s.Intervals.MaxMs);
        }

        [Test]
        public void LateReportsBelongToTheStateWhenTheyWereSubmitted()
        {
            PresentSampler sampler = Presents();
            // Both changes are known before any report arrives, as when reports lag by a few frames.
            sampler.Mark(40, IntervalKind.Excluded);
            sampler.Mark(80, IntervalKind.Active);
            foreach (double t in new double[] { 0, 16, 32, 48, 64, 96, 112 }) Show(sampler, t, t + 30);
            FrameSummary s = sampler.Summary().Intervals;
            Assert.AreEqual(3, s.TotalFrames, "0-16, 16-32 and 96-112");
            Assert.AreEqual(3, s.ExcludedIntervals, "every interval touching the menu");
            Assert.AreEqual(64, s.ExcludedMs, 1e-9);
        }

        [Test]
        public void FramesSubmittedBeforeTheRunAreIgnored()
        {
            var sampler = new PresentSampler(60);
            sampler.Mark(100, IntervalKind.Active);
            Show(sampler, 90, 120);
            Show(sampler, 99, 136);
            Show(sampler, 110, 152);
            Show(sampler, 126, 168);
            Assert.AreEqual(1, sampler.Summary().Intervals.TotalFrames);
            Assert.AreEqual(16, sampler.ActiveElapsedMs, 1e-9);
        }

        [Test]
        public void AFocusLossBetweenTwoFramesHidesTheirInterval()
        {
            PresentSampler sampler = Presents();
            Show(sampler, 0, 30);
            sampler.Mark(10, IntervalKind.Hidden);
            sampler.Mark(12, IntervalKind.Active);
            Show(sampler, 16, 5_000);
            Show(sampler, 32, 5_016);
            FrameSummary s = sampler.Summary().Intervals;
            Assert.AreEqual(1, s.HiddenIntervals);
            Assert.AreEqual(1, s.TotalFrames);
        }

        [Test]
        public void LostAndOutOfOrderReportsNeverMakeAnInterval()
        {
            PresentSampler sampler = Presents();
            Show(sampler, 0, 30);
            sampler.Gap(4);
            Show(sampler, 96, 126);
            Show(sampler, 112, 120);
            Show(sampler, 128, 142);
            PresentSummary s = sampler.Summary();
            Assert.AreEqual(4, s.Lost);
            Assert.AreEqual(1, s.OutOfOrder);
            Assert.AreEqual(1, s.Intervals.TotalFrames);
            Assert.AreEqual(16, s.Intervals.MaxMs);
        }

        private static void Work(FrameWorkSampler sampler, int frames, double gpu, double main = 5)
        {
            for (int i = 0; i < frames; i++)
            {
                sampler.Add(new FrameWork { CpuFrameMs = 16.7, CpuMainThreadMs = main, CpuRenderThreadMs = 3, GpuMs = gpu });
            }
        }

        [Test]
        public void EngineReportsFromBeforeTheRunAreSkippedAndPercentilesAreNearestRank()
        {
            var sampler = new FrameWorkSampler();
            Work(sampler, 3, 99);
            Assert.IsNull(sampler.Summary(), "not measuring yet");
            sampler.SetActive(true);
            Work(sampler, FrameWorkSampler.LagFrames + 1, 99);
            for (int i = 1; i <= 100; i++) Work(sampler, 1, i, main: i / 10.0);
            sampler.SetActive(false);
            Work(sampler, 3, 99);
            FrameWorkSummary s = sampler.Summary();
            Assert.AreEqual(100, s.Frames);
            Assert.AreEqual(50, s.Gpu.P50);
            Assert.AreEqual(95, s.Gpu.P95);
            Assert.AreEqual(9.5, s.CpuMainThread.P95);
            Assert.AreEqual(100, s.CpuPresentWait.Count);
            Assert.AreEqual(0, s.CpuPresentWait.Max);
        }

        [Test]
        public void AMissingGpuTimeIsCountedAndNeverReadAsZero()
        {
            var sampler = new FrameWorkSampler();
            sampler.SetActive(true);
            Work(sampler, FrameWorkSampler.LagFrames + 1, 0);
            Work(sampler, 3, 0);
            Work(sampler, 1, 8);
            FrameWorkSummary s = sampler.Summary();
            Assert.AreEqual(3, s.GpuMissing);
            Assert.AreEqual(1, s.Gpu.Count);
            Assert.AreEqual(8, s.Gpu.P50);
        }

        /// <summary>Readings every 15 s of a run that began at 50 s of the record.</summary>
        private static List<Probe> Probes(double minutes, System.Func<double, long> footprint)
        {
            return Enumerable.Range(0, (int)(minutes * 4) + 1)
                .Select(i => new Probe { ActiveMs = 50_000 + i * 15_000, PhysFootprintBytes = footprint(i / 4.0), MemoryWarnings = 3 + i / 40 })
                .ToList();
        }

        [Test]
        public void SustainedFootprintIsTheHighestMinuteAfterTheFirst()
        {
            // A launch spike in minute 1 and one 15 s spike later.
            List<Probe> probes = Probes(12, m => m <= 1 ? 900 : m == 5 ? 500 : 300);
            MemorySummary s = MemorySummary.From(probes, 50_000, 950);
            Assert.AreEqual(350, s.SustainedBytes, "one 500 in four readings");
            Assert.AreEqual(950, s.PeakBytes, "the peak keeps minute 1 and the polls");
            Assert.AreEqual(49, s.Samples);
            Assert.AreEqual(1, s.Warnings, "warnings before the run are not its own");
        }

        [TestCase(10L * 1024 * 1024, false)]
        [TestCase(10L * 1024 * 1024 + 1, true)]
        public void GrowthComparesMinutesTwoToFourWithTenToTwelve(long growth, bool flagged)
        {
            MemorySummary s = MemorySummary.From(Probes(12, m => m > 10 ? 1000 + growth : 1000), 50_000, null);
            Assert.AreEqual(1000, s.EarlyMeanBytes);
            Assert.AreEqual(growth, s.GrowthBytes);
            Assert.AreEqual(flagged, s.GrowthFlagged);
        }

        [Test]
        public void ShortRunsAndMissingFootprintsGiveNullsNotGuesses()
        {
            Assert.IsNull(MemorySummary.From(Probes(1.75, _ => 1), 50_000, null).SustainedBytes);
            Assert.AreEqual(1, MemorySummary.From(Probes(2, _ => 1), 50_000, null).SustainedBytes);
            MemorySummary eleven = MemorySummary.From(Probes(11.75, _ => 1), 50_000, null);
            Assert.AreEqual(1, eleven.EarlyMeanBytes);
            Assert.IsNull(eleven.LateMeanBytes);
            Assert.IsNull(eleven.GrowthFlagged);
            MemorySummary none = MemorySummary.From(new List<Probe> { new Probe(), new Probe { ActiveMs = 800_000 } }, 0, null);
            Assert.AreEqual(0, none.Samples);
            Assert.IsNull(none.PeakBytes);
            Assert.IsNull(none.SustainedBytes);
        }
    }
}
