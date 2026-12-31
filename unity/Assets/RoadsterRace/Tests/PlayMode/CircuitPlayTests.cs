using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using RoadsterRace.Game.Drawings;
using RoadsterRace.Game.Flow;
using RoadsterRace.Game.Saves;
using RoadsterRace.Runtime;
using RoadsterRace.Runtime.Venues;
using UnityEngine;
using UnityEngine.TestTools;

namespace RoadsterRace.Tests.PlayMode
{
    /// <summary>
    /// U3.3.5: the simple choice of Newport Island, San Diego Fleet and LAX for test builds, from Home to the results. The circuit that a
    /// menu names, the one that is drawn on and raced, and the scenery are always the same one.
    /// </summary>
    public sealed class CircuitPlayTests : UiPlay
    {
        private const string Newport = "coastal-launch", Fleet = "san-diego-fleet", Lax = "lax", Change = "Change circuit", Solo = "Solo Race, vs 3 CPU";
        private static readonly Dictionary<string, string> Facts = new Dictionary<string, string>
        {
            [Newport] = "Newport Island, CLUB 2, 351 metres", [Fleet] = "San Diego Fleet, EXPERT 4, 737 metres", [Lax] = "LAX, EXPERT 4, 1313 metres",
        };

        private bool Has(string label) => Ui.Page.Items.Any(i => i.Label == label);
        private VenueScene Scenery => App.GetComponentsInChildren<VenueScene>(true).Single();

        private void Offers(string circuit)
        {
            Assert.IsTrue(Has(Facts[circuit]),"no " + circuit + " on " + Ui.Page.Name + ": " + string.Join(" | ",Ui.Page.Items.Select(i => i.Label)));
            Assert.AreEqual(circuit,Ui.Venue.Id);
        }

        private IEnumerator Choose(string circuit)
        {
            for (int i = 0; i < Facts.Count && !Has(Facts[circuit]); i++) yield return Tap(Change);
            Offers(circuit);
        }

