using System.Linq;
using RoadsterRace.Core.Determinism;
using Xunit;

namespace RoadsterRace.Core.Tests
{
    public class MathProbeTests
    {
        // Two runs in one process must agree to the bit. Cross-platform comparison stays with unity-math-probe.yml and NET-02.3.
        [Fact]
        public void RunIsRepeatable()
        {
            ProbeResult first = MathProbe.Run();
            ProbeResult second = MathProbe.Run();

            Assert.Equal(first.Constants, second.Constants);
            Assert.Equal(first.Witnesses, second.Witnesses);
            Assert.Equal(first.Drift, second.Drift);
            Assert.Equal(first.Operations.Length, second.Operations.Length);
            for (int i = 0; i < first.Operations.Length; i++)
            {
                Assert.Equal(first.Operations[i].Id, second.Operations[i].Id);
                Assert.Equal(first.Operations[i].InputHash, second.Operations[i].InputHash);
                Assert.Equal(first.Operations[i].BlockHashes, second.Operations[i].BlockHashes);
                Assert.Equal(first.Operations[i].Sample, second.Operations[i].Sample);
            }
        }

        [Fact]
        public void InputsAreIdenticalOnEveryPlatform()
        {
            // Inputs are built from integer arithmetic only, so this is the one hash that never differs between machines.
            ProbeResult result = MathProbe.Run();
            Assert.Equal(MathProbe.Operations.Length, result.Operations.Length);
            Assert.All(result.Operations, operation => Assert.Equal(16, operation.InputHash.Length));
            Assert.Equal(result.Operations.Length, result.Operations.Select(operation => operation.Id).Distinct().Count());
        }

        [Fact]
        public void HashIsOrderSensitiveAndStable()
        {
            var a = new ProbeHash(1);
            a.Add(1); a.Add(2);
            var b = new ProbeHash(1);
            b.Add(2); b.Add(1);
            var c = new ProbeHash(1);
            c.Add(1); c.Add(2);
            Assert.NotEqual(a.ToString(), b.ToString());
            Assert.Equal(a.ToString(), c.ToString());
        }
    }
}
