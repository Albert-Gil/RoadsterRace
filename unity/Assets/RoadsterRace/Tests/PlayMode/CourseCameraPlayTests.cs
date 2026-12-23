using System.Collections;
using System.IO;
using System.IO.Compression;
using NUnit.Framework;
using RoadsterRace.Core.Host;
using RoadsterRace.Game.Cameras;
using RoadsterRace.Game.Drawings;
using RoadsterRace.Runtime.App;
using RoadsterRace.Runtime.Cameras;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using Phase = UnityEngine.InputSystem.TouchPhase;

namespace RoadsterRace.Tests.PlayMode
{
    /// <summary>U3.2.1 and U3.2.2 together, through the app's own touch input: a lap drawn on the screen, and a pinch.</summary>
    public sealed class CourseCameraPlayTests
    {
        private static readonly Vector2 Pixels = new Vector2(2868, 1320);
        private static readonly Rect Safe = new Rect(186, 63, 2496, 1257);

        private Touchscreen _device;
        private TouchInput _input;
        private RaceScript _script;
        private CourseCamera _course;
        private TouchInput.Receiver _receive;

        [SetUp]
        public void Open()
        {
            using var stream = new GZipStream(new MemoryStream(Resources.Load<TextAsset>("Corpus/lax").bytes), CompressionMode.Decompress);
            _script = RaceScript.Read(stream);
            _device = InputSystem.AddDevice<Touchscreen>();
            _input = new TouchInput((id, phase, time, position) => _receive(id, phase, time, position));
            _input.Enable();
            _course = new CourseCamera(new GameObject("Course camera").AddComponent<Camera>(), _script.Track, _script.Queries);
            _course.SetScreen(Pixels, Safe, 3);
        }

        [TearDown]
        public void Close()
        {
            _input.Disable();
            InputSystem.RemoveDevice(_device);
            Object.Destroy(GameObject.Find("Course camera"));
        }

        private void Touch(int id, Phase phase, Vector2 position, double time) =>
            InputSystem.QueueStateEvent(_device, new TouchState { touchId = id, phase = phase, position = position }, time);

        private Vector2 On(Core.Track.TrackPoint point)
        {
            var (x, y) = _course.Project(point);
            return new Vector2((float)(x / _course.Area.Width) * Pixels.x, (float)(y / _course.Area.Height) * Pixels.y);
        }

        [UnityTest]
        public IEnumerator AFingerDrawsAnAcceptedLap()
        {
            var queries = new DrawingQueries(_script.Track, _script.Queries);
            var line = queries.ExampleLine();
            var session = new DrawingSession(queries, 1, 0);
            CompileOutcome outcome = null;
            _receive = (id, phase, time, position) =>
            {
                var last = session.Samples.Count > 0 ? session.Samples[session.Samples.Count - 1].Point : (Core.Track.TrackPoint?)null;
                var point = _course.Ground(position, last);
                if (!point.HasValue) return;
                if (phase == Phase.Began) Assert.IsTrue(session.Begin(id, point.Value, time * 1000));
                else if (phase == Phase.Moved && session.Pointer == id) session.Add(point.Value, time * 1000);
                else if (phase == Phase.Ended)
                {
                    var end = session.End(id, point, time * 1000);
                    outcome = session.Accept(end.Request, _script.Compiler.Compile(end.Request.Samples), end.Progress);
                }
            };
            yield return null;
            double start = Time.realtimeSinceStartupAsDouble;
            Touch(1, Phase.Began, On(line[0].Point), start);
            // Several moves reach the app within one frame; each keeps its own time.
            for (int i = 2; i < line.Length; i += 2)
            {
                Touch(1, Phase.Moved, On(line[i].Point), start + line[i].Time / 1000);
                if (i % 40 == 0) yield return null;
            }
            Touch(1, Phase.Ended, On(line[line.Length - 1].Point), start + line[line.Length - 1].Time / 1000);
            yield return null;
            yield return null;
            Assert.IsNotNull(outcome);
            Assert.AreEqual(CompileOutcomeKind.Preview, outcome.Kind, outcome.Message);
            Assert.Greater(session.Samples.Count, line.Length / 3);
            Assert.AreEqual(_script.Track.Length, outcome.Route.Length, 15);
        }

        [UnityTest]
        public IEnumerator TwoFingersZoomWhileRacing()
        {
            _receive = (id, phase, time, position) => _course.Pinch(id, phase, position);
            yield return null;
            var car = new Vector3(0, 0, 0);
            _course.Follow(0, car, 1 / 60f);
            double now = Time.realtimeSinceStartupAsDouble;
            Touch(1, Phase.Began, new Vector2(900, 700), now);
            Touch(2, Phase.Began, new Vector2(1500, 700), now);
            yield return null;
            Touch(2, Phase.Moved, new Vector2(1300, 700), now + .02);
            yield return null;
            Assert.AreEqual(1.5, _course.Zoom.Factor, 1e-6);
            Touch(1, Phase.Ended, new Vector2(900, 700), now + .04);
            Touch(2, Phase.Ended, new Vector2(1300, 700), now + .04);
            yield return null;
            yield return null;
            Assert.IsFalse(_course.Zoom.Pinching);
            Assert.AreEqual(1.5 * RaceCamera.DefaultSpanFor(_script.Track.Length), _course.Zoom.Span, 1e-6);
        }
    }
}
