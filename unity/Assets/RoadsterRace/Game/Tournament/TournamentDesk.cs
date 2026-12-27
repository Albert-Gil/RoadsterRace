using System;
using RoadsterRace.Core.Host;
using RoadsterRace.Core.Rules;
using RoadsterRace.Core.Simulation;
using RoadsterRace.Core.Track;
using RoadsterRace.Game.Progression;
using RoadsterRace.Game.Saves;

namespace RoadsterRace.Game.Tournaments
{
    /// <summary>
    /// The saved tournament and the one being played, as src/main.ts handles them. The file is written when a tournament starts
    /// and when a race ends. A race that was interrupted is not in it, so its round starts again with new lines.
    /// </summary>
    public sealed class TournamentDesk
    {
        internal const string File = "tournament.v1.json";
        private readonly SaveFolder _folder;
        private readonly MedalStore _medals;
        private readonly ChallengeStore _challenges;

        /// <summary>The tournament on Home, to go on with or to discard; null when there is none.</summary>
        public Tournament Saved { get; private set; }
        /// <summary>The tournament being played; null outside one.</summary>
        public Tournament Active { get; private set; }
        /// <summary>The round being drawn or raced, or the one whose results show.</summary>
        public int Round { get; private set; }
        /// <summary>There is a file, but this version of the game cannot go on with it. Starting another replaces it.</summary>
        public bool Incompatible { get; private set; }
        /// <summary>The last change could not be stored: it holds until the app closes.</summary>
        public bool SaveFailed { get; private set; }

        public TournamentDesk(SaveFolder folder, Func<string, int?> trackVersion, MedalStore medals, ChallengeStore challenges)
        {
            _folder = folder;
            _medals = medals;
            _challenges = challenges;
            string text = folder.Read(File);
            Saved = Tournament.Parse(text, trackVersion, out bool migrated);
            Incompatible = !string.IsNullOrEmpty(text) && Saved == null;
            if (migrated) folder.Write(File, Saved.ToJson());
            // The app can have closed between storing the last round and its rewards. Unlike on the web, they are not lost.
            if (Saved != null) Reward(Saved);
        }

        /// <summary>Starting needs the player's consent when it replaces a saved tournament.</summary>
        public bool WouldReplace => Saved != null;

        public void Start(Tournament tournament)
        {
            Active = tournament;
            Round = tournament.Round;
            Store();
        }

        /// <summary>Goes on with the saved tournament. When it is complete, its last results show.</summary>
        public bool Resume()
        {
            if (Saved == null) return false;
            Active = Saved;
            BeginRound();
            return true;
        }

        /// <summary>To the next round, after the standings.</summary>
        public void BeginRound() => Round = Math.Min(Active.Round, Active.Series.Rounds.Count - 1);

        /// <summary>
        /// Counts a finished race once and stores it; false when its round is counted already. Call it when the race ends. The
        /// rewards of a complete tournament follow the file, so that no closing of the app can lose or double them.
        /// </summary>
        public bool Commit(RaceSession session) => session.Phase == RacePhase.Results && Commit(session.Plan.Track, session.Standings.Standings());

        /// <summary>The same for the places of a race that ended.</summary>
        public bool Commit(TrackDefinition track, Standing[] standings)
        {
            if (Active == null || Active.Round != Round) return false;
            Active = Active.Commit(Round, track, standings);
            Store();
            Reward(Active);
            return true;
        }

        /// <summary>The championship again: no points, new lines every round.</summary>
        public void Replay() => Start(Active.Replay());

        /// <summary>Leaving a tournament with rounds left asks first. It stays saved either way.</summary>
        public bool AsksBeforeLeaving => Active != null && !Active.Complete;

        /// <summary>Back to Home. A complete tournament has nothing left to go on with, so its file goes.</summary>
        public void Leave()
        {
            if (Active != null && Active.Complete) Discard();
            Active = null;
        }

        /// <summary>Removes the saved tournament, also one that this version cannot read.</summary>
        public void Discard()
        {
            Saved = null;
            Incompatible = false;
            SaveFailed = !_folder.Delete(File);
        }

        private void Store()
        {
            Saved = Active;
            Incompatible = false;
            SaveFailed = !_folder.Write(File, Active.ToJson());
        }

        private void Reward(Tournament t)
        {
            if (!t.Complete) return;
            if (t.CupId != null) _medals.Record(new ProgressEvidence { Human = true, Source = EvidenceSource.Live, Mode = t.Mode, CupId = t.CupId, CupComplete = true });
            if (t.Challenge.HasValue)
                _challenges.Record(Challenges.FrontierChampion, true, t.Challenge.Value ? EvidenceSource.Live : EvidenceSource.Practice, Challenges.FrontierWon(t.Series, t.Mode, t.Difficulty, t.CupId));
        }
    }
}
