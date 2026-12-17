using System;
using NUnit.Framework;
using RoadsterRace.Core.Diagnostics;
using static RoadsterRace.Tests.EditMode.DiagnosticsTestData;

namespace RoadsterRace.Tests.EditMode
{
    /// <summary>The record rules, including the U0.10.1 F1 correction: every reading is due on accumulated active time.</summary>
    public sealed class DiagnosticsSessionTests
    {
        private const double TenMinutes = 600_000;

        [Test]
        public void NextProbeDueStepsFifteenSecondsAndStopsAtTheTenMinuteMark()
        {
            Assert.AreEqual(15_000, DiagnosticsSession.NextProbeDue(0));
            Assert.AreEqual(30_000, DiagnosticsSession.NextProbeDue(15_000));
            Assert.AreEqual(TenMinutes, DiagnosticsSession.NextProbeDue(590_000), "605 s would pass the mark");
            Assert.AreEqual(TenMinutes, DiagnosticsSession.NextProbeDue(585_000));
            Assert.AreEqual(TenMinutes, DiagnosticsSession.NextProbeDue(599_999));
            Assert.AreEqual(615_000, DiagnosticsSession.NextProbeDue(TenMinutes), "after the mark it is plain 15 s steps");
            Assert.AreEqual(700_000 + 15_000, DiagnosticsSession.NextProbeDue(700_000));
        }

        [Test]
        public void ReadingsAreTakenEveryFifteenSecondsOfActiveTimeAndTheTenMinuteReadingIsTheFirstAtTheMark()
        {
            DiagnosticsSession session = Started();
            Drive(session, 0, 605_000);

            Assert.AreEqual(41, session.Record.Probes.Count, "the start reading plus 40 on the clock to 600 s");
            Assert.IsNotNull(session.Record.TenMinute);
            Assert.AreSame(session.Record.Probes[40], session.Record.TenMinute);
            Assert.GreaterOrEqual(session.Record.TenMinute.ActiveMs, TenMinutes);
            Assert.LessOrEqual(session.Record.TenMinute.ActiveMs, TenMinutes + Step60Hz + 1, "due within a frame of the mark");
            for (int i = 1; i < session.Record.Probes.Count; i++)
            {
                long gap = session.Record.Probes[i].ActiveMs - session.Record.Probes[i - 1].ActiveMs;
                Assert.GreaterOrEqual(gap, 14_000, $"reading {i} comes a full interval after the last");
                Assert.LessOrEqual(gap, 15_000 + 2 * Step60Hz, $"reading {i} is not late");
            }
            for (int i = 0; i < 40; i++)
            {
                Assert.Less(session.Record.Probes[i].ActiveMs, (long)TenMinutes, $"reading {i} is before the mark");
            }
        }

        [Test]
        public void NoTenMinuteReadingBeforeTenMinutes()
        {
            DiagnosticsSession session = Started();
            Drive(session, 0, 599_000);
            Assert.IsNull(session.Record.TenMinute);
        }

        [Test]
        public void HiddenTimeNeverAdvancesTheClockOrMakesAReadingDue()
        {
            DiagnosticsSession session = Started();
            double t = Drive(session, 0, 100_000);
            int probes = session.Record.Probes.Count;

            t += 3_600_000;
            session.Frame(t, hidden: true);
            Assert.IsFalse(session.ProbeDue, "an hour in the background is not an hour of racing");
            Assert.AreEqual(probes, session.Record.Probes.Count);
            Assert.AreEqual(100_000, session.ActiveMs, Step60Hz + 1);

            Drive(session, t, 100_000);
            Assert.AreEqual(200_000, session.ActiveMs, 2 * Step60Hz + 1);
            Assert.IsNull(session.Record.TenMinute);
        }

        [Test]
        public void LoadingTimeNeverAdvancesTheClock()
        {
            // The U0.10.1 F1 failure: loading time in the racing phase latched the ten-minute reading early.
            var session = new DiagnosticsSession("unity-test", EpochBase);
            session.BeginRun(Context(), Reading(), Environment(), EpochBase);
            session.Frame(0, loading: true);
            session.Frame(700_000);
            Assert.AreEqual(0, session.ActiveMs);
            Assert.IsFalse(session.ProbeDue);
            Assert.IsNull(session.Record.TenMinute);
        }

