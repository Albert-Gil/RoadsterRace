using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using NUnit.Framework;
using RoadsterRace.Core.Determinism;
using RoadsterRace.Runtime.Determinism;
using RoadsterRace.Runtime.Diagnostics;
using UnityEngine;

namespace RoadsterRace.Tests.EditMode
{
    /// <summary>
    /// U1.6: the probe's inputs and exact arithmetic are the ones .NET and V8 produced (pinned), so a difference on another
    /// platform is the platform's. Library functions (sin, cos, atan2, exp) are deliberately not pinned: they are the question.
    /// </summary>
    public sealed class MathProbeTests
    {
        private static ProbeResult s_result;

        private static ProbeResult Result => s_result ?? (s_result = MathProbe.Run());

        private static OperationResult Operation(string id)
        {
            return Result.Operations.Single(o => o.Id == id);
        }

        // From .NET 10 on Windows x64 and from Node's V8, which agree: hash of the inputs, of the first block and of the last.
        [TestCase("add", "82cf543939be549d", "a9776c9d3f2d21aa", "fb75c91c26d153d1")]
        [TestCase("div", "0f2fed68db11c4e1", "13013760ecc7fdd9", "5b37a293c6744370")]
        [TestCase("sqrt", "cbfefa404227ff84", "334d3b4d7d9b6a3b", "96aed1e735017279")]
        [TestCase("dot", "8f5f0a401aa56f6c", "ba31d094c7345c6f", "4ae64609a4726740")]
        [TestCase("angleDelta", "6254284a04d0412a", "bff517c986ee190c", "8cd5ac8a1fbdac78")]
        [TestCase("sinSharedStrict", "2bd4c18aa3c3dcc9", "be5a6848142bdbd0", "3ca4d1eafd4d67a8")]
        public void ExactOperationsMatchTheRecordedReference(string id, string inputs, string firstBlock, string lastBlock)
        {
            OperationResult operation = Operation(id);
            Assert.AreEqual(inputs, operation.InputHash, "inputs");
            Assert.AreEqual(firstBlock, operation.BlockHashes[0], "first block");
            Assert.AreEqual(lastBlock, operation.BlockHashes[MathProbe.Blocks - 1], "last block");
        }

        [Test]
        public void RepeatedRunsAreIdentical()
        {
            var none = new KeyValuePair<string, string>[0];
            Assert.AreEqual(MathProbeExport.ToJson(Result, none), MathProbeExport.ToJson(MathProbe.Run(), none));
        }

        [Test]
        public void WitnessesAreEitherRoundedOrFusedAndTheCallBarrierIsNeverFused()
        {
            Assert.AreEqual(MathProbe.WitnessNames.Length, Result.Witnesses.Length);
            foreach (long bits in Result.Witnesses)
            {
                double value = BitConverter.Int64BitsToDouble(bits);
                Assert.IsTrue(value == 0 || value == Math.Pow(2, -54), value.ToString("R", CultureInfo.InvariantCulture));
            }
            Assert.AreEqual(0L, Result.Witnesses[Array.IndexOf(MathProbe.WitnessNames, "maddCall")]);
        }

        [Test]
        public void DrawnInputsStayInTheirExponentRange()
        {
            uint seed = 12345;
            double smallest = double.MaxValue, largest = 0;
            for (int i = 0; i < 20000; i++)
            {
                double value = Math.Abs(MathProbe.Draw(ref seed, -3, 4));
                smallest = Math.Min(smallest, value);
                largest = Math.Max(largest, value);
            }
            Assert.That(smallest, Is.InRange(0.125, 0.13));
            Assert.That(largest, Is.InRange(31.0, 32.0));
        }

        [Test]
        public void SharedSineIsASine()
        {
            OperationResult shared = Operation("sinShared"), library = Operation("sin");
            uint seed = 99;
            ProbeOperation operation = MathProbe.Operations.Single(o => o.Id == "sinShared");
            for (int i = 0; i < 2000; i++)
            {
                double x = MathProbe.Draw(ref seed, -12, 5);
                Assert.AreEqual(Math.Sin(x), operation.Run(x, 0, 0, 0), 1e-14, x.ToString("R", CultureInfo.InvariantCulture));
            }
            Assert.AreEqual(shared.Sample.Length, library.Sample.Length);
        }

