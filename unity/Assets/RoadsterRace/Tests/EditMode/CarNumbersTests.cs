using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.CompilerServices;
using NUnit.Framework;
using RoadsterRace.Core.Host;
using RoadsterRace.Runtime.Cameras;
using RoadsterRace.Runtime.UI;
using RoadsterRace.Tests.PlayMode;
using UnityEngine;
using UnityEngine.TestTools;

namespace RoadsterRace.Tests.EditMode
{
    /// <summary>U3.3.23: where the numbers of the cars stand. That they show in the app, and when, is in CarNumbersPlayTests.</summary>
    public sealed class CarNumbersTests
    {
        private static readonly Rect Everywhere = new Rect(-2000,-2000,4000,4000);

        /// <summary>Cars side by side that all point the same way, as on the grid; each is 20 points from its middle to its tail.</summary>
        private static CarNumbers Row(Vector2 ahead, float gap, int cars = 4, float text = 1)
        {
            var numbers = new CarNumbers(cars,text);
            for (int i = 0; i < cars; i++)
            {
                var car = new Vector2(200,300)+new Vector2(-ahead.y,ahead.x)*gap*i;
                numbers.Set(i,car,car-ahead*20);
            }
            return numbers;
        }

        private static Vector2 Turned(float degrees) => new Vector2(Mathf.Cos(degrees*Mathf.Deg2Rad),Mathf.Sin(degrees*Mathf.Deg2Rad));

        private static void AssertApart(CarNumbers numbers, string what)
        {
            for (int a = 0; a < numbers.Count; a++)
            {
                Assert.IsTrue(numbers.Shown(a),$"{what}: number {a+1} shows");
                for (int b = a+1; b < numbers.Count; b++) Assert.GreaterOrEqual((numbers[a]-numbers[b]).magnitude,2*numbers.Radius,$"{what}: numbers {a+1} and {b+1}");
            }
        }

        [Test]
        public void NumbersOfARowStandBehindItInItsOrder([Values(0,90,180,270,-45)] float degrees, [Values(4,11,18)] float gap)
        {
            Vector2 ahead = Turned(degrees), across = new Vector2(-ahead.y,ahead.x);
            var numbers = Row(ahead,gap);
            numbers.Place(Everywhere);
            AssertApart(numbers,"row");
            for (int i = 0; i < 4; i++)
            {
                Assert.IsTrue(numbers.Shown(i));
                Assert.Greater(Vector2.Dot(numbers.Tail(i)-numbers[i],ahead),numbers.Radius,"behind the tail, without touching it");
                if (i > 0) Assert.Greater(Vector2.Dot(numbers[i]-numbers[i-1],across),0,"in the order of the cars");
            }
            float middle = Enumerable.Range(0,4).Average(i => Vector2.Dot(numbers[i]-numbers.Tail(i),across));
            Assert.AreEqual(0,middle,.5f,"centred on the row");
        }

        [Test]
        public void ANumberWithRoomStandsStraightBehindItsCar()
        {
            var ahead = Turned(20);
            var numbers = Row(ahead,60);
            numbers.Place(Everywhere);
            AssertApart(numbers,"a wide row");
            for (int i = 0; i < 4; i++) Assert.Less(Mathf.Abs(Vector2.Dot(numbers[i]-numbers.Tail(i),new Vector2(-ahead.y,ahead.x))),.01f);
        }

        [Test]
        public void ADistantCarKeepsItsPlaceWhileTheOthersMakeRoom()
        {
            var numbers = new CarNumbers(4,1);
            for (int i = 0; i < 4; i++) numbers.Set(i,new Vector2(200,i < 3 ? 300+6*i : 460),new Vector2(180,i < 3 ? 300+6*i : 460));
            numbers.Place(Everywhere);
            AssertApart(numbers,"three close cars");
            Assert.AreEqual(460,numbers[3].y,.01f);
        }

