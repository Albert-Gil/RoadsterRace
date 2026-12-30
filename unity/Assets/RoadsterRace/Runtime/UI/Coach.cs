using System.Globalization;
using RoadsterRace.Core.Host;
using RoadsterRace.Core.Vehicle;

namespace RoadsterRace.Runtime.UI
{
    /// <summary>
    /// What the tutorial says (src/ui/panels/tutorial.ts), all made before a race. It explains drawing, Thrust and Hop only; where else a
    /// line or a Hop can go is for the player to discover.
    /// </summary>
    internal sealed class Coach
    {
        public readonly string Title, Body, Action, Spoken;

        private Coach(string title, string body, string action = "")
        {
            (Title,Body,Action) = (title,body,action);
            Spoken = title + (title.EndsWith(".") ? " " : ". ") + body + (action == "" ? "" : " " + action);
        }

        private static string Seconds(double value) => value.ToString("0.#",CultureInfo.InvariantCulture);

        public static readonly Coach
            Draw = new Coach("Draw one lap.","Start in the green box and follow the arrows all the way around. Your finger sets the pace: slow into corners, quick on straights. Lift after the finish line. Not sure? Tap Example."),
            Preview = new Coach("Your line is ready.","The car follows this line at the pace you drew. Tap Race to drive it, or Redraw to try again."),
            Start = new Coach("Hands off the wheel.","Your car steers and keeps your pace by itself.","You time Thrust and Hop."),
            Thrust = new Coach("Thrust","A " + Seconds(VehicleRules.ThrustDuration) + "-second burst of speed. It recharges in " + Seconds(VehicleRules.ThrustRecharge) + " seconds, so save it for a straight.","Tap THRUST now."),
            Hop = new Coach("Hop","The car lifts off for about " + Seconds(2*VehicleRules.HopLaunchSpeed/VehicleRules.HopGravity) + " seconds, to leap over a rival in your way. It can barely steer in the air, so hop where your line runs straight.","Tap HOP now.");

        public static Coach For(Ability ability) => ability == Ability.Thrust ? Thrust : Hop;

        public static readonly string AfterThrust = "Thrust used. Ready again in " + Seconds(VehicleRules.ThrustRecharge) + " s.";
        public const string AfterHop = "Nice hop. Now finish the lap.",
            Done = "Draw your line, set the pace with your finger, then time Thrust and Hop. Sharpen your laps in Time Trial, or take on three CPU drivers in Solo Race.";
    }
}