        [Test]
        public void TheActiveClockContinuesAcrossRuns()
        {
            DiagnosticsSession session = Started();
            double t = Drive(session, 0, 590_000);
            RunRecord first = session.EndRun(Reading(), Environment(), EpochBase + (long)t);
            long carried = session.Record.ActiveMs;
            Assert.AreEqual(Math.Round(first.Frames.ActiveMs), carried);
            Assert.AreEqual(590_000, carried, Step60Hz + 1);
            Assert.IsNull(session.Record.TenMinute);

            session.BeginRun(Context(), Reading(), Environment(), EpochBase + (long)t);
            session.Frame(t);
            Drive(session, t, 20_000);

            Assert.IsNotNull(session.Record.TenMinute, "590 s in run 1 plus run 2 reaches the mark");
            Assert.GreaterOrEqual(session.Record.TenMinute.ActiveMs, TenMinutes);
            Assert.LessOrEqual(session.Record.TenMinute.ActiveMs, TenMinutes + Step60Hz + 1);
            Assert.AreEqual(1, session.Record.Runs.Count);
            session.EndRun(Reading(), Environment(), EpochBase + (long)t + 20_000);
            Assert.AreEqual(2, session.Record.Runs.Count);
            Assert.AreEqual(carried, session.Record.Runs[1].ActiveMsBefore);
        }

        [Test]
        public void EachRunHasItsOwnTenMinuteReading()
        {
            // U1.8 F6: the session mark fell 10 to 15 s off in the second run and the reading had to be found by hand.
            DiagnosticsSession session = Started();
            double t = Drive(session, 0, 12_300);
            RunRecord warmUp = session.EndRun(Reading(), Environment(), EpochBase + (long)t);
            session.BeginRun(Context(), Reading(), Environment(), EpochBase + (long)t);
            session.Frame(t);
            t = Drive(session, t, 720_000);
            RunRecord run = session.EndRun(Reading(), Environment(), EpochBase + (long)t);

            Assert.IsNull(warmUp.TenMinute);
            long atRun = run.TenMinute.ActiveMs - run.ActiveMsBefore;
            Assert.GreaterOrEqual(atRun, TenMinutes - 1);
            Assert.LessOrEqual(atRun, TenMinutes + Step60Hz + 1);
            Assert.Less(session.Record.TenMinute.ActiveMs, run.TenMinute.ActiveMs, "the record's own mark is unchanged and comes first");
            CollectionAssert.Contains(session.Record.Probes, run.TenMinute);
        }

        [Test]
        public void TimeOutsideGameplayIsExcludedIncludingBothEdges()
        {
            DiagnosticsSession session = Started();
            double t = Drive(session, 0, 1_000);
            double active = session.ActiveMs;
            session.SetGameplay(false);
            t = Drive(session, t, 600_000);
            Assert.AreEqual(active, session.ActiveMs, "menus never advance active time");
            session.SetGameplay(true);
            Drive(session, t, 1_000);
            RunRecord run = session.EndRun(Reading(), Environment(), EpochBase);
            Assert.AreEqual(600_000, run.Frames.ExcludedMs, 3 * Step60Hz);
            Assert.AreEqual(2_000, run.Frames.ActiveMs, 3 * Step60Hz);

            session.SetGameplay(false);
            session.BeginRun(Context(), Reading(), Environment(), EpochBase);
            session.Frame(0);
            Drive(session, 0, 1_000);
            Assert.AreEqual(0, session.ActiveFrames, "a run begun in a menu starts excluded");
        }

        [Test]
        public void EndingARunAddsItsRecordAndItsEndReading()
        {
            DiagnosticsSession session = Started(Reading(footprint: 111));
            double t = Drive(session, 0, 20_000);
            PlatformReading end = Reading(ThermalState.Serious, 222, warnings: 2);
            RunRecord run = session.EndRun(end, Environment(), EpochBase + (long)t);

            Assert.IsFalse(session.Running);
            Assert.AreEqual(111, run.Start.PhysFootprintBytes);
            Assert.AreEqual(222, run.End.PhysFootprintBytes);
            Assert.AreEqual(ThermalState.Serious, run.End.Thermal);
            Assert.AreEqual(2, run.End.MemoryWarnings);
            Assert.AreEqual(0, run.ActiveMsBefore);
            Assert.IsFalse(run.InProgress);
            Assert.AreSame(run.End, session.Record.Probes[session.Record.Probes.Count - 1]);
        }

