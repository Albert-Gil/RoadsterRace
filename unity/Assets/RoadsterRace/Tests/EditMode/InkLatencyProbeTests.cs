using NUnit.Framework;
using RoadsterRace.Core.Diagnostics;

namespace RoadsterRace.Tests.EditMode
{
    public sealed class InkLatencyProbeTests
    {
        [Test]
        public void MeasuresInputToUpdateAndToSubmissionOnOneClock()
        {
            var probe = new InkLatencyProbe();
            probe.Begin(5.000);
            probe.InkUpdated(5.006);
            probe.Submitted(5.011);
            Assert.AreEqual(1, probe.Samples.Count);
            Assert.AreEqual(6.0, probe.Samples[0].UpdateMs, 1e-6);
            Assert.AreEqual(11.0, probe.Samples[0].SubmitMs.Value, 1e-6);
        }

        [Test]
        public void NothingIsRecordedWithoutAStrokeStart()
        {
            var probe = new InkLatencyProbe();
            probe.InkUpdated(1);
            probe.Submitted(2);
            Assert.AreEqual(0, probe.Samples.Count);
        }

        [Test]
        public void SubmissionCompletesOnlyTheSampleOpenedByThatFramesUpdate()
        {
            var probe = new InkLatencyProbe();
            probe.Begin(1.000);
            probe.InkUpdated(1.005);
            probe.Submitted(1.010);
            probe.Submitted(1.030);
            Assert.AreEqual(10.0, probe.Samples[0].SubmitMs.Value, 1e-6);
            probe.Begin(2.000);
            probe.InkUpdated(2.004);
            probe.Begin(3.000);
            probe.InkUpdated(3.004);
            probe.Submitted(3.009);
            Assert.IsFalse(probe.Samples[1].SubmitMs.HasValue, "a sample whose frame never reported submission stays open-ended");
            Assert.AreEqual(9.0, probe.Samples[2].SubmitMs.Value, 1e-6);
        }

        [Test]
        public void KeepsAtMostCapacitySamplesAndCountsTheRest()
        {
            var probe = new InkLatencyProbe();
            for (int i = 0; i < InkLatencyProbe.Capacity + 3; i++)
            {
                probe.Begin(i);
                probe.InkUpdated(i + 0.001);
            }
            Assert.AreEqual(InkLatencyProbe.Capacity, probe.Samples.Count);
            Assert.AreEqual(3, probe.Dropped);
        }

        [Test]
        public void MedianIsNearestRank()
        {
            Assert.IsNull(InkLatencyProbe.Median(new double[0]));
            Assert.AreEqual(2.0, InkLatencyProbe.Median(new[] { 3.0, 1.0, 2.0 }));
            Assert.AreEqual(2.0, InkLatencyProbe.Median(new[] { 4.0, 1.0, 2.0, 3.0 }));
        }
    }
}
