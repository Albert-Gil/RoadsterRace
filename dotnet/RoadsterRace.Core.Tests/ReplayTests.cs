using System;
using Xunit;

namespace RoadsterRace.Core.Tests
{
    public class ReplayTests
    {
        // 120 ticks sampled every 60 gives 3 frames per car; columns are centimetre deltas and milliradian deltas.
        private static PositionColumns Straight() => new PositionColumns
        {
            x = new[] { 0, 600, 600 },
            y = new[] { 0, 0, 0 },
            z = new[] { 0, 0, 0 },
            yaw = new[] { 0, 0, 0 },
        };

        [Fact]
        public void SamplesInterpolateBetweenFrames()
        {
            var replay = new Replay(120, 60, new[] { Straight() });

            Assert.Equal(1, replay.Count);
            Assert.Equal(2.0, replay.Duration);
            Assert.Equal(0f, replay.Sample(0, 0).X);
            Assert.Equal(3f, replay.Sample(0, 0.5).X, 3);
            Assert.Equal(6f, replay.Sample(0, 1.0).X, 3);
            Assert.Equal(12f, replay.Sample(0, 99).X, 3);
            Assert.Equal(6f, replay.Sample(0, 1.0).Speed, 3);
        }

        [Fact]
        public void RejectsIncompleteColumns()
        {
            var columns = Straight();
            columns.yaw = new[] { 0, 0 };
            Assert.Throws<ArgumentException>(() => new Replay(120, 60, new[] { columns }));
            Assert.Throws<ArgumentException>(() => new Replay(0, 60, new[] { Straight() }));
        }
    }
}