        [Test]
        public void ThermalChangesRecordOnlyChanges()
        {
            var session = new DiagnosticsSession("unity-test", EpochBase);
            session.NoteThermal(ThermalState.Nominal, 1);
            session.NoteThermal(ThermalState.Nominal, 2);
            session.NoteThermal(ThermalState.Fair, 3);
            session.NoteThermal(ThermalState.Fair, 4);
            session.NoteThermal(ThermalState.Nominal, 5);
            var changes = session.Record.ThermalChanges;
            Assert.AreEqual(3, changes.Count);
            Assert.AreEqual(1, changes[0].EpochMs);
            Assert.AreEqual(ThermalState.Fair, changes[1].State);
            Assert.AreEqual(5, changes[2].EpochMs);
        }

        [Test]
        public void OnlyOneRunAtATime()
        {
            DiagnosticsSession session = Started();
            Assert.Throws<InvalidOperationException>(() => session.BeginRun(Context(), Reading(), Environment(), EpochBase));
            session.EndRun(Reading(), Environment(), EpochBase);
            Assert.Throws<InvalidOperationException>(() => session.EndRun(Reading(), Environment(), EpochBase));
        }

        [Test]
        public void FramesAndReadingsAreIgnoredWhenNoRunIsGoing()
        {
            var session = new DiagnosticsSession("unity-test", EpochBase);
            session.Frame(0);
            session.Frame(16);
            Assert.IsFalse(session.ProbeDue);
            Assert.AreEqual(0, session.ActiveMs);
            Assert.AreEqual(0, session.ActiveFrames);
            session.MarkResized();
        }

        [Test]
        public void ResizeIsRecordedOnTheOpenRunOnly()
        {
            DiagnosticsSession session = Started();
            Drive(session, 0, 1_000);
            session.MarkResized();
            RunRecord first = session.EndRun(Reading(), Environment(), EpochBase);
            Assert.IsTrue(first.Resized);

            session.BeginRun(Context(), Reading(), Environment(), EpochBase);
            RunRecord second = session.EndRun(Reading(), Environment(), EpochBase);
            Assert.IsFalse(second.Resized, "a resize belongs to the run it happened in");
        }

        [Test]
        public void SnapshotAddsTheOpenRunWithoutChangingTheRecord()
        {
            DiagnosticsSession session = Started();
            double t = Drive(session, 0, 30_000);
            int probes = session.Record.Probes.Count;

            DiagnosticsRecord snapshot = session.Snapshot(Reading(footprint: 999), Environment(), EpochBase + (long)t);

            Assert.IsTrue(session.Running, "the run keeps going");
            Assert.AreEqual(0, session.Record.Runs.Count);
            Assert.AreEqual(0, session.Record.ActiveMs);
            Assert.AreEqual(probes, session.Record.Probes.Count, "no reading is added");

            Assert.AreEqual(1, snapshot.Runs.Count);
            Assert.IsTrue(snapshot.Runs[0].InProgress);
            Assert.AreEqual(999, snapshot.Runs[0].End.PhysFootprintBytes);
            Assert.AreEqual(30_000, snapshot.ActiveMs, Step60Hz + 1);
            Assert.AreEqual(session.Record.Probes.Count, snapshot.Probes.Count);

            Drive(session, t, 1_000);
            Assert.AreEqual(31_000, session.ActiveMs, 2 * Step60Hz + 1, "measuring went on");
        }

        [Test]
        public void SnapshotOfAnEndedSessionHasNoInProgressRun()
        {
            DiagnosticsSession session = Started();
            Drive(session, 0, 1_000);
            session.EndRun(Reading(), Environment(), EpochBase);
            DiagnosticsRecord snapshot = session.Snapshot(Reading(), Environment(), EpochBase);
            Assert.AreEqual(1, snapshot.Runs.Count);
            Assert.IsFalse(snapshot.Runs[0].InProgress);
        }
    }
}
