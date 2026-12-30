using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RoadsterRace.Core.Host;
using RoadsterRace.Core.Route;
using RoadsterRace.Game.Flow;
using RoadsterRace.Game.Session;
using RoadsterRace.Game.Tutorial;
using RoadsterRace.Runtime.UI;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace RoadsterRace.Tests.PlayMode
{
    /// <summary>
    /// U3.3.23: the numbers over the cars in the app, on Newport Island. How they make room for each other is in CarNumbersTests; that they
    /// leave no garbage in a race is in <see cref="RaceFrameAllocationPlayTests"/>, which reads every frame of a race of four people.
    /// </summary>
    public sealed class CarNumbersPlayTests : UiPlay
    {
        private CarNumbers Numbers => (Ui.Page as RacePage)?.Numbers;
        private string Shown => Numbers == null ? "" : string.Concat(Enumerable.Range(0,Numbers.Count).Select(i => Numbers.Shown(i) ? (char)('1'+i) : '-'));
        private RaceSession Session => App.Race.Session;

        // Four people on Newport Island, with one car that crashes and is put back.
        private static ScriptedRace Recorded => ModePlayTests.Newport.Races.First(r => r.Id == "coastal-launch-4p-1l");

        /// <summary>A race of this many people on recorded lines, or of one person against CPU drivers, up to its countdown.</summary>
        private IEnumerator Countdown(GameMode mode, int people)
        {
            // Nobody can tell these cars apart by their paint.
            foreach (var driver in Ui.Settings.Race.Drivers) driver.Paint = "solar";
            yield return OpenPreview();
            var track = Ui.Circuit.Track;
            var recorded = Recorded.Lines;
            var turns = new DrawingTurns(mode,people);
            for (int i = 0; !turns.Complete; i++)
            {
                var line = App.Race.Compile(track,recorded[i]);
                yield return Until(() => line.IsCompleted,"line " + (i+1));
                turns.Accept(line.Result.Route);
            }
            Time.captureDeltaTime = 1/60f;
            var setup = mode == GameMode.Tutorial ? TutorialRun.Race(track,turns.Lines[0]) : turns.Race(track,Recorded.Laps,mode,Core.Computer.Difficulty.Normal,1);
            // The recording is the second race of a tournament.
            if (people == 4) setup.GridRotation = Recorded.GridRotation;
            Assert.IsTrue(App.Race.Start(setup,mode));
            yield return Until(() => App.Flow.Current == GamePhase.Countdown,"the race is built");
            yield return Frames(3);
        }

        private IEnumerator Start()
        {
            yield return Until(() => App.Flow.Current == GamePhase.Racing,"the race starts");
            yield return null;
        }

        /// <summary>Where the app draws a car, in points from the top left; calculated without the code under test.</summary>
        private Vector2 Car(int car)
        {
            var camera = Camera.main;
            var pose = Session.Pose(car);
            var at = camera.WorldToViewportPoint(new Vector3(pose.X,pose.Y,pose.Z));
            var frame = Ui.Frame();
            return new Vector2(at.x*frame.Width,(1-at.y)*frame.Height);
        }

        private static VisualElement Element(string name) => Object.FindAnyObjectByType<UIDocument>().rootVisualElement.Q(name);

        [UnityTest, Timeout(300000)]
        public IEnumerator SeveralPeopleSeeTheirNumbersUntilTwoSecondsAfterTheStart([Values(2,4)] int people)
        {
            string all = "1234".Substring(0,people);
            yield return Countdown(GameMode.Multiplayer,people);
            int counted = 0, raced = 0;
            for (; App.Flow.Current == GamePhase.Countdown; counted++)
            {
                Assert.AreEqual(all,Shown,"in the countdown");
                Near();
                yield return null;
            }
            Assert.Greater(counted,100);
            var before = Numbers[0];
            for (; Session.Race.Time < 1.99; raced++)
            {
                Assert.AreEqual(all,Shown,"after " + Session.Race.Time + " s");
                Near();
                yield return null;
            }
            Assert.Greater(raced,100);
            Assert.Greater((Numbers[0]-before).magnitude,15,"the numbers go with the cars");
            yield return Until(() => Session.Race.Time >= 2,"two seconds");
            yield return null;
            Assert.AreEqual("----".Substring(0,people),Shown);

            void Near()
            {
                for (int i = 0; i < people; i++)
                {
                    float far = (Numbers.Tail(i)-Car(i)).magnitude;
                    Assert.That(far,Is.InRange(3,25),"number " + (i+1) + " belongs to a point " + far + " from its car");
                    Assert.Less((Numbers[i]-Numbers.Tail(i)).magnitude,60);
                }
            }
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator OnePersonSeesThemInTheCountdownOnly()
        {
            yield return Countdown(GameMode.SoloRace,1);
            Assert.AreEqual("1234",Shown);
            yield return Start();
            Assert.AreEqual("----",Shown);
            yield return Frames(30);
            Assert.IsTrue(App.Race.Pause());
            yield return Frames(3);
            Assert.IsNull(Numbers,"the pause has none");
            Assert.IsTrue(App.Race.Resume());
            yield return Frames(3);
            Assert.AreEqual((GamePhase.Countdown,"1234"),(App.Flow.Current,Shown),"a new countdown shows them again");
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator OneCarNeedsNoNumber([Values(GameMode.TimeTrial,GameMode.Tutorial)] GameMode mode)
        {
            yield return Countdown(mode,1);
            Assert.IsTrue(Ui.Page is RacePage);
            Assert.IsNull(Numbers);
        }

        /// <summary>The first race page of the app is rehearsed behind the menu with four cars, also when the next race has fewer drivers.</summary>
        [UnityTest, Timeout(300000)]
        public IEnumerator TheHiddenRaceBehindTheMenuDrawsFourNumbers([Values(GameMode.TimeTrial,GameMode.Multiplayer)] GameMode mode)
        {
            Ui.GoSetup(mode);
            int rehearsed = 0;
            yield return Until(() =>
            {
                if (Ui.Rehearsing != null) rehearsed++;
                return Ui.Circuit != null;
            },"the circuit is read");
            Assert.Greater(rehearsed,30);
        }

        /// <summary>A car that waits to be put back on the road, or that is home, is not on the screen; its number is not either.</summary>
        [UnityTest, Timeout(300000)]
        public IEnumerator ACarThatIsNotThereHasNoNumber()
        {
            yield return Countdown(GameMode.Multiplayer,4);
            foreach (var press in Recorded.Presses) Session.Press((int)press.Tick,press.Seat,press.Ability == "hop" ? Ability.Hop : Ability.Thrust);
            string Expected() => string.Concat(Session.Race.Cars.Select((c,i) => c.State.Finished || c.State.RecoveryWaiting || c.State.Time < c.State.RecoveringUntil ? '-' : (char)('1'+i)));
            bool recovered = false, finished = false;
            // Without showing it, up to the frame in which a car goes.
            for (int tick = 0; tick < 40000 && App.Flow.Current is GamePhase.Countdown or GamePhase.Racing && !(recovered && finished); tick++)
            {
                App.Race.Update(1/60.0);
                bool home = Session.Race.Cars.Any(c => c.State.Finished), away = !home && Expected().Contains('-');
                if (App.Flow.Current != GamePhase.Racing || !(home && !finished || away && !recovered)) continue;
                (recovered,finished) = (recovered || away,finished || home);
                Assert.IsTrue(App.Race.Pause());
                yield return Frames(3);
                Assert.IsTrue(App.Race.Resume());
                yield return Frames(3);
                Assert.AreEqual(GamePhase.Countdown,App.Flow.Current);
                Assert.AreEqual(Expected(),Shown,home ? "a car is home" : "a car waits");
            }
            Assert.IsTrue(finished,"a car came home before the others");
            Assert.IsTrue(recovered,"a car had to be put back");
        }

        /// <summary>
        /// On every iPhone, both ways round, at normal and largest text: all inside the screen and off the pads, none over another, and the
        /// countdown leaves them free.
        /// </summary>
        [UnityTest, Timeout(600000)]
        public IEnumerator FourPeopleCanReadThemOnEveryIPhone()
        {
            var problems = new List<string>();
            yield return Countdown(GameMode.Multiplayer,4);
            var measured = Ui.Frame;
            foreach (bool racing in new[] { false,true })
            {
                if (racing)
                {
                    Time.captureDeltaTime = 1/60f;
                    yield return Start();
                }
                Time.captureDeltaTime = .0005f;
                foreach (var (screen,frame) in Screens())
                {
                    Ui.Frame = () => frame;
                    yield return Frames(4);
                    // Turning the phone pauses a race.
                    if (Ui.Page.Name == "paused")
                    {
                        Assert.IsTrue(App.Race.Resume());
                        for (int i = 0; racing && i < 100 && App.Flow.Current != GamePhase.Racing; i++) App.Race.Update(.05);
                        yield return Frames(4);
                    }
                    Assert.AreEqual(racing ? GamePhase.Racing : GamePhase.Countdown,App.Flow.Current);
                    string name = screen + (racing ? ", racing: " : ", countdown: ");
                    if (Shown != "1234") { problems.Add(name + "shows " + Shown); continue; }
                    float r = Numbers.Radius;
                    for (int a = 0; a < 4; a++)
                    {
                        var at = Numbers[a];
                        var safe = new Rect(frame.Safe.x/frame.Scale,frame.Height-frame.Safe.yMax/frame.Scale,frame.Safe.width/frame.Scale,frame.Safe.height/frame.Scale);
                        if (at.x-r < safe.xMin-1 || at.x+r > safe.xMax+1 || at.y-r < safe.yMin-1 || at.y+r > safe.yMax+1) problems.Add(name + "number " + (a+1) + " is outside at " + at);
                        for (int b = a+1; b < 4; b++) if ((at-Numbers[b]).magnitude < 2*r-.1f) problems.Add(name + "numbers " + (a+1) + " and " + (b+1) + " touch");
                        foreach (var pad in Ui.Page.Items.Where(i => i.Kind == UiKind.Pad))
                        {
                            var q = pad.Element.worldBound;
                            if ((at-q.center).magnitude < r+q.width/2-.5f) problems.Add(name + "number " + (a+1) + " and " + pad.Label);
                        }
                        if (racing) continue;
                        foreach (string part in new[] { "lights","count","under" })
                        {
                            var q = Element(part).worldBound;
                            Assert.Greater(q.width,40,part);
                            var near = new Vector2(Mathf.Clamp(at.x,q.xMin,q.xMax),Mathf.Clamp(at.y,q.yMin,q.yMax));
                            if ((near-at).magnitude < r) problems.Add(name + "number " + (a+1) + " and the countdown's " + part);
                        }
                    }
                    if (!racing) Box(name,frame,problems);
                }
            }
            Ui.Frame = measured;
            Report(problems);
        }

        /// <summary>
        /// The digits as they are painted: as high as half their disc and in its middle, on a screen of two and of three pixels a point.
        /// UI Toolkit draws text in a shape in pixels and everything else in points.
        /// </summary>
        [UnityTest, Timeout(300000)]
        public IEnumerator TheDigitsFillTheirDiscs([Values("SE, text 1","16 Pro Max, text 1,35")] string phone)
        {
            var (_,frame) = Screens().First(s => s.Name.Replace('.',',') == phone);
            Ui.Frame = () => frame;
            Ui.Calm = true;
            yield return Countdown(GameMode.Multiplayer,4);
            Assert.AreEqual("1234",Shown);
            // Without a card nothing is painted. The export runs the tests like that and stops for a skipped one.
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
            {
                Debug.Log("[U3.3.23] No graphics card: nobody looked at the digits.");
                yield break;
            }
            // The page has faded in.
            yield return Frames(60);
            int width = (int)frame.Screen.x, height = (int)frame.Screen.y;
            var settings = Object.FindAnyObjectByType<UIDocument>().panelSettings;
            var target = new RenderTexture(width,height,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
            settings.targetTexture = target;
            yield return Frames(3);
            var read = new Texture2D(width,height,TextureFormat.RGBA32,false);
            RenderTexture.active = target;
            read.ReadPixels(new Rect(0,0,width,height),0,0);
            RenderTexture.active = null;
            settings.targetTexture = null;
            var problems = new List<string>();
            for (int i = 0; i < 4; i++)
            {
                // Inside the ring only the digit is dark.
                float r = Numbers.Radius-5;
                Vector2 low = new Vector2(99,99), high = -low;
                for (float x = -r; x <= r; x += .25f)
                    for (float y = -r; y <= r; y += .25f)
                    {
                        if (x*x+y*y > r*r || read.GetPixel((int)((Numbers[i].x+x)*frame.Scale),height-1-(int)((Numbers[i].y+y)*frame.Scale)).grayscale > .35f) continue;
                        (low,high) = (Vector2.Min(low,new Vector2(x,y)),Vector2.Max(high,new Vector2(x,y)));
                    }
                Vector2 middle = (low+high)/2, size = high-low;
                if (size.y < .8f*Numbers.Radius || size.y > 1.1f*Numbers.Radius || Mathf.Abs(middle.x) > 1.5f || Mathf.Abs(middle.y) > 1) problems.Add($"digit {i+1}: {size} points around {middle}, in a disc of radius {Numbers.Radius}");
            }
            Object.Destroy(read);
            Object.Destroy(target);
            Report(problems);
        }

        /// <summary>
        /// After a pause the camera glides back from the cars to the whole course. The countdown steps aside for where the numbers will be,
        /// at once and once.
        /// </summary>
        [UnityTest, Timeout(300000)]
        public IEnumerator TheCountdownAfterAPauseLeavesTheNumbersFree()
        {
            var problems = new List<string>();
            var (_,frame) = Screens().First(s => s.Name == "SE, text 1");
            Ui.Frame = () => frame;
            Ui.Calm = false;
            yield return Countdown(GameMode.Multiplayer,4);
            for (int pause = 0; pause < 12; pause++)
            {
                yield return Start();
                yield return Frames(20);
                Assert.IsTrue(App.Race.Pause());
                yield return Frames(3);
                Assert.IsTrue(App.Race.Resume());
                yield return Frames(3);
                var at = Element("count").worldBound;
                yield return Frames(90);
                Assert.AreEqual(GamePhase.Countdown,App.Flow.Current);
                Assert.AreEqual(at,Element("count").worldBound,"it moves only once");
                // Cars that are too far apart for any free place are not its fault.
                var spread = Rect.MinMaxRect(Enumerable.Range(0,4).Min(i => Numbers[i].x),Enumerable.Range(0,4).Min(i => Numbers[i].y),Enumerable.Range(0,4).Max(i => Numbers[i].x),Enumerable.Range(0,4).Max(i => Numbers[i].y));
                if (spread.height > 150) break;
                foreach (string part in new[] { "lights","count","under" })
                    for (int i = 0; i < 4; i++)
                    {
                        var q = Element(part).worldBound;
                        var near = new Vector2(Mathf.Clamp(Numbers[i].x,q.xMin,q.xMax),Mathf.Clamp(Numbers[i].y,q.yMin,q.yMax));
                        if ((near-Numbers[i]).magnitude < Numbers.Radius) problems.Add($"pause {pause}, at {Session.Race.Time:0.00} s: number {i+1} at {Numbers[i]} and {part} at {q}");
                    }
            }
            Report(problems);
        }

        /// <summary>Where the countdown steps aside to, it covers no control and no time.</summary>
        private void Box(string name, UiFrame frame, List<string> problems)
        {
            foreach (string part in new[] { "lights","count","under" })
            {
                var q = Element(part).worldBound;
                if (q.xMin < 0 || q.xMax > frame.Width || q.yMin < 0 || q.yMax > frame.Height) problems.Add(name + part + " leaves the screen " + q);
                foreach (var item in Ui.Page.Items)
                {
                    if (item.Kind == UiKind.Header) continue;
                    var other = item.Element.worldBound;
                    bool pad = item.Kind == UiKind.Pad;
                    var near = new Vector2(Mathf.Clamp(other.center.x,q.xMin,q.xMax),Mathf.Clamp(other.center.y,q.yMin,q.yMax));
                    if (pad ? (near-other.center).magnitude < other.width/2 : q.Overlaps(other)) problems.Add(name + "the countdown's " + part + " covers " + item.Label);
                }
            }
        }
    }
}
