using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using RoadsterRace.Core.Host;
using RoadsterRace.Game.Flow;
using RoadsterRace.Runtime;
using RoadsterRace.Runtime.Diagnostics;
using RoadsterRace.Runtime.Newport;
using RoadsterRace.Runtime.UI.Spike;
using UnityEngine;
using UnityEngine.Accessibility;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Phase = UnityEngine.InputSystem.TouchPhase;

namespace RoadsterRace.Tests.PlayMode
{
    /// <summary>
    /// U3.1.5: the UI framework test in both frameworks, driven by simulated touches. It is not device evidence: VoiceOver, the
    /// iOS keyboard and real thumbs are checked in iPhone session A. Deleted with the test in U3.2.5.
    /// </summary>
    public sealed class SpikePlayTests
    {
        private static readonly bool[] Frameworks = { true,false };
        private BootstrapInfo _app;
        private Touchscreen _device;
        private InputSettings.BackgroundBehavior _background;
        private InputSettings.EditorInputBehaviorInPlayMode _editor;

        private SpikeHost Spike => _app.Spike;

        [UnitySetUp]
        public IEnumerator Open()
        {
            if (!DiagnosticsRecorder.Instance)
            {
                var host = new GameObject("Diagnostics");
                Object.DontDestroyOnLoad(host);
                host.AddComponent<DiagnosticsRecorder>();
                host.AddComponent<DiagnosticsOverlay>();
            }
            SceneManager.LoadScene(0);
            yield return null;
            yield return null;
            _app = Object.FindAnyObjectByType<BootstrapInfo>();
            _app.SendMessage("OnApplicationFocus",true);
            // Both frameworks ignore touches without focus, which a test process never has. The pads do not need this.
            _background = InputSystem.settings.backgroundBehavior;
            _editor = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            _device = InputSystem.AddDevice<Touchscreen>();
            new GameObject("UI Toolkit events").AddComponent<UnfocusedEvents>();
        }

        [TearDown]
        public void Close()
        {
            Time.captureDeltaTime = 0;
            AssistiveSupport.screenReaderStatusOverride = AssistiveSupport.ScreenReaderStatusOverride.OSDriven;
            if (_device == null) return;
            InputSystem.RemoveDevice(_device);
            InputSystem.settings.backgroundBehavior = _background;
            InputSystem.settings.editorInputBehaviorInPlayMode = _editor;
        }

        /// <summary>
        /// UI Toolkit skips its events while the application has no focus, and no setting changes that (DefaultEventSystem in Unity's
        /// reference source). This runs the skipped pass. An iPhone app on the screen always has focus.
        /// </summary>
        private sealed class UnfocusedEvents : MonoBehaviour
        {
            private const System.Reflection.BindingFlags Any = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Instance
                | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
            private object _events, _always;
            private System.Reflection.MethodInfo _update;

            private void Awake()
            {
                var runtime = typeof(UnityEngine.UIElements.VisualElement).Assembly.GetType("UnityEngine.UIElements.UIElementsRuntimeUtility",true);
                _events = runtime.GetProperty("defaultEventSystem",Any).GetValue(null);
                _update = _events.GetType().GetMethod("Update",Any);
                _always = System.Enum.Parse(_update.GetParameters()[0].ParameterType,"Always");
            }

            private void Update()
            {
                if (!Application.isFocused) _update.Invoke(_events,new[] { _always });
            }
        }

        private void Touch(int id,Phase phase,Vector2 position) =>
            InputSystem.QueueStateEvent(_device,new TouchState { touchId = id,phase = phase,position = position });

        private IEnumerator Tap(Vector2 at)
        {
            Touch(9,Phase.Began,at);
            yield return null;
            Touch(9,Phase.Ended,at);
            yield return null;
            yield return null;
        }

        private SpikeItem Item(string label) => Spike.Page.Items.First(i => i.Label == label || i.Text == label);

        private IEnumerator Tap(string label)
        {
            var item = Item(label);
            item.Reveal?.Invoke();
            yield return null;
            yield return null;
            yield return Tap(item.Frame().center);
        }

