using NUnit.Framework;
using RoadsterRace.Core.Diagnostics;

namespace RoadsterRace.Tests.EditMode
{
    /// <summary>The frame statistics follow the historical U0.10 web sampler (ref-u0: src/presentation/race-sampler.ts).</summary>
    public sealed class FrameSamplerTests
    {
        private static FrameSampler Filled(params double[] intervals)
        {
            var sampler = new FrameSampler();
            foreach (double ms in intervals)
            {
                sampler.Record(ms, IntervalKind.Active);
            }
            return sampler;
        }

        [Test]
        public void PercentilesAreNearestRank()
        {
            var sampler = new FrameSampler();
            for (int ms = 1; ms <= 100; ms++)
            {
                sampler.Record(ms, IntervalKind.Active);
            }
            FrameSummary s = sampler.Summary();
            Assert.AreEqual(50, s.P50Ms);
            Assert.AreEqual(95, s.P95Ms);
            Assert.AreEqual(99, s.P99Ms);
            Assert.AreEqual(100, s.MaxMs);
            Assert.AreEqual(100, s.Frames);
            Assert.AreEqual(100, s.TotalFrames);
            Assert.AreEqual(5050, s.ActiveMs, 1e-9);
        }

        [Test]
        public void PercentilesOfAFewSamplesRoundTheRankUp()
        {
            // ceil(3 * 0.5) = 2nd, ceil(3 * 0.95) = 3rd, ceil(3 * 0.99) = 3rd of 10, 20, 30 (unsorted input).
            FrameSummary s = Filled(30, 10, 20).Summary();
            Assert.AreEqual(20, s.P50Ms);
            Assert.AreEqual(30, s.P95Ms);
            Assert.AreEqual(30, s.P99Ms);
        }

        [Test]
        public void OneSampleIsEveryPercentile()
        {
            FrameSummary s = Filled(17).Summary();
            Assert.AreEqual(17, s.P50Ms);
            Assert.AreEqual(17, s.P95Ms);
            Assert.AreEqual(17, s.P99Ms);
        }

        [Test]
        public void NoActiveIntervalLeavesPercentilesAndMaximumNull()
        {
            FrameSummary s = new FrameSampler().Summary();
            Assert.IsNull(s.P50Ms);
            Assert.IsNull(s.P95Ms);
            Assert.IsNull(s.P99Ms);
            Assert.IsNull(s.MaxMs);
            Assert.AreEqual(0, s.TotalFrames);
            Assert.AreEqual(0, s.ActiveMs);
            Assert.IsFalse(s.Truncated);
        }

        [Test]
        public void JankThresholdsAreExclusive()
        {
            // 20 ms and 34 ms are not over; the next representable step is. Over 250 ms is a slow frame, and also jank.
            FrameSummary s = Filled(20, 34, 250).Summary();
            Assert.AreEqual(2, s.Over20Frames, "34 and 250 are over 20");
            Assert.AreEqual(1, s.Over34Frames, "only 250 is over 34");
            Assert.AreEqual(0, s.SlowFrames);

            s = Filled(20.001, 34.001, 250.001).Summary();
            Assert.AreEqual(3, s.Over20Frames);
            Assert.AreEqual(2, s.Over34Frames);
            Assert.AreEqual(1, s.SlowFrames);
        }

        [Test]
        public void SlowFramesStillCountAsActiveTime()
        {
            FrameSummary s = Filled(16, 900, 16).Summary();
            Assert.AreEqual(3, s.TotalFrames);
            Assert.AreEqual(932, s.ActiveMs, 1e-9);
            Assert.AreEqual(900, s.MaxMs);
        }

        [Test]
        public void TheFirstFrameOnlyOpensAnInterval()
        {
            var sampler = new FrameSampler();
            sampler.Frame(1000);
            Assert.AreEqual(0, sampler.ActiveFrames);
            sampler.Frame(1016);
            Assert.AreEqual(1, sampler.ActiveFrames);
            Assert.AreEqual(16, sampler.ActiveElapsedMs, 1e-9);
        }

        [Test]
        public void HiddenIntervalsAreCountedButNeverMeasured()
        {
            var sampler = new FrameSampler();
            sampler.Frame(0);
            sampler.Frame(16);
            sampler.Frame(3_600_016, hidden: true);
            sampler.Frame(3_600_032);
            FrameSummary s = sampler.Summary();
            Assert.AreEqual(1, s.HiddenIntervals);
            Assert.AreEqual(2, s.TotalFrames);
            Assert.AreEqual(32, s.ActiveMs, 1e-9);
            Assert.AreEqual(16, s.MaxMs);
        }

        [Test]
        public void LoadingIntervalsAreCountedButNeverMeasured()
        {
            var sampler = new FrameSampler();
            sampler.Frame(0, loading: true);
            sampler.Frame(700, loading: false);
            sampler.Frame(716);
            FrameSummary s = sampler.Summary();
            Assert.AreEqual(1, s.LoadingIntervals);
            Assert.AreEqual(1, s.TotalFrames);
            Assert.AreEqual(16, s.ActiveMs, 1e-9);
        }

        [Test]
        public void HiddenWinsOverLoadingForTheSameInterval()
        {
            var sampler = new FrameSampler();
            sampler.Frame(0, loading: true);
            sampler.Frame(500, hidden: true);
            FrameSummary s = sampler.Summary();
            Assert.AreEqual(1, s.HiddenIntervals);
            Assert.AreEqual(0, s.LoadingIntervals);
        }

        [Test]
        public void ZeroNegativeAndNaNIntervalsAreIgnored()
        {
            var sampler = new FrameSampler();
            sampler.Record(0, IntervalKind.Active);
            sampler.Record(-5, IntervalKind.Active);
            sampler.Record(double.NaN, IntervalKind.Active);
            sampler.Record(-5, IntervalKind.Hidden);
            FrameSummary s = sampler.Summary();
            Assert.AreEqual(0, s.TotalFrames);
            Assert.AreEqual(0, s.HiddenIntervals);
        }

        [Test]
        public void RetentionStopsAtTheCapButEveryIntervalIsCounted()
        {
            var sampler = new FrameSampler();
            for (int i = 0; i < FrameSampler.MaxSamples + 10; i++)
            {
                sampler.Record(1, IntervalKind.Active);
            }
            FrameSummary s = sampler.Summary();
            Assert.AreEqual(FrameSampler.MaxSamples, s.Frames);
            Assert.AreEqual(FrameSampler.MaxSamples + 10, s.TotalFrames);
            Assert.IsTrue(s.Truncated);
            Assert.AreEqual(FrameSampler.MaxSamples + 10, s.ActiveMs, 1e-6);
        }

        [Test]
        public void ATwelveMinuteRunAt120HzIsNotTruncated()
        {
            // The web cap (36,000) would cut a twelve-minute run at 60 Hz; this cap holds 30 minutes at 120 Hz.
            Assert.GreaterOrEqual(FrameSampler.MaxSamples, 12 * 60 * 120);
        }

        [Test]
        public void SummaryDoesNotDisturbTheRun()
        {
            var sampler = new FrameSampler();
            sampler.Record(30, IntervalKind.Active);
            sampler.Record(10, IntervalKind.Active);
            sampler.Summary();
            sampler.Record(20, IntervalKind.Active);
            FrameSummary s = sampler.Summary();
            Assert.AreEqual(20, s.P50Ms);
            Assert.AreEqual(3, s.TotalFrames);
        }
    }
}
