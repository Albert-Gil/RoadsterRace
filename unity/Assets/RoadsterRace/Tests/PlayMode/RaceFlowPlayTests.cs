using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using RoadsterRace.Core.Host;
using RoadsterRace.Core.Route;
using RoadsterRace.Core.Simulation;
using RoadsterRace.Core.State;
using RoadsterRace.Game.Flow;
using RoadsterRace.Runtime;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace RoadsterRace.Tests.PlayMode
{
    /// <summary>U3.1.3: a played race through the app's own phases, with no screens yet.</summary>
    public sealed class RaceFlowPlayTests
    {
        private static RaceScript s_script;
        private BootstrapInfo _app;
        private ScriptedRace _race;

        [UnitySetUp]
        public IEnumerator Open()
        {
            if (s_script == null)
            {
                using var stream = new GZipStream(new MemoryStream(Resources.Load<TextAsset>("Race/Tahoe").bytes),CompressionMode.Decompress);
                s_script = RaceScript.Read(stream);
            }
            _race = s_script.Races.First(r => r.Id == "solo-normal-snowy-tahoe-1l");
            SceneManager.LoadScene(0);
            yield return null;
            yield return null;
            _app = Object.FindAnyObjectByType<BootstrapInfo>();
            _app.SendMessage("OnApplicationFocus",true);
            // One tick per frame, so that a press can be made for its recorded tick.
            Time.captureDeltaTime = 1/60f;
            Assert.IsTrue(_app.Flow.Back());
            foreach (var phase in new[] { GamePhase.Setup,GamePhase.Drawing }) Assert.IsTrue(_app.Flow.Go(phase));
        }

        [TearDown]
        public void Close() => Time.captureDeltaTime = 0;

        private IEnumerator Until(GamePhase phase,int frames = 3000)
        {
            for (int i = 0; i < frames && _app.Flow.Current != phase; i++) yield return null;
            Assert.AreEqual(phase,_app.Flow.Current,"not reached in " + frames + " frames");
        }

        // Real time: the worker does not know about captureDeltaTime.
        private IEnumerator Built(GamePhase from)
        {
            Assert.IsTrue(_app.Race.Preparing);
            for (float end = Time.realtimeSinceStartup+60; _app.Race.Preparing && Time.realtimeSinceStartup < end;)
            {
                Assert.AreEqual(from,_app.Flow.Current,"the screen stays until the race is ready");
                yield return null;
            }
            Assert.AreEqual(GamePhase.Countdown,_app.Flow.Current);
        }

        private IEnumerator Start(CompiledRoute[] line)
        {
            Assert.IsFalse(_app.Race.Start(new RaceSetup(s_script.Track,line)),"no race starts from Drawing");
            var compiled = _app.Race.Compile(s_script.Track,_race.Lines[0]);
            while (!compiled.IsCompleted) yield return null;
            line[0] = compiled.Result.Route;
            Assert.IsTrue(_app.Flow.Go(GamePhase.Preview));
            var setup = new RaceSetup(s_script.Track,line) { Rivals = 3,Difficulty = _race.Difficulty.Value,Seed = _race.Seed };
            Assert.IsTrue(_app.Race.Start(setup));
            Assert.IsFalse(_app.Race.Start(setup),"one race at a time");
            yield return Built(GamePhase.Preview);
        }

        private IEnumerator Play(int until = int.MaxValue)
        {
            var session = _app.Race.Session;
            int next = _race.Presses.TakeWhile(p => p.Tick < session.Tick).Count();
            while (_app.Flow.Current != GamePhase.Results && session.Tick < until)
            {
                for (; _app.Flow.Current == GamePhase.Racing && next < _race.Presses.Count && _race.Presses[next].Tick == session.Tick; next++)
                    _app.Race.Press(0,_race.Presses[next].Ability == "hop" ? Ability.Hop : Ability.Thrust);
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator AFullRaceWithAnInterruptionAndARestartRepeatsTheRecording()
        {
            var phases = new List<GamePhase>();
            yield return Start(new CompiledRoute[1]);
            _app.Flow.Changed += (_,to) => phases.Add(to);
            var session = _app.Race.Session;
            var events = new List<PlayerEvent>();
            session.Happened += events.Add;
            yield return Play(600);
            Assert.AreEqual(GamePhase.Racing,_app.Flow.Current);

            // The app goes to the background, comes back and waits for the player.
            _app.SendMessage("OnApplicationPause",true);
            _app.SendMessage("OnApplicationPause",false);
            Assert.AreEqual(GamePhase.Paused,_app.Flow.Current);
            for (int i = 0; i < 20; i++) yield return null;
            Assert.AreEqual(600,session.Tick);
            Assert.IsFalse(_app.Race.Press(0,Ability.Thrust));
            Assert.IsTrue(_app.Race.Resume());
            yield return Play();
            Assert.AreEqual(_race.Ticks,session.Tick);
            Assert.AreEqual(_race.Hashes.Last(),StateHash.Compute(session.Race.Snapshot()));
            Assert.AreEqual(4,events.Count(e => e.Event.Type == "finish"));
            CollectionAssert.AreEqual(new[] { GamePhase.Racing,GamePhase.Paused,GamePhase.Countdown,GamePhase.Racing,GamePhase.Results },phases);

            Assert.IsTrue(_app.Race.Restart());
            yield return Built(GamePhase.Results);
            Assert.AreNotSame(session,_app.Race.Session);
            yield return Play();
            Assert.AreEqual(_race.Hashes.Last(),StateHash.Compute(_app.Race.Session.Race.Snapshot()));
        }

        [UnityTest]
        public IEnumerator LeavingCancelsTheRaceAndAFailureShowsTheErrorPhase()
        {
            yield return Start(new CompiledRoute[1]);
            yield return Until(GamePhase.Racing);
            Assert.IsTrue(_app.Race.Pause());
            Assert.IsTrue(_app.Race.Restart());
            Assert.IsTrue(_app.Flow.Go(GamePhase.Welcome));
            Assert.IsFalse(_app.Race.Preparing);
            Assert.IsNull(_app.Race.Session);
            Assert.IsFalse(_app.Race.Restart());
            for (int i = 0; i < 60; i++) yield return null;
            Assert.AreEqual(GamePhase.Welcome,_app.Flow.Current);

            foreach (var phase in new[] { GamePhase.Setup,GamePhase.Drawing,GamePhase.Preview }) Assert.IsTrue(_app.Flow.Go(phase));
            LogAssert.Expect(LogType.Exception,new Regex(".+"));
            Assert.IsTrue(_app.Race.Start(new RaceSetup(s_script.Track,new CompiledRoute[1])));
            yield return Until(GamePhase.Error);
        }
    }
}
