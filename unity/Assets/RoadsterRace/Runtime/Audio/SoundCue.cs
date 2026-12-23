namespace RoadsterRace.Runtime.Sounds
{
    /// <summary>The short sounds of src/presentation/audio-assets.ts.</summary>
    public enum SoundCue
    {
        None, Countdown, Start, Thrust, Hop, Drift, Lap, Finish,
        /// <summary>Thrust has recharged, or sound was switched on.</summary>
        Ready,
        Collision, CarImpact, Scrape, Recovery, Takeoff, Landing, Splash,
        UiSelect, UiConfirm, UiBack,
        /// <summary>The drawing clock of online play at 5 and 4 seconds, and at the last three.</summary>
        ClockTick, ClockFinal,
    }

    public static class SoundCues
    {
        // Clip and gain of each cue. The last seven are the web's synthesized sounds (WebAudio/record.mjs).
        internal static readonly (SoundCue Cue, string Clip, float Gain)[] Clips =
        {
            (SoundCue.Countdown, "countdown_tick", .8f), (SoundCue.Start, "race_start", 1), (SoundCue.Thrust, "forward_thrust", 1),
            (SoundCue.Hop, "hop_thrusters", 1), (SoundCue.Landing, "heavy_landing", .8f), (SoundCue.Collision, "barrier_impact", .85f),
            (SoundCue.CarImpact, "car_to_car_impact", .85f), (SoundCue.Splash, "water_splash", .8f), (SoundCue.Finish, "race_finished", 1),
            (SoundCue.Recovery, "car_recovery", .7f), (SoundCue.UiSelect, "menu_selection", .35f), (SoundCue.UiConfirm, "menu_confirmation", .45f),
            (SoundCue.UiBack, "back_cancel", .35f),
            (SoundCue.Drift, "drift", 1), (SoundCue.Scrape, "scrape", 1), (SoundCue.Takeoff, "takeoff", 1), (SoundCue.Lap, "lap", 1),
            (SoundCue.Ready, "ready", 1), (SoundCue.ClockTick, "clock_tick", 1), (SoundCue.ClockFinal, "clock_final", 1),
        };

        /// <summary>The cue of a race event; None for an event without one.</summary>
        public static SoundCue For(string raceEvent) => raceEvent switch
        {
            "thrust" => SoundCue.Thrust,
            "hop" => SoundCue.Hop,
            "drift" => SoundCue.Drift,
            "lap" => SoundCue.Lap,
            "finish" => SoundCue.Finish,
            "collision" => SoundCue.Collision,
            "car-impact" => SoundCue.CarImpact,
            "scrape" => SoundCue.Scrape,
            "recovery" => SoundCue.Recovery,
            "takeoff" => SoundCue.Takeoff,
            "landing" => SoundCue.Landing,
            "splash" => SoundCue.Splash,
            _ => SoundCue.None,
        };

        /// <summary>The same cue again within this many seconds is not heard, however many cars cause it.</summary>
        public static double Pause(SoundCue cue) => cue == SoundCue.Thrust ? .055 : cue == SoundCue.Drift ? .6 : .12;

        /// <summary>How loud an event is: impacts by their speed in m/s, everything else full.</summary>
        public static float Strength(SoundCue cue, double? intensity) =>
            !intensity.HasValue ? 1 : cue == SoundCue.Scrape ? Clamp(intensity.Value, .4f) : Clamp(intensity.Value / 12, .12f);

        private static float Clamp(double value, float least) => value < least ? least : value > 1 ? 1 : (float)value;
    }
}