        /// <summary>What is raced behind the menu for the warm-up, and what is drawn on, always has its own scenery.</summary>
        private IEnumerator UntilDrawing()
        {
            for (float end = Time.realtimeSinceStartup+90; Ui.Drawing == null && Time.realtimeSinceStartup < end;)
            {
                if (Ui.Rehearsing != null) Assert.AreEqual(App.Course.id,Ui.Rehearsing.Plan.Track.Id,"the race of the warm-up is on another circuit than the scenery");
                yield return null;
            }
            Assert.IsNotNull(Ui.Drawing,"the circuit is read");
            yield return Frames(3);
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator RaceSetupStepsThroughThreeCircuitsAndKeepsTheChoice()
        {
            string folder = Path.Combine(Application.temporaryCachePath,"roadster-circuits-" + Guid.NewGuid().ToString("N"));
            BootstrapInfo.Saves = new SaveFolder(folder);
            try
            {
                Close();
                yield return null;
                yield return Open();
                Ui.Settings.Race.Laps = 4;
                yield return Tap(Solo);
                Offers(Newport);
                foreach (string next in new[] { Fleet,Lax,Newport,Fleet })
                {
                    yield return Tap(Change);
                    Offers(next);
                }
                Assert.AreEqual(4,Ui.Settings.Race.Laps);
                Close();
                yield return null;
                yield return Open();
                yield return Tap(Solo);
                Offers(Fleet);
                Assert.AreEqual(4,Ui.Settings.Race.Laps);
            }
            finally
            {
                BootstrapInfo.Saves = NoSaves.None;
                if (Directory.Exists(folder)) Directory.Delete(folder,true);
            }
        }

        /// <summary>In build C tournaments and the tutorial stay on Newport Island (Q301 A).</summary>
        [UnityTest, Timeout(300000)]
        public IEnumerator TournamentsAndTheTutorialStayOnNewport()
        {
            yield return Tap(Solo);
            yield return Choose(Lax);
            yield return Tap("Tournament");
            Assert.IsFalse(Has(Change));
            Assert.AreEqual(Newport,Ui.Venue.Id);
            yield return Tap("Single race");
            Offers(Lax);
            yield return Tap("Start");
            yield return UntilDrawing();
            Assert.AreEqual(Lax,App.Course.id);
            yield return Tap("Home");
            yield return Tap("Tutorial, 1 guided lap");
            Assert.AreEqual(Newport,Ui.Venue.Id);
            yield return Tap("Start tutorial");
            yield return UntilDrawing();
            Assert.AreEqual((Newport,Newport),(App.Course.id,Ui.Circuit.Track.Id));
            Assert.AreEqual(Newport,Scenery.Data.circuit);
        }

        /// <summary>From Home to the results, with a line drawn by a finger.</summary>
        [UnityTest, Timeout(600000)]
        public IEnumerator ARaceFromHomeRunsOnItsCircuitWithItsScenery([Values(Fleet,Lax)] string circuit)
        {
            Ui.Settings.FollowCamera = true;
            Ui.Settings.Race.Laps = 1;
            Ui.Settings.Race.DrawingMode = DrawingMode.Whole;
            yield return Tap(Solo);
            yield return Choose(circuit);
            yield return Tap("Start");
            yield return UntilDrawing();
            Assert.AreEqual((circuit,circuit,circuit),(Ui.Circuit.Track.Id,App.Course.id,Scenery.Data.circuit));
            Assert.IsFalse(App.GetComponentsInChildren<Transform>(true).Single(t => t.name == "Drawing start").gameObject.activeInHierarchy,"the start box of the test scene");
            yield return Draw(1,1);
            yield return Until(() => App.Flow.Current == GamePhase.Preview,"the line is accepted: " + Ui.Drawing?.Message);
            yield return Frames(3);
            yield return Tap("Race this line");
            yield return Racing();

            var session = App.Race.Session;
            Assert.AreEqual((circuit,4),(session.Plan.Track.Id,session.Race.Cars.Count));
            for (int i = 0; i < 4000 && App.Flow.Current == GamePhase.Racing; i++)
            {
                if (i%60 == 0 && !session.Race.Cars[0].State.Finished)
                {
                    var at = Camera.main.WorldToViewportPoint(App.transform.Find("Roadster 1").position);
                    Assert.IsTrue(at.z > 0 && at.x > 0 && at.x < 1 && at.y > 0 && at.y < 1,$"the car is at {at} in tick {session.Tick}");
                }
                yield return null;
            }
            for (int i = 0; i < 40000 && App.Flow.Current == GamePhase.Racing; i++) App.Race.Update(1/60.0);
            yield return Frames(3);
            Assert.AreEqual((GamePhase.Results,"results"),(App.Flow.Current,Ui.Page.Name));
            Assert.AreEqual(circuit,App.Course.id);
        }

        /// <summary>With the pictures of Newport still in memory, session C could not say what a circuit needs.</summary>
        [UnityTest, Timeout(300000)]
        public IEnumerator TheCircuitBeforeLeavesTheMemory()
        {
            bool Loaded(string picture) => Resources.FindObjectsOfTypeAll<Texture2D>().Any(t => t.name == picture);
            Assert.IsTrue(Loaded("newport-island") && Loaded("clubhouse-fascia"));
            yield return Tap(Solo);
            yield return Choose(Fleet);
            yield return Tap("Start");
            yield return UntilDrawing();
            yield return Until(() => !Loaded("newport-island") && !Loaded("clubhouse-fascia"),"Newport's pictures are gone",10);
            Assert.IsTrue(Scenery.GetComponentsInChildren<MeshRenderer>(true).All(r => r.sharedMaterial),"and nothing of the new circuit");
            Assert.AreEqual(1,App.transform.Cast<Transform>().Count(t => t.Find("Scenery")));
        }

        [UnityTest, Timeout(400000)]
        public IEnumerator TheChoiceFitsOnEveryIPhone([Values(Newport,Fleet,Lax)] string circuit)
        {
            var problems = new List<string>();
            foreach (string mode in new[] { Solo,"Time Trial, Best lap","Multiplayer, 2–4 players" })
            {
                yield return Tap(mode);
                yield return Choose(circuit);
                yield return CheckLayout(problems);
                if (mode == Solo)
                {
                    Ui.StartRace();
                    yield return Frames(3);
                    yield return CheckLayout(problems);
                    yield return Tap("Back to race setup");
                }
                yield return Tap("Home");
            }
            Report(problems);
        }
    }
}
