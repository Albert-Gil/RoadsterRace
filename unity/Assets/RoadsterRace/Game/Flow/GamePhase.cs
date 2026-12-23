namespace RoadsterRace.Game.Flow
{
    /// <summary>The interface phases of src/app/phases.ts: 18 offline game phases, then Diagnostics and Error.</summary>
    public enum GamePhase
    {
        Welcome, Setup, Handoff, Drawing, Preview, Ready, Countdown, Racing, Paused, Results,
        TourIntro,
        /// <summary>Asks whether to discard the saved tournament. The web calls this phase tour-resume.</summary>
        TourResume,
        TourExit, TourReplace, TutorialIntro,
        /// <summary>A tutorial race, frozen until the player tries the prompted ability.</summary>
        Coaching,
        Collection, Challenges,
        Diagnostics, Error,
    }
}
