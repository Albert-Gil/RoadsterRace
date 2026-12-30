using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using RoadsterRace.Core.Host;
using RoadsterRace.Core.Route;
using RoadsterRace.Game.Flow;
using RoadsterRace.Game.Session;
using RoadsterRace.Runtime;
using RoadsterRace.Runtime.Diagnostics;
using RoadsterRace.Runtime.UI;
using UnityEngine;
using UnityEngine.Accessibility;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;
using Phase = UnityEngine.InputSystem.TouchPhase;

namespace RoadsterRace.Tests.PlayMode
{
    /// <summary>
    /// Opens the app and drives its screens with simulated touches (U3.2.5, U3.2.6). It is not device evidence: VoiceOver, iOS's
    /// keyboard and real thumbs are checked on an iPhone.
    /// </summary>
    public abstract class UiPlay
    {
        protected BootstrapInfo App;
        private string _checked;
        private bool _raced;
        private Touchscreen _device;
        private InputSettings.BackgroundBehavior _background;
        private InputSettings.EditorInputBehaviorInPlayMode _editor;

        protected UiHost Ui => App.Ui;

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
            App = Object.FindAnyObjectByType<BootstrapInfo>();
            App.SendMessage("OnApplicationFocus",true);
            // UI Toolkit ignores touches without focus, which a test process never has. The pads do not need this.
            _background = InputSystem.settings.backgroundBehavior;
            _editor = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            _device = InputSystem.AddDevice<Touchscreen>();
            new GameObject("UI Toolkit events").AddComponent<UnfocusedEvents>();
            Ui.Calm = true;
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
            private object _events;
            private object[] _always;
            private System.Reflection.MethodInfo _update;

            private void Awake()
            {
                var runtime = typeof(VisualElement).Assembly.GetType("UnityEngine.UIElements.UIElementsRuntimeUtility",true);
                _events = runtime.GetProperty("defaultEventSystem",Any).GetValue(null);
                _update = _events.GetType().GetMethod("Update",Any);
                _always = new[] { Enum.Parse(_update.GetParameters()[0].ParameterType,"Always") };
            }

            private void Update()
            {
                if (!Application.isFocused) _update.Invoke(_events,_always);
            }
        }

        // ---- Touches

        protected void Touch(int id, Phase phase, Vector2 position) =>
            InputSystem.QueueStateEvent(_device,new TouchState { touchId = id,phase = phase,position = position });

        protected IEnumerator Tap(Vector2 at)
        {
            Touch(9,Phase.Began,at);
            yield return null;
            Touch(9,Phase.Ended,at);
            yield return null;
            yield return null;
        }

        protected UiItem Item(string label) => Ui.Page.Items.FirstOrDefault(i => i.Label == label)
            ?? throw new AssertionException("No \"" + label + "\" on " + Ui.Page.Name + ": " + string.Join(" | ",Ui.Page.Items.Select(i => i.Label)));

        protected IEnumerator Tap(string label)
        {
            if (Ui.Page is ResultsPage results) yield return Until(() => !results.Deaf,"the results accept touches",5);
            var item = Item(label);
            if (item.List != null) item.List.ScrollTo(item.Element);
            yield return null;
            yield return null;
            yield return Tap(item.Frame.center);
            yield return null;
        }

        protected static IEnumerator Until(Func<bool> done, string what, float seconds = 60)
        {
            for (float end = Time.realtimeSinceStartup+seconds; !done() && Time.realtimeSinceStartup < end;) yield return null;
            Assert.IsTrue(done(),what);
        }

        protected static IEnumerator Frames(int count)
        {
            for (int i = 0; i < count; i++) yield return null;
        }

        protected IEnumerator Go(params GamePhase[] phases)
        {
            foreach (var phase in phases) Assert.IsTrue(App.Flow.Go(phase),phase.ToString());
            yield return Frames(3);
        }

        // ---- On the way to a race

        protected IEnumerator OpenDrawing()
        {
            yield return Go(GamePhase.Setup);
            yield return Until(() => Ui.Circuit != null,"the circuit is read");
            Ui.StartRace();
            Ui.BeginDrawing();
            yield return Frames(3);
            Assert.AreEqual("drawing",Ui.Page.Name);
        }

        protected Vector2 On(DrawSample sample)
        {
            var (x,y) = Ui.Circuit.Camera.Project(sample.Point);
            return new Vector2((float)x,(float)y)*Ui.Frame().Scale;
        }