        [Test]
        public void NaNBitsAreCanonicalAndZeroSignsAreKept()
        {
            Assert.AreEqual(0x7FF8000000000000L, MathProbe.Bits(BitConverter.Int64BitsToDouble(unchecked((long)0xFFF8000000000001UL))));
            Assert.AreEqual(long.MinValue, MathProbe.Bits(-0.0));
        }

        [Test]
        public void ExportIsCompleteJsonInAnyCulture()
        {
            CultureInfo previous = Thread.CurrentThread.CurrentCulture;
            try
            {
                Thread.CurrentThread.CurrentCulture = new CultureInfo("ar-SA");
                var runtime = new[] { new KeyValuePair<string, string>("label", "a \"quoted\" \\ name"), new KeyValuePair<string, string>("libc", null) };
                var root = (Dictionary<string, object>)MiniJson.Parse(MathProbeExport.ToJson(Result, runtime));
                Assert.AreEqual(1.0, root["schema"]);
                Assert.AreEqual("u1.6-math-probe", root["source"]);
                var written = (Dictionary<string, object>)root["runtime"];
                Assert.AreEqual("a \"quoted\" \\ name", written["label"]);
                Assert.IsNull(written["libc"]);
                var operations = (List<object>)root["operations"];
                Assert.AreEqual(MathProbe.Operations.Length, operations.Count);
                foreach (Dictionary<string, object> operation in operations)
                {
                    Assert.AreEqual(MathProbe.Blocks * 16, ((string)operation["blocks"]).Length);
                    Assert.AreEqual(MathProbe.SampleSize * 16, ((string)operation["sample"]).Length);
                }
                var drift = (Dictionary<string, object>)root["drift"];
                Assert.AreEqual(DriftProbe.Runs * DriftProbe.Seconds * DriftProbe.Fields * 16, ((string)drift["states"]).Length);
            }
            finally
            {
                Thread.CurrentThread.CurrentCulture = previous;
            }
        }

        [Test]
        public void DriftPathKeepsMovingAndPassesWaypoints()
        {
            for (int run = 0; run < DriftProbe.Runs; run++)
            {
                int last = ((run + 1) * DriftProbe.Seconds - 1) * DriftProbe.Fields;
                Assert.Greater(BitConverter.Int64BitsToDouble(Result.Drift[last + 3]), 5, "speed");
                Assert.Greater(BitConverter.Int64BitsToDouble(Result.Drift[last + 4]), 8, "more than one circuit of waypoints");
            }
        }

        // iPhone 16 Pro Max at native resolution, with the safe areas the U1.3 layout test uses.
        [TestCase(1320, 2868, 0, 102, 1320, 2580)]
        [TestCase(2868, 1320, 186, 63, 2496, 1257)]
        public void ButtonAndResultFitBetweenTheBuildTextAndTheDiagnostics(int width, int height, int x, int y, int w, int h)
        {
            var safe = new Rect(x, y, w, h);
            var layout = new MathProbeLayout(safe, width, height);
            var diagnostics = new DiagnosticsOverlayLayout(safe, width, height);
            float headerBottom = height - safe.yMax + DiagnosticsOverlayLayout.Padding + MathProbeLayout.HeaderLines * layout.FontSize;

            Assert.GreaterOrEqual(layout.Button.yMin, headerBottom);
            Assert.GreaterOrEqual(layout.Result.yMin, layout.Button.yMax);
            Assert.LessOrEqual(layout.Result.yMax, diagnostics.Label.yMin);
            Assert.GreaterOrEqual(layout.Button.xMin, safe.xMin);
            Assert.LessOrEqual(layout.Button.xMax, safe.xMax);
            Assert.GreaterOrEqual(layout.Button.height, 132f, "44 pt at 3x");

            Vector2 inside = new Vector2(layout.Button.center.x, height - layout.Button.center.y);
            Assert.IsTrue(layout.Tapped(inside, inside));
            Assert.IsFalse(layout.Tapped(inside, new Vector2(inside.x, inside.y + layout.Button.height)), "dragged off");
            Assert.IsFalse(layout.Tapped(new Vector2(inside.x, height - inside.y), inside), "y axis");
        }
    }
}
