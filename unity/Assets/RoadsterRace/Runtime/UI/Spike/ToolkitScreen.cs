using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace RoadsterRace.Runtime.UI.Spike
{
    /// <summary>U3.1.5: the test pages in UI Toolkit. Looks are in Resources/Spike/Spike.uss; text sizes are set here because they follow Dynamic Type.</summary>
    public sealed class ToolkitScreen : ISpikeScreen
    {
        private readonly GameObject _host;
        private readonly PanelSettings _settings;
        private readonly VisualElement _root;
        private readonly List<Action> _refresh = new List<Action>();
        private SpikeFrame _frame;
        private ScrollView _list;
        private Digits _time;
        private Label _lap, _place, _countdown;
        private PadView _thrust, _hop;
        private int _shownLap, _shownPlace, _shownCountdown;

        public string Name => "UI Toolkit";
        public float Scroll => _list?.scrollOffset.y ?? 0;

        public ToolkitScreen(Transform parent)
        {
            _settings = Object.Instantiate(Resources.Load<PanelSettings>("Spike/Panel"));
            _host = new GameObject("UI Toolkit screen");
            _host.transform.SetParent(parent,false);
            var document = _host.AddComponent<UIDocument>();
            document.panelSettings = _settings;
            _root = document.rootVisualElement;
            _root.styleSheets.Add(Resources.Load<StyleSheet>("Spike/Spike"));
            // Touches outside the controls belong to the race.
            _root.pickingMode = PickingMode.Ignore;
        }

        public void Dispose()
        {
            _host.SetActive(false);
            Object.Destroy(_host);
            Object.Destroy(_settings);
        }

        public void Show(SpikePage page, SpikeFrame frame)
        {
            _frame = frame;
            _settings.scale = frame.Scale;
            _refresh.Clear();
            _root.Clear();
            _list = null;
            var view = Box(_root,"page");
            view.style.width = frame.Width;
            view.style.height = frame.Height;
            if (page.Layout == SpikeLayout.List) List(view,page);
            else if (page.Layout == SpikeLayout.Panel) Panel(view,page);
            else Race(view,page);
            Refresh();
        }

        public void Refresh()
        {
            foreach (var refresh in _refresh) refresh();
        }

        private static VisualElement Box(VisualElement parent, string style)
        {
            var box = new VisualElement { pickingMode = PickingMode.Ignore };
            box.AddToClassList(style);
            parent.Add(box);
            return box;
        }

        private Label Text(VisualElement parent, string text, float size, string style = null)
        {
            var label = new Label(text) { pickingMode = PickingMode.Ignore, enableRichText = false };
            label.style.fontSize = size*_frame.Text;
            if (style != null) label.AddToClassList(style);
            parent.Add(label);
            return label;
        }

        private void Place(SpikeItem item, VisualElement element)
        {
            var frame = _frame;
            var list = _list;
            item.Frame = () => frame.Pixels(element.worldBound);
            item.Reveal = list == null || !list.Contains(element) ? (Action)null : () => list.ScrollTo(element);
        }

        private Label Caption(VisualElement parent, SpikeItem item, float size, string style)
        {
            var label = Text(parent,item.Text,size,style);
            Place(item,label);
            if (item.Value != null) _refresh.Add(() => label.text = item.Value());
            return label;
        }

        private VisualElement Press(VisualElement parent, SpikeItem item)
        {
            var button = new Button(() => item.Press?.Invoke());
            button.ClearClassList();
            button.AddToClassList("control");
            button.AddToClassList(item.Kind.ToString().ToLowerInvariant());
            parent.Add(button);
            if (item.Kind == SpikeKind.Card)
            {
                Text(button,item.Detail,SpikeStyle.DetailSize,"muted");
                Text(button,item.Text,SpikeStyle.NameSize);
            }
            else if (item.Kind == SpikeKind.Swatch) Box(button,"dot").style.backgroundColor = item.Color;
            else
            {
                var label = Text(button,item.Text,SpikeStyle.ButtonSize);
                if (item.Value != null) _refresh.Add(() => label.text = item.Value());
            }
            _refresh.Add(() =>
            {
                button.EnableInClassList("selected",item.IsSelected);
                button.SetEnabled(item.IsEnabled);
            });
            Place(item,button);
            return button;
        }

        private void Field(VisualElement parent, SpikeItem item)
        {
            var field = new TextField { maxLength = 18, autoCorrection = false };
            field.AddToClassList("field");
            field.style.fontSize = SpikeStyle.FieldSize*_frame.Text;
            field.SetValueWithoutNotify(item.Value());
            field.RegisterValueChangedCallback(change => item.Type(change.newValue));
            parent.Add(field);
            Place(item,field);
            item.Press = () => field.Focus();
        }

        private void List(VisualElement view, SpikePage page)
        {
            view.AddToClassList("surface");
            var top = Box(view,"bar");
            top.style.paddingTop = _frame.Top+SpikeStyle.Gap;
            top.style.paddingLeft = _frame.Left+SpikeStyle.Margin;
            top.style.paddingRight = _frame.Right+SpikeStyle.Margin;
            Caption(top,page.Title,SpikeStyle.TitleSize,"title");
            Press(top,page.Corner);

            // The list reaches the screen's edges, so that a drag may start there; its content does not.
            _list = new ScrollView(ScrollViewMode.Vertical)
            {
                verticalScrollerVisibility = ScrollerVisibility.Hidden, horizontalScrollerVisibility = ScrollerVisibility.Hidden,
                touchScrollBehavior = ScrollView.TouchScrollBehavior.Elastic,
            };
            _list.AddToClassList("list");
            _list.contentContainer.style.paddingLeft = _frame.Left+SpikeStyle.Margin;
            _list.contentContainer.style.paddingRight = _frame.Right+SpikeStyle.Margin;
            view.Add(_list);
            foreach (var section in page.Sections)
            {
                var items = section.Items;
                var heading = Box(_list,"heading");
                Caption(heading,items[0],SpikeStyle.HeadingSize,"eyebrow");
                Text(heading,section.Note,SpikeStyle.NoteSize,"muted");
                Rows(_list,section);
            }

            var bottom = Box(view,"bar");
            bottom.AddToClassList("footer");
            bottom.style.paddingBottom = _frame.Bottom+SpikeStyle.Gap;
            bottom.style.paddingLeft = _frame.Left+SpikeStyle.Margin;
            bottom.style.paddingRight = _frame.Right+SpikeStyle.Margin;
            Caption(bottom,page.Footer[0],SpikeStyle.NoteSize,"summary");
            Press(bottom,page.Footer[1]);
        }

        // Rows of equal columns. The first item of a section is its heading.
        private void Rows(VisualElement parent, SpikeSection section)
        {
            var body = new SpikeSection();
            foreach (var item in section.Items.Skip(1))
            {
                if (item.Kind == SpikeKind.Field) Field(parent,item);
                else body.Items.Add(item);
            }
            if (body.Items.Count == 0) return;
            int columns = _frame.Columns(body);
            VisualElement row = null;
            for (int i = 0; i < Mathf.CeilToInt(body.Items.Count/(float)columns)*columns; i++)
            {
                if (i%columns == 0) row = Box(parent,"row");
                var cell = i < body.Items.Count ? Press(row,body.Items[i]) : Box(row,"control");
                cell.AddToClassList("cell");
                // An empty place needs the same padding as a button to come out equally wide.
                if (i >= body.Items.Count) cell.style.visibility = Visibility.Hidden;
                if (i%columns > 0) cell.style.marginLeft = SpikeStyle.Gap;
            }
        }

        private void Panel(VisualElement view, SpikePage page)
        {
            view.AddToClassList("center");
            view.style.paddingLeft = _frame.Left+SpikeStyle.Margin;
            view.style.paddingRight = _frame.Right+SpikeStyle.Margin;
            view.style.paddingTop = _frame.Top+SpikeStyle.Gap;
            view.style.paddingBottom = _frame.Bottom+SpikeStyle.Gap;
            var panel = Box(view,"panel");
            // Large text may need more height than a phone on its side has.
            _list = new ScrollView(ScrollViewMode.Vertical) { verticalScrollerVisibility = ScrollerVisibility.Hidden };
            panel.Add(_list);
            Caption(_list,page.Title,SpikeStyle.TitleSize,"title");
            foreach (var section in page.Sections)
                foreach (var item in section.Items) Caption(_list,item,SpikeStyle.ButtonSize,"line");
            var buttons = Box(_list,"buttons");
            foreach (var item in page.Footer) Press(buttons,item);
        }

        private void Race(VisualElement view, SpikePage page)
        {
            var hud = Box(view,"hud");
            hud.AddToClassList(_frame.Landscape ? "side" : "top");
            hud.style.left = _frame.Left+3;
            if (_frame.Landscape) hud.style.top = _frame.Top+SpikeStyle.Gap;
            else { hud.style.top = _frame.Top+3; hud.style.right = _frame.Right+3; }
            VisualElement Value(SpikeItem item)
            {
                var group = Box(hud,"value");
                Text(group,item.Text,SpikeStyle.DetailSize,"muted");
                Place(item,group);
                return group;
            }
            _time = new Digits(8,SpikeStyle.ButtonSize*_frame.Text);
            Value(page.Footer[0]).Add(_time);
            _lap = Text(Value(page.Footer[1]),"",SpikeStyle.ButtonSize);
            _place = Text(Value(page.Footer[2]),"",SpikeStyle.ButtonSize);
            _shownLap = _shownPlace = _shownCountdown = -1;
            Press(hud,page.Corner);
            _countdown = Text(Box(view,"cover"),"",96,"countdown");
            _thrust = new PadView(this,view,page.Footer[3],_frame.Points(_frame.Thrust),page.Paint);
            _hop = new PadView(this,view,page.Footer[4],_frame.Points(_frame.Hop),page.Paint);
        }

        public void Draw(in SpikeHud hud)
        {
            _time.Set(hud.Time);
            // These change a few times per race, so a new string is fine.
            if (_shownLap != hud.Lap) _lap.text = SpikeText.Of(_shownLap = hud.Lap,hud.Laps);
            if (_shownPlace != hud.Place) _place.text = SpikeText.Of(_shownPlace = hud.Place,hud.Cars);
            if (_shownCountdown != hud.Countdown) _countdown.text = (_shownCountdown = hud.Countdown) > 0 ? hud.Countdown.ToString() : "";
            _thrust.Draw(hud.Thrust);
            _hop.Draw(hud.Hop);
        }

        /// <summary>One label per character. A label needs a string for its text, so a running clock in one label would create one per frame.</summary>
        private sealed class Digits : VisualElement
        {
            private static readonly string[] Characters = Enumerable.Range('.',':'-'.'+1).Select(c => ((char)c).ToString()).ToArray();
            private readonly Label[] _cells;
            private readonly char[] _text, _shown;

            public Digits(int count, float size)
            {
                pickingMode = PickingMode.Ignore;
                AddToClassList("digits");
                _cells = new Label[count];
                _text = new char[count];
                _shown = new char[count];
                for (int i = 0; i < count; i++)
                {
                    Add(_cells[i] = new Label { pickingMode = PickingMode.Ignore, enableRichText = false });
                    _cells[i].style.fontSize = size;
                    _cells[i].style.width = size*(i == 2 || i == 5 ? .3f : .58f);
                }
            }

            public void Set(double seconds)
            {
                SpikeText.Time(seconds,_text);
                for (int i = 0; i < _cells.Length; i++)
                    if (_text[i] != _shown[i]) _cells[i].text = Characters[(_shown[i] = _text[i])-'.'];
            }
        }

        private sealed class PadView
        {
            private readonly VisualElement _pad, _ring, _face;
            private readonly Label _status;
            private readonly Color _paint;
            private SpikeHud.Pad _shown = new SpikeHud.Pad { Charge = -1 };

            public PadView(ToolkitScreen screen, VisualElement parent, SpikeItem item, Rect at, Color paint)
            {
                _paint = paint;
                _pad = Box(parent,"pad");
                _pad.style.left = at.x; _pad.style.top = at.y; _pad.style.width = at.width; _pad.style.height = at.height;
                _ring = Box(_pad,"ring");
                _ring.generateVisualContent += Ring;
                _face = Box(_pad,"face");
                // The pads keep their size, so their text does too.
                var title = screen.Text(_face,item.Text,SpikeStyle.HeadingSize);
                _status = screen.Text(_face,"",SpikeStyle.DetailSize);
                title.style.fontSize = SpikeStyle.HeadingSize; _status.style.fontSize = SpikeStyle.DetailSize;
                screen.Place(item,_pad);
            }

            private void Ring(MeshGenerationContext context)
            {
                var painter = context.painter2D;
                var center = _ring.contentRect.center;
                painter.lineWidth = 3;
                painter.strokeColor = SpikeStyle.Track;
                painter.BeginPath();
                painter.Arc(center,center.x-1.5f,0,360);
                painter.Stroke();
                if (_shown.Charge <= 0) return;
                painter.strokeColor = _paint;
                painter.BeginPath();
                painter.Arc(center,center.x-1.5f,-90,-90+360*_shown.Charge);
                painter.Stroke();
            }

            public void Draw(in SpikeHud.Pad pad)
            {
                bool first = _shown.Charge < 0;
                if (first || (pad.Charge >= 1) != (_shown.Charge >= 1))
                {
                    var fill = pad.Charge >= 1 ? _paint : SpikeStyle.Dim(_paint);
                    _face.style.backgroundColor = fill;
                    _face.style.color = SpikeStyle.Ink(fill);
                }
                if (first || pad.Held != _shown.Held) _pad.EnableInClassList("held",pad.Held);
                if (!ReferenceEquals(pad.Status,_shown.Status)) _status.text = pad.Status;
                bool turned = pad.Charge != _shown.Charge;
                _shown = pad;
                if (turned) _ring.MarkDirtyRepaint();
            }
        }
    }
}