        /// <summary>One finger along the example line, up to this share of the lap; also from the end of the stroke before.</summary>
        protected IEnumerator Draw(int id, float share, bool lift = true, float from = 0)
        {
            var line = Ui.Circuit.Drawing.ExampleLine();
            int first = Mathf.RoundToInt((line.Length-1)*from), last = Mathf.RoundToInt((line.Length-1)*share), step = Mathf.Max(1,line.Length/90);
            Touch(id,Phase.Began,On(line[first]));
            yield return null;
            for (int i = first+step; i < last; i += step)
            {
                Touch(id,Phase.Moved,On(line[i]));
                yield return null;
            }
            Touch(id,Phase.Moved,On(line[last]));
            yield return null;
            if (lift) Touch(id,Phase.Ended,On(line[last]));
            yield return null;
        }

        protected IEnumerator OpenPreview()
        {
            yield return OpenDrawing();
            yield return Draw(1,1);
            yield return Until(() => App.Flow.Current == GamePhase.Preview,"the line is accepted: " + Ui.Drawing.Message);
            yield return Frames(3);
        }

        protected IEnumerator OpenRace()
        {
            yield return OpenPreview();
            Ui.RaceThisLine();
            yield return Racing();
        }

        protected IEnumerator Racing()
        {
            yield return Until(() => App.Flow.Current == GamePhase.Countdown,"the race is built");
            Time.captureDeltaTime = 1/60f;
            yield return Until(() => App.Flow.Current == GamePhase.Racing,"the race starts");
            yield return Frames(3);
        }

        /// <summary>The race page has given every person two pads, and none lies on another.</summary>
        protected void PlacePads()
        {
            var pads = Enumerable.Range(0,App.Race.Session.Plan.Humans).SelectMany(s => new[] { App.Race.PadsOf(s)[Ability.Thrust],App.Race.PadsOf(s)[Ability.Hop] }).ToArray();
            for (int a = 0; a < pads.Length; a++)
                for (int b = a+1; b < pads.Length; b++) Assert.IsFalse(pads[a].width < 1 || pads[a].Overlaps(pads[b]),$"pads {pads[a]} and {pads[b]}");
        }

        // ---- Layout

        /// <summary>Screens from UIKit in points: size, then the safe area's insets upright (top, bottom) and on its side (left and right, bottom).</summary>
        private static readonly (string Name, int Width, int Height, int Scale, int Top, int Bottom, int Side, int Low)[] Phones =
        {
            ("SE",375,667,2,20,0,0,0), ("12 mini",375,812,3,50,34,50,21), ("14",390,844,3,47,34,47,21), ("16 Pro",402,874,3,62,34,62,21),
            ("11",414,896,2,48,34,48,21), ("16 Pro Max",440,956,3,62,34,62,21),
        };

        protected static IEnumerable<(string Name, UiFrame Frame)> Screens()
        {
            foreach (var phone in Phones)
                foreach (bool side in new[] { false,true })
                    foreach (float text in new[] { 1,1.35f })
                    {
                        float s = phone.Scale;
                        var size = (side ? new Vector2(phone.Height,phone.Width) : new Vector2(phone.Width,phone.Height))*s;
                        var safe = side ? new Rect(phone.Side*s,phone.Low*s,size.x-2*phone.Side*s,size.y-phone.Low*s)
                            : new Rect(0,phone.Bottom*s,size.x,size.y-(phone.Bottom+phone.Top)*s);
                        yield return ($"{phone.Name}{(side ? " on its side" : "")}, text {text}",new UiFrame(size,safe,s,text));
                    }
            // No iPhone of today has these: one side needs more room than the other, and the phone can be turned either way.
            foreach (var (left,right) in new[] { (62,20),(20,62) })
                yield return ($"16 Pro Max on its side, insets {left} and {right}",new UiFrame(new Vector2(956,440)*3,new Rect(left*3,21*3,(956-left-right)*3,(440-21)*3),3,1));
        }

