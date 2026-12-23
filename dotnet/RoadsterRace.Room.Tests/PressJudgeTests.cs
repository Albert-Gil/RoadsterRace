using System.Linq;
using Xunit;

namespace RoadsterRace.Room.Tests
{
    public sealed class PressJudgeTests
    {
        [Fact]
        public void EveryPressCaseGetsItsOutcomeAndTick()
        {
            var cases = Fixtures.Json("net", "protocol", "press-cases.json").AsArray();
            Assert.NotEmpty(cases);
            foreach (var c in cases)
            {
                string name = (string)c["name"], expected = (string)c["expect"]["outcome"];
                // The cases carry the version 1 envelope; a press has the same fields in both versions.
                c["press"]["v"] = Protocol.Version;
                var press = (Press)Wire.Read(c["press"]);
                // The seat is the room's own check, before the judge (RoomTests).
                if (expected == "not-your-seat") { Assert.NotEqual((long)c["sessionSeat"], press.Seat); continue; }
                Assert.Equal((long)c["sessionSeat"], press.Seat);
                var waiting = c["waiting"].AsArray().Select(w => new PendingPress((int)w["seat"], Wire.Ability((string)w["ability"]), 0, 0)).ToList();
                var verdict = PressJudge.Judge(press, (long)c["round"], (bool)c["racing"], (long)c["serverTick"], (long)c["lastSequence"], waiting, new Timing());
                Assert.Equal((name, expected, (long)c["expect"]["tick"]), (name, verdict.Refusal ?? "accepted", verdict.Tick));
                // A judged press uses up its sequence; one that is not judged at all does not (section 6).
                bool judged = expected != Outcome.NotRacing && press.Sequence > (long)c["lastSequence"];
                Assert.Equal((name, judged ? press.Sequence : (long)c["lastSequence"]), (name, verdict.LastSequence));
            }
        }
    }
}