        [Test]
        public void CarsInOnePlaceStillGetNumbersApart()
        {
            var numbers = new CarNumbers(3,1);
            for (int i = 0; i < 3; i++) numbers.Set(i,new Vector2(100,100),new Vector2(100,120));
            numbers.Place(Everywhere);
            AssertApart(numbers,"one place");
        }

        /// <summary>After a pause the cars can be anywhere, and point anywhere.</summary>
        [Test]
        public void CarsThatPointEverywhereGetNumbersApart()
        {
            var random = new System.Random(3);
            float Next(float range) => (float)random.NextDouble()*range;
            for (int round = 0; round < 500; round++)
            {
                var numbers = new CarNumbers(4,1);
                for (int i = 0; i < 4; i++)
                {
                    var car = new Vector2(100+Next(round%2 == 0 ? 40 : 200),200+Next(round%2 == 0 ? 40 : 300));
                    numbers.Set(i,car,car-Turned(Next(360))*10);
                }
                numbers.Place(new Rect(16,60,343,600));
                AssertApart(numbers,"round " + round);
            }
        }

        [Test]
        public void ARowAtTheEdgeMovesInside()
        {
            var numbers = new CarNumbers(4,1);
            for (int i = 0; i < 4; i++) numbers.Set(i,new Vector2(20+5*i,300),new Vector2(20+5*i,295));
            var inside = new Rect(0,60,375,500);
            numbers.Place(inside);
            AssertApart(numbers,"edge");
            for (int i = 0; i < 4; i++) Assert.IsTrue(numbers[i].x-numbers.Radius >= -.01f && numbers[i].x+numbers.Radius <= 375.01f,"number " + (i+1) + " at " + numbers[i]);
        }

        [Test]
        public void AHiddenCarNeedsNoRoom()
        {
            var numbers = Row(Turned(0),10,2);
            numbers.Hide(0);
            numbers.Place(Everywhere);
            Assert.IsTrue(!numbers.Shown(0) && numbers.Shown(1));
            Assert.AreEqual(numbers.Tail(1).y,numbers[1].y,.01f,"nothing pushes it aside");
        }

        [Test]
        public void LargeTextMakesTheNumbersLarger()
        {
            Assert.Greater(new CarNumbers(4,1.35f).Radius,new CarNumbers(4,1).Radius);
            var numbers = Row(Turned(90),10,4,1.35f);
            numbers.Place(Everywhere);
            AssertApart(numbers,"large");
        }

        // ---- The countdown steps aside

        [Test]
        public void ABoxInTheWayMovesAsLittleAsPossible()
        {
            var box = new[] { new Rect(100,100,150,48),new Rect(80,158,190,130) };
            var screen = new Rect(0,0,375,667);
            Assert.AreEqual(Vector2.zero,CarNumbers.Aside(box,new[] { new Rect(20,20,30,30) },screen),"nothing in the way");
            // It lies 12 points over the left end of the upper part.
            var move = CarNumbers.Aside(box,new[] { new Rect(84,110,28,28) },screen);
            Assert.IsTrue(move.x == 0 || move.y == 0,"along one side of the screen: " + move);
            Assert.That(move.magnitude,Is.InRange(12,20));
            foreach (var part in box) Assert.IsFalse(new Rect(part.position+move,part.size).Overlaps(new Rect(84,110,28,28)));
            Assert.AreEqual(Vector2.zero,CarNumbers.Aside(box,new[] { new Rect(0,0,375,667) },screen),"no free place: it stays");
        }

        // ---- Real grids

        private static readonly (string Name, float Width, float Height, float Top, float Bottom, float Side, float Low)[] Phones =
        {
            ("SE",375,667,20,0,0,0), ("12 mini",375,812,50,34,50,21), ("14",390,844,47,34,47,21), ("16 Pro",402,874,62,34,62,21), ("11",414,896,48,34,48,21),
            ("16 Pro Max",440,956,62,34,62,21),
        };