        /// <summary>
        /// The current page on every iPhone, both ways round, at normal and largest text: inside the safe area, 44 points or more, no
        /// control over another, no text cut off or over its neighbour.
        /// </summary>
        protected IEnumerator CheckLayout(List<string> problems)
        {
            var measured = Ui.Frame;
            (_checked,_raced) = (Ui.Page.Name,App.Flow.Current == GamePhase.Racing);
            foreach (var (screen,frame) in Screens())
            {
                Ui.Frame = () => frame;
                yield return Frames(4);
                yield return GoOnAfterATurn();
                string name = Ui.Page.Name + ", " + screen + ": ";
                float s = frame.Scale;
                var safe = frame.Safe;
                var items = Ui.Page.Items.ToArray();
                foreach (var item in items)
                {
                    var r = item.Frame;
                    if (item.Label.Length == 0) problems.Add(name + "an item without words");
                    if (!(r.width > 0 && r.height > 0)) { if (item.Element.resolvedStyle.display != DisplayStyle.None) problems.Add(name + item.Label + " has no size"); continue; }
                    if (r.xMin < safe.xMin-1 || r.xMax > safe.xMax+1) problems.Add(name + item.Label + " leaves the safe area sideways " + r);
                    if (item.List == null && (r.yMin < safe.yMin-1 || r.yMax > safe.yMax+1)) problems.Add(name + item.Label + " leaves the safe area " + r);
                    if (item.Kind == UiKind.Pad && Ui.Page is RacePage or ReadyPage) Pad(name,item,s,problems);
                    if (item.IsControl && Mathf.Min(r.width,r.height) < 44*s-.5f) problems.Add(name + item.Label + " is under 44 points " + r.size/s);
                }
                var controls = items.Where(i => i.IsControl && i.Frame.width > 0).ToArray();
                for (int a = 0; a < controls.Length; a++)
                    for (int b = a+1; b < controls.Length; b++)
                    {
                        if ((controls[a].List != null) != (controls[b].List != null)) continue;
                        Rect p = controls[a].Frame, q = controls[b].Frame;
                        // Slanted neighbours share the width of their slant.
                        float x = Mathf.Min(p.xMax,q.xMax)-Mathf.Max(p.xMin,q.xMin), y = Mathf.Min(p.yMax,q.yMax)-Mathf.Max(p.yMin,q.yMin);
                        if (x > 13*s && y > s) problems.Add(name + controls[a].Label + " overlaps " + controls[b].Label);
                    }
                Texts(name,frame,problems);
                // The last control of a list can be brought into view.
                var last = controls.LastOrDefault(i => i.List != null);
                if (last == null) continue;
                last.List.ScrollTo(last.Element);
                yield return Frames(2);
                if (last.Frame.yMin < safe.yMin-1 || last.Frame.yMax > safe.yMax+1) problems.Add(name + last.Label + " cannot be scrolled into view");
            }
            Ui.Frame = measured;
            yield return Frames(4);
            yield return GoOnAfterATurn();
        }

        /// <summary>A pad has its size, stands in the corner of its driver, is touched where it is drawn, and covers nothing else.</summary>
        private void Pad(string name, UiItem item, float scale, List<string> problems)
        {
            var r = item.Frame;
            bool hop = item.Label.EndsWith("Hop"), several = item.Label.StartsWith("Player ");
            int seat = several ? item.Label[7]-'1' : 0;
            float size = hop ? 66 : 80;
            if (Mathf.Abs(r.width-size*scale) > 1 || Mathf.Abs(r.height-size*scale) > 1) problems.Add(name + item.Label + " has another size " + r.size/scale);
            var frame = Ui.Frame();
            bool right = !several || Seats.IsRight(seat), top = several && Seats.IsOpposite(seat);
            if (right != r.center.x > frame.Screen.x/2 || top != r.center.y > frame.Screen.y/2) problems.Add(name + item.Label + " is in another corner " + r);
            foreach (var other in Ui.Page.Items)
            {
                if (other.Kind == UiKind.Pad || other.Kind == UiKind.Header && Ui.Page is RacePage) continue;
                var q = other.Frame;
                var near = new Vector2(Mathf.Clamp(r.center.x,q.xMin,q.xMax),Mathf.Clamp(r.center.y,q.yMin,q.yMax));
                if (q.width > 0 && (near-r.center).magnitude < size/2*scale) problems.Add(name + item.Label + " covers " + other.Label);
            }
            if (!(Ui.Page is RacePage)) return;
            var touched = App.Race.PadsOf(seat)[hop ? Ability.Hop : Ability.Thrust];
            if ((touched.min-r.min).magnitude > 1.5f || (touched.max-r.max).magnitude > 1.5f) problems.Add(name + item.Label + " is touched at " + touched + " and drawn at " + r);
            if (!hop) return;
            // The space between the two: 5 points above each other, 6 side by side. Thrust is in the corner.
            var thrust = Item(item.Label.Replace("Hop","Thrust")).Frame.center;
            var apart = (r.center-thrust)/scale;
            var want = frame.Landscape ? new Vector2(0,(80+66)/2f+5)*(top ? -1 : 1) : new Vector2((80+66)/2f+6,0)*(right ? -1 : 1);
            if ((apart-want).magnitude > 1) problems.Add(name + item.Label + " is " + apart + " from Thrust and not " + want);
        }

        /// <summary>Turning the phone pauses a race (PAR-032): go back to the page that was being checked.</summary>
        private IEnumerator GoOnAfterATurn()
        {
            if (_checked != "race" || Ui.Page.Name != "paused") yield break;
            Assert.IsTrue(App.Race.Resume());
            for (int i = 0; _raced && i < 100 && App.Flow.Current != GamePhase.Racing; i++) App.Race.Update(.05);
            yield return Frames(4);
        }

