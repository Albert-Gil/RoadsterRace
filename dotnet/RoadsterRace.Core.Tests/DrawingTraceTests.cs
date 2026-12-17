using System;
using Xunit;

namespace RoadsterRace.Core.Tests
{
    public class DrawingTraceTests
    {
        // Time is stored in units of 10 microseconds (seconds * 1000 * 100), positions in millimetres.
        [Fact]
        public void EncodesQuantizedDeltas()
        {
            var trace = new DrawingTrace();
            trace.Append('b', 7, 0.0, 1.0, 2.0);
            trace.Append('m', 7, 0.5, 1.5, 2.25);
            trace.Append('e', 7, 1.0, 2.0, 2.5);

            Assert.True(trace.Complete);
            Assert.Equal(3, trace.Count);
            Assert.Equal(
                "{\"op\":\"bme\",\"pointer\":[7,7,7],\"time\":[0,50000,50000],\"x\":[1000,500,500],\"z\":[2000,250,250]}",
                trace.ToJson());
        }

        [Fact]
        public void RejectsInvalidSequences()
        {
            var trace = new DrawingTrace();
            Assert.Throws<InvalidOperationException>(() => trace.Append('m', 1, 0, 0, 0));
            trace.Append('b', 1, 0, 0, 0);
            Assert.Throws<InvalidOperationException>(() => trace.Append('m', 2, 1, 0, 0));
            Assert.Throws<InvalidOperationException>(() => trace.Append('m', 1, -1, 0, 0));
            Assert.Throws<InvalidOperationException>(() => trace.ToJson());
            trace.Append('e', 1, 1, 0, 0);
            Assert.Throws<InvalidOperationException>(() => trace.Append('m', 1, 2, 0, 0));
        }

        [Fact]
        public void ClearStartsOver()
        {
            var trace = new DrawingTrace();
            trace.Append('b', 1, 0, 0, 0);
            trace.Clear();
            Assert.Equal(0, trace.Count);
            Assert.False(trace.Complete);
        }
    }
}