        /// <summary>The recorded race of four people on the three circuits of build C, as it stands in the countdown and through its first 2 s.</summary>
        [Test]
        public void EveryGridOfFourGetsReadableNumbers([Values("coastal-launch","san-diego-fleet","lax")] string circuit)
        {
            var lens = new GameObject("Camera").AddComponent<Camera>();
            try
            {
                using var stream = new GZipStream(new MemoryStream(Resources.Load<TextAsset>("Corpus/" + circuit).bytes),CompressionMode.Decompress);
                var script = RaceScript.Read(stream);
                var race = script.Races.First(r => r.Cars == 4 && r.Lines.Count == 4);
                var camera = new CourseCamera(lens,script.Track,script.Queries);
                var problems = new List<string>();
                foreach (var phone in Phones)
                    foreach (bool side in new[] { false,true })
                        foreach (float text in new[] { 1,UiFrame.LargestText })
                        {
                            var size = side ? new Vector2(phone.Height,phone.Width) : new Vector2(phone.Width,phone.Height);
                            var safe = side ? new Rect(phone.Side,phone.Low,size.x-2*phone.Side,size.y-phone.Low) : new Rect(0,phone.Bottom,size.x,size.y-phone.Bottom-phone.Top);
                            var frame = new UiFrame(size,safe,1,text);
                            camera.SetScreen(size,safe,1);
                            camera.EndRace(true);
                            var session = new RaceSession(new RacePlan(script.Track,script.Queries,RaceHost.Plan(script,race),4,race.Laps,race.GridRotation));
                            var numbers = new CarNumbers(4,text);
                            var inside = RacePage.Between(frame,4);
                            var cars = new Vector3[4];
                            for (int step = 0; step <= 120; step++)
                            {
                                if (step == 1) while (session.Phase == RacePhase.Countdown) session.Advance(1/60.0);
                                if (step > 0) session.Advance(1/60.0);
                                for (int i = 0; i < 4; i++) cars[i] = new Vector3(session.Pose(i).X,session.Pose(i).Y,session.Pose(i).Z);
                                if (step > 0) camera.Share(cars,4,1/60f);
                                for (int i = 0; i < 4; i++)
                                {
                                    var pose = session.Pose(i);
                                    float half = (float)script.Track.CarLength/2;
                                    numbers.Set(i,CarNumbers.On(camera,cars[i]),CarNumbers.On(camera,cars[i]-new Vector3(Mathf.Sin(pose.Heading),0,Mathf.Cos(pose.Heading))*half));
                                }
                                numbers.Place(inside);
                                string where = $"{phone.Name}{(side ? " on its side" : "")}, text {text}, step {step}: ";
                                for (int a = 0; a < 4; a++)
                                {
                                    var at = numbers[a];
                                    float r = numbers.Radius-.1f;
                                    if (at.x-r < inside.xMin || at.x+r > inside.xMax || at.y-r < inside.yMin || at.y+r > inside.yMax) problems.Add(where + "number " + (a+1) + " is under a pad or outside at " + at);
                                    for (int b = a+1; b < 4; b++) if ((at-numbers[b]).magnitude < 2*r) problems.Add(where + "numbers " + (a+1) + " and " + (b+1) + " touch");
                                }
                            }
                        }
                Assert.IsEmpty(problems,problems.Count + " problems\n" + string.Join("\n",problems.Take(20)));
            }
            finally { UnityEngine.Object.DestroyImmediate(lens.gameObject); }
        }

        // ---- Memory

        private static byte[] s_kept;

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void Planted() => s_kept = new byte[48];

        [UnityTest]
        public IEnumerator PlacingNumbersAllocatesNothing()
        {
            var numbers = Row(Turned(30),8);
            var meter = new AllocationMeter();
            yield return meter.Open();
            Action place = () =>
            {
                for (int i = 0; i < 4; i++) numbers.Set(i,new Vector2(20+5*i,300),new Vector2(20+5*i,295));
                numbers.Hide(2);
                numbers.Place(new Rect(0,60,375,500));
            }, plant = Planted;
            for (int i = 0; i < 20; i++) meter.Run(place);
            int planted = meter.Run(plant);
            yield return meter.Read();
            meter.Close();
            meter.AssertNothingBut(planted,nameof(Planted),"placing the numbers");
        }
    }
}