        // The way the owner opens it: Stats, then the framework's button.
        private IEnumerator OpenSpike(bool toolkit)
        {
            yield return Tap(_app.Layout[Control.Stats].center);
            yield return Tap(_app.Layout[toolkit ? Control.Toolkit : Control.Canvas].center);
            Assert.AreEqual(toolkit ? "UI Toolkit" : "uGUI",Spike.Screen?.Name);
            Assert.AreEqual(GamePhase.Setup,_app.Flow.Current);
            yield return Until(() => Item("START RACE").IsEnabled,"the recorded line is read");
        }

        private static IEnumerator Until(System.Func<bool> done,string what,float seconds = 60)
        {
            for (float end = Time.realtimeSinceStartup+seconds; !done() && Time.realtimeSinceStartup < end;) yield return null;
            Assert.IsTrue(done(),what);
        }

        private string Export()
        {
            var export = DiagnosticsRecorder.Instance.Export(false);
            File.Delete(export.Path);
            return export.Json;
        }

        [UnityTest]
        public IEnumerator AListScrollsUnderAFingerAndATapChooses([ValueSource(nameof(Frameworks))] bool toolkit)
        {
            yield return OpenSpike(toolkit);
            float points = _app.Layout.Scale;
            // The drag starts on a button; it must move the list and choose nothing.
            Vector2 from = Item("Hard rivals").Frame().center;
            if (from.y < Item("START RACE").Frame().yMax+20*points) from = Item("Santa Monica circuit, 661 metres").Frame().center;
            Touch(3,Phase.Began,from);
            yield return null;
            for (int i = 1; i <= 12; i++)
            {
                Touch(3,Phase.Moved,from+new Vector2(0,i*12*points));
                yield return null;
            }
            float dragged = Spike.Screen.Scroll;
            Touch(3,Phase.Ended,from+new Vector2(0,144*points));
            yield return null;
            Assert.Greater(dragged,60,"the list follows the finger");
            Assert.IsTrue(Item("Normal rivals").IsSelected && !Item("Hard rivals").IsSelected,"a drag chooses nothing");
            // A list that still glides would take the next touch as a stop.
            for (float last = -1; last != Spike.Screen.Scroll;) { last = Spike.Screen.Scroll; for (int i = 0; i < 10; i++) yield return null; }

            yield return Tap("Hard rivals");
            Assert.IsTrue(Item("Hard rivals").IsSelected && !Item("Normal rivals").IsSelected);
            yield return Tap("3 laps");
            yield return Tap("Crimson paint");
            Assert.IsTrue(Item("3 laps").IsSelected && Item("Crimson paint").IsSelected);
            StringAssert.Contains("3 laps · Hard",Spike.Page.Footer[0].Value());
            yield return Tap("CLOSE");
            Assert.AreEqual(GamePhase.Diagnostics,_app.Flow.Current);
            Assert.IsNull(Spike.Screen);
            yield return null;
            Assert.IsNull(Object.FindAnyObjectByType<UnityEngine.EventSystems.EventSystem>(),"nothing of the framework stays");
            Assert.IsNull(Object.FindAnyObjectByType<UnityEngine.UIElements.UIDocument>());
            StringAssert.Contains(toolkit ? "setup-list-ui-toolkit" : "setup-list-ugui",Export());
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator ARealRaceWithTwoThumbsEndsNormally([ValueSource(nameof(Frameworks))] bool toolkit)
        {
            yield return OpenSpike(toolkit);
            // Earlier tests in the same process leave their own runs in the record.
            var runs = DiagnosticsRecorder.Instance.Session.Record.Runs;
            int before = runs.Count;
            yield return Tap("START RACE");
            Assert.IsFalse(Item("START RACE").IsEnabled,"one race at a time");
            yield return Until(() => _app.Flow.Current == GamePhase.Countdown,"the race is built");
            Time.captureDeltaTime = 1/60f;
            yield return Until(() => _app.Flow.Current == GamePhase.Racing,"the race starts");
            for (int i = 0; i < 90; i++) yield return null;
            var state = _app.Race.Session.Race.Cars[0].State;
            Vector2 thrust = Item("Thrust").Frame().center, hop = Item("Hop").Frame().center;
            Assert.Less((thrust-_app.Layout[Control.Thrust].center).magnitude,1,"drawn where it is touched");
            Assert.Less((hop-_app.Layout[Control.Hop].center).magnitude,1,"drawn where it is touched");
            Touch(1,Phase.Began,thrust);
            yield return null;
            Touch(2,Phase.Began,hop);
            yield return null;
            Assert.IsTrue(_app.Race.Pads.Held(Ability.Thrust) && _app.Race.Pads.Held(Ability.Hop));
            Touch(1,Phase.Ended,thrust);
            yield return null;
            yield return null;
            Assert.IsFalse(_app.Race.Pads.Held(Ability.Thrust));
            Assert.IsTrue(_app.Race.Pads.Held(Ability.Hop),"the other thumb keeps its pad");
            Touch(2,Phase.Ended,hop);
            yield return null;
            Assert.AreEqual(1,state.ThrustCount);
            Assert.AreEqual(1,state.HopCount,"each touch once");
            StringAssert.EndsWith("s",Item("Thrust").Value());

            _app.SendMessage("OnApplicationPause",true);
            _app.SendMessage("OnApplicationPause",false);
            yield return null;
            yield return null;
            Assert.AreEqual("Paused",Spike.Page.Title.Text);
            yield return Tap("RESUME");
            Assert.AreEqual(GamePhase.Countdown,_app.Flow.Current);
            yield return Until(() => _app.Flow.Current == GamePhase.Results,"the race ends",200);
            yield return null;
            yield return null;
            StringAssert.IsMatch("^Place [1-4] of 4$",Spike.Page.Title.Text);
            string said = string.Join("\n",Spike.Page.Items.Select(i => i.Text));
            StringAssert.Contains("Used: Thrust 1, Hop 1",said);
            StringAssert.Contains("both held at once: yes",said);
            StringAssert.Contains(SpikeText.Time(state.FinishTime.Value),said);

            yield return Tap("RACE AGAIN");
            yield return Until(() => _app.Flow.Current == GamePhase.Racing,"the same race again");
            yield return null;
            // The menu works while a thumb stays on a pad.
            Touch(1,Phase.Began,thrust);
            yield return null;
            Assert.IsTrue(_app.Race.Pads.Held(Ability.Thrust));
            yield return Tap("Pause");
            Assert.AreEqual(GamePhase.Paused,_app.Flow.Current);
            Touch(1,Phase.Ended,thrust);
            yield return null;
            yield return Tap("RACE SETUP");
            Assert.AreEqual("Race setup",Spike.Page.Title.Text);
            string[] modes = runs.Skip(before).Select(r => r.Context.Mode).ToArray();
            CollectionAssert.Contains(modes,toolkit ? "played-race-ui-toolkit-4" : "played-race-ugui-4");
            Assert.IsFalse(modes.Any(m => m.StartsWith("live-simulation")),string.Join(" ",modes));
        }

        /// <summary>
        /// Q216 A: racing frames create no garbage. The race moves on before each measured call, so that the clock really changes. In the
        /// Editor only, TextMesh Pro copies a changed text into a string (TMP_Text.SetCharArray), which takes two allocations.
        /// Whole frames were compared with Unity's profiler; see ADR-0013.
        /// </summary>
        [UnityTest]
        public IEnumerator TheRacePageCreatesNoGarbage([ValueSource(nameof(Frameworks))] bool toolkit)
        {
            yield return OpenSpike(toolkit);
            yield return Tap("START RACE");
            yield return Until(() => _app.Flow.Current == GamePhase.Countdown,"the race is built");
            Time.captureDeltaTime = 1/60f;
            yield return Until(() => _app.Flow.Current == GamePhase.Racing,"the race starts");
            for (int i = 0; i < 60; i++) yield return null;
            Touch(1,Phase.Began,Item("Thrust").Frame().center);
            Touch(2,Phase.Began,Item("Hop").Frame().center);
            yield return null;
            Touch(1,Phase.Ended,Item("Thrust").Frame().center);
            Touch(2,Phase.Ended,Item("Hop").Frame().center);
            for (int i = 0; i < 20; i++) yield return null;
            var recorder = UnityEngine.Profiling.Recorder.Get("GC.Alloc");
            recorder.FilterToCurrentThread();
            object kept = null;
            int Allocations(System.Action action)
            {
                recorder.enabled = false; recorder.enabled = true;
                action();
                recorder.enabled = false;
                return recorder.sampleBlockCount;
            }
            var counts = new List<int>();
            System.Action update = Spike.Update;
            for (int i = 0; i < 120; i++)
            {
                yield return null;
                _app.Race.Update(1/60f);
                counts.Add(Allocations(update));
            }
            int control = Allocations(() => { for (int i = 0; i < 5; i++) kept = new byte[100]; });
            recorder.CollectFromAllThreads();
            Assert.AreEqual(5,control,"the measurement sees deliberate garbage " + kept);
            Assert.LessOrEqual(counts.Max(),toolkit ? 0 : 2,string.Join(" ",counts));
        }

        /// <summary>Screens from UIKit in points: size, then the safe area's insets upright (top, bottom) and on its side (left and right, bottom).</summary>
        private static readonly (string Name,int Width,int Height,int Scale,int Top,int Bottom,int Side,int Low)[] Phones =
        {
            ("SE",375,667,2,20,0,0,0), ("12 mini",375,812,3,50,34,50,21), ("14",390,844,3,47,34,47,21), ("16 Pro",402,874,3,62,34,62,21),
            ("11",414,896,2,48,34,48,21), ("16 Pro Max",440,956,3,62,34,62,21),
        };

        [UnityTest]
        public IEnumerator EveryControlFitsOnEveryIPhone([ValueSource(nameof(Frameworks))] bool toolkit)
        {
            yield return OpenSpike(toolkit);
            var problems = new List<string>();
            SpikeFrame frame = default;
            var measured = Spike.Frame;
            Spike.Frame = () => frame.Scale > 0 ? frame : measured();
            IEnumerator Check(string page)
            {
                foreach (var phone in Phones)
                    foreach (bool side in new[] { false,true })
                        foreach (float text in new[] { 1,1.35f,2 })
                        {
                            var size = (side ? new Vector2(phone.Height,phone.Width) : new Vector2(phone.Width,phone.Height))*phone.Scale;
                            float s = phone.Scale;
                            var safe = side ? new Rect(phone.Side*s,phone.Low*s,size.x-2*phone.Side*s,size.y-phone.Low*s)
                                : new Rect(0,phone.Bottom*s,size.x,size.y-(phone.Bottom+phone.Top)*s);
                            var layout = new Controls(safe,size,s,_app.Course.camera);
                            frame = new SpikeFrame(size,safe,s,text,layout[Control.Thrust],layout[Control.Hop]);
                            yield return null;
                            yield return null;
                            yield return null;
                            string name = $"{page}, {phone.Name}{(side ? " on its side" : "")}, text {text}: ";
                            var items = Spike.Page.Items.ToArray();
                            var controls = items.Where(i => i.IsButton || i.Kind == SpikeKind.Field).ToArray();
                            foreach (var item in items)
                            {
                                var r = item.Frame();
                                bool scrolls = item.Reveal != null;
                                if (r.width <= 0 || r.height <= 0) problems.Add(name + item.Label + " has no size");
                                if (r.xMin < safe.xMin-1 || r.xMax > safe.xMax+1) problems.Add(name + item.Label + " leaves the safe area sideways " + r);
                                if (!scrolls && (r.yMin < safe.yMin-1 || r.yMax > safe.yMax+1)) problems.Add(name + item.Label + " leaves the safe area " + r);
                                if (controls.Contains(item) && Mathf.Min(r.width,r.height) < 44*s-.5f) problems.Add(name + item.Label + " is under 44 points " + r.size/s);
                            }
                            foreach (bool scrolls in new[] { true,false })
                            {
                                var same = controls.Where(i => (i.Reveal != null) == scrolls).ToArray();
                                for (int a = 0; a < same.Length; a++)
                                    for (int b = a+1; b < same.Length; b++)
                                        if (same[a].Frame().Overlaps(same[b].Frame())) problems.Add(name + same[a].Label + " overlaps " + same[b].Label);
                            }
                            // The last control of a list can be brought into view above the footer.
                            var last = controls.LastOrDefault(i => i.Reveal != null);
                            if (last == null) continue;
                            last.Reveal();
                            yield return null;
                            yield return null;
                            var at = last.Frame();
                            float floor = page == "setup" ? Spike.Page.Footer[1].Frame().yMax : safe.yMin;
                            if (at.yMin < floor-1 || at.yMax > safe.yMax+1) problems.Add(name + last.Label + " cannot be scrolled into view " + at);
                        }
                frame = default;
                yield return null;
                yield return null;
                yield return null;
            }
            yield return Check("setup");
            yield return Tap("START RACE");
            yield return Until(() => _app.Flow.Current == GamePhase.Countdown,"the race is built");
            // The countdown must outlast the check, and a pause has a page of its own.
            Time.captureDeltaTime = 1/6000f;
            yield return Check("race");
            Assert.IsTrue(_app.Race.Pause());
            yield return null;
            yield return Check("paused");
            Assert.IsEmpty(problems,problems.Count + " problems\n" + string.Join("\n",problems.Take(40)));
        }

        [UnityTest]
        public IEnumerator AScreenReaderFindsAndUsesEveryItem([ValueSource(nameof(Frameworks))] bool toolkit)
        {
            yield return OpenSpike(toolkit);
            Assert.IsNull(AssistiveSupport.activeHierarchy);
            AssistiveSupport.screenReaderStatusOverride = AssistiveSupport.ScreenReaderStatusOverride.ForceEnabled;
            yield return null;
            yield return null;
            AccessibilityNode Node(string label) => Spike.Reader.Hierarchy.rootNodes.First(n => n.label == label);
            void CheckPage()
            {
                Assert.AreSame(Spike.Reader.Hierarchy,AssistiveSupport.activeHierarchy);
                var nodes = Spike.Reader.Hierarchy.rootNodes;
                var items = Spike.Page.Items.ToArray();
                Assert.AreEqual(items.Length,nodes.Count);
                for (int i = 0; i < items.Length; i++)
                {
                    Assert.IsNotEmpty(nodes[i].label);
                    var r = items[i].Frame();
                    var said = nodes[i].frame;
                    Assert.AreEqual(Screen.height-r.yMax,said.y,1,nodes[i].label);
                    Assert.AreEqual(r.x,said.x,1,nodes[i].label);
                    Assert.AreEqual(!items[i].IsEnabled,(nodes[i].state & AccessibilityState.Disabled) != 0,nodes[i].label);
                    Assert.AreEqual(items[i].IsSelected,(nodes[i].state & AccessibilityState.Selected) != 0,nodes[i].label);
                    Assert.AreEqual(items[i].Kind == SpikeKind.Pad,nodes[i].allowsDirectInteraction,nodes[i].label);
                }
            }
            CheckPage();
            Assert.AreEqual(AccessibilityRole.Header,Node("02 / GRID").role);
            Assert.AreEqual("Driver 1",Node("Driver name").value);
            Assert.IsFalse(SpikeReader.Invoke(Item("LAX circuit, 1313 metres")),"a disabled card does nothing");
            Assert.IsTrue(SpikeReader.Invoke(Item("Driver name")),"a double tap opens the name field");
            Assert.IsTrue(SpikeReader.Invoke(Item("Hard rivals")));
            Assert.IsTrue((Node("Hard rivals").state & AccessibilityState.Selected) != 0,"the choice is spoken");
            Assert.IsTrue(SpikeReader.Invoke(Item("START RACE")));
            yield return Until(() => _app.Flow.Current == GamePhase.Countdown,"the race is built");
            Time.captureDeltaTime = 1/60f;
            yield return Until(() => _app.Flow.Current == GamePhase.Racing,"the race starts");
            yield return null;
            yield return null;
            CheckPage();
            var state = _app.Race.Session.Race.Cars[0].State;
            // A thumb on the pad that is also reported as an activation counts once.
            Touch(1,Phase.Began,Item("Thrust").Frame().center);
            yield return null;
            Touch(1,Phase.Ended,Item("Thrust").Frame().center);
            yield return null;
            SpikeReader.Invoke(Item("Thrust"));
            SpikeReader.Invoke(Item("Hop"));
            for (int i = 0; i < 4; i++) yield return null;
            Assert.AreEqual(1,state.ThrustCount);
            Assert.AreEqual(1,state.HopCount,"activated without a touch");
            _app.Race.Pause();
            yield return null;
            yield return null;
            Assert.IsTrue(SpikeReader.Invoke(Item("RACE SETUP")));
            yield return null;
            Assert.IsTrue(SpikeReader.Invoke(Item("CLOSE")));
            yield return null;
            Assert.IsNull(AssistiveSupport.activeHierarchy);
        }

        /// <summary>The recorded line can be read before the first frame of the new page ends; START RACE must not stay grey.</summary>
        [UnityTest]
        public IEnumerator ALineReadDuringTheFirstFrameStillEnablesStart([ValueSource(nameof(Frameworks))] bool toolkit)
        {
            Spike.Open(toolkit);
            for (float end = Time.realtimeSinceStartup+20; !Item("START RACE").IsEnabled && Time.realtimeSinceStartup < end;) System.Threading.Thread.Sleep(5);
            Assert.IsTrue(Item("START RACE").IsEnabled);
            yield return null;
            yield return null;
            if (toolkit)
            {
                var buttons = UnityEngine.UIElements.UQueryExtensions.Query<UnityEngine.UIElements.VisualElement>(Object.FindAnyObjectByType<UnityEngine.UIElements.UIDocument>().rootVisualElement).ToList();
                var start = buttons.Last(e => UnityEngine.UIElements.UQueryExtensions.Q<UnityEngine.UIElements.Label>(e)?.text == "START RACE" && e.ClassListContains("primary"));
                Assert.IsTrue(start.enabledSelf);
            }
            else
            {
                var start = Object.FindObjectsByType<UnityEngine.UI.Button>(FindObjectsSortMode.None).First(b => b.GetComponentInChildren<TMPro.TMP_Text>()?.text == "START RACE");
                Assert.IsTrue(start.interactable);
            }
        }

        [UnityTest]
        public IEnumerator TextGoesIntoTheNameField([ValueSource(nameof(Frameworks))] bool toolkit)
        {
            yield return OpenSpike(toolkit);
            var keyboard = InputSystem.AddDevice<Keyboard>();
            try
            {
                yield return Tap("Driver name");
                yield return null;
                if (toolkit)
                {
                    var field = UnityEngine.UIElements.UQueryExtensions.Q<UnityEngine.UIElements.TextField>(Object.FindAnyObjectByType<UnityEngine.UIElements.UIDocument>().rootVisualElement);
                    Assert.IsNotNull(field.focusController.focusedElement,"the tap gives it the keyboard");
                    field.value = "José";
                }
                else
                {
                    var field = Object.FindAnyObjectByType<TMPro.TMP_InputField>();
                    Assert.IsTrue(field.isFocused,"the tap gives it the keyboard");
                    field.text = "José";
                    Assert.IsTrue(field.fontAsset.HasCharacters("José Łukasz Zoë Çağla Ñ ß",out List<char> missing),"uGUI's font lacks " + string.Join(" ",missing ?? new List<char>()));
                }
                yield return null;
                Assert.AreEqual("José",Item("Driver name").Value());
            }
            finally { InputSystem.RemoveDevice(keyboard); }
        }
    }
}