        private static void Texts(string name, UiFrame frame, List<string> problems)
        {
            // What is behind a question may be covered.
            var root = Object.FindAnyObjectByType<UIDocument>().rootVisualElement;
            var labels = (root.Q("question") ?? root).Query<Label>().ToList()
                .Where(l => !string.IsNullOrEmpty(l.text) && l.worldBound.width > 0 && Shown(l) && l.resolvedStyle.color.a > .5f).ToArray();
            var spaces = new List<(Label Label, Rect Text)>();
            foreach (var label in labels)
            {
                bool wraps = label.resolvedStyle.whiteSpace == WhiteSpace.Normal, cut = label.resolvedStyle.textOverflow == TextOverflow.Ellipsis;
                var r = label.contentRect;
                var need = label.MeasureTextSize(label.text,r.width+1,wraps ? VisualElement.MeasureMode.AtMost : VisualElement.MeasureMode.Undefined,0,VisualElement.MeasureMode.Undefined);
                if (!cut && need.x > r.width+1.5f) problems.Add($"{name}\"{label.text}\" is {need.x:0} wide in {r.width:0}");
                if (wraps && need.y > r.height+1.5f) problems.Add($"{name}\"{label.text}\" is {need.y:0} high in {r.height:0}");
                var world = label.worldBound;
                if (world.xMin < -1 || world.xMax > frame.Width+1) problems.Add($"{name}\"{label.text}\" leaves the screen {world}");
                var button = label.GetFirstAncestorOfType<Button>();
                if (button != null && (world.yMin < button.worldBound.yMin-1 || world.yMax > button.worldBound.yMax+1)) problems.Add($"{name}\"{label.text}\" leaves its button");
                spaces.Add((label,new Rect(world.x,world.y+world.height*.15f,Mathf.Min(world.width,cut ? world.width : need.x),world.height*.7f)));
            }
            for (int a = 0; a < spaces.Count; a++)
                for (int b = a+1; b < spaces.Count; b++)
                    if (spaces[a].Label.GetFirstAncestorOfType<ScrollView>() == spaces[b].Label.GetFirstAncestorOfType<ScrollView>() && spaces[a].Text.Overlaps(spaces[b].Text))
                        problems.Add($"{name}\"{spaces[a].Label.text}\" runs over \"{spaces[b].Label.text}\"");
        }

        private static bool Shown(VisualElement element)
        {
            for (var e = element; e != null; e = e.parent)
                if (e.resolvedStyle.display == DisplayStyle.None || e.resolvedStyle.opacity < .01f || e is TextField) return false;
            return true;
        }

        protected static void Report(List<string> problems) => Assert.IsEmpty(problems,problems.Count + " problems\n" + string.Join("\n",problems.Take(40)));

        // ---- Screen reader

        protected static IEnumerator ReaderOn()
        {
            AssistiveSupport.screenReaderStatusOverride = AssistiveSupport.ScreenReaderStatusOverride.ForceEnabled;
            yield return Frames(3);
        }

        protected AccessibilityNode Node(string label) => Ui.Reader.Hierarchy.rootNodes.First(n => n.label == label);

        /// <summary>The screen reader has every item of the page, in order, where it is drawn, with its state.</summary>
        protected void CheckReader()
        {
            Assert.AreSame(Ui.Reader.Hierarchy,AssistiveSupport.activeHierarchy);
            var nodes = Ui.Reader.Hierarchy.rootNodes;
            var items = Ui.Page.Items;
            Assert.AreEqual(items.Count,nodes.Count);
            Assert.AreEqual(UiKind.Header,items.First(i => i.Kind == UiKind.Header).Kind,"the page has a heading");
            for (int i = 0; i < items.Count; i++)
            {
                Assert.IsNotEmpty(nodes[i].label);
                var r = items[i].Frame;
                var said = nodes[i].frame;
                Assert.AreEqual(Screen.height-r.yMax,said.y,1,nodes[i].label);
                Assert.AreEqual(r.x,said.x,1,nodes[i].label);
                Assert.AreEqual(!items[i].IsEnabled,(nodes[i].state & AccessibilityState.Disabled) != 0,nodes[i].label);
                Assert.AreEqual(items[i].IsSelected,(nodes[i].state & AccessibilityState.Selected) != 0,nodes[i].label);
                Assert.AreEqual(items[i].Kind == UiKind.Pad,nodes[i].allowsDirectInteraction,nodes[i].label);
            }
            foreach (var twice in items.Where(i => i.IsControl).GroupBy(i => i.Label).Where(g => g.Count() > 1)) Assert.Fail("two controls are called " + twice.Key);
        }

        protected static string Export()
        {
            var export = DiagnosticsRecorder.Instance.Export(false);
            File.Delete(export.Path);
            return export.Json;
        }
    }
}
