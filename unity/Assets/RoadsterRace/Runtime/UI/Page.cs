using System;
using System.Collections.Generic;
using System.Linq;
using RoadsterRace.Game.Flow;
using RoadsterRace.Game.Session;
using RoadsterRace.Game.Tournaments;
using RoadsterRace.Game.Tutorial;
using UnityEngine;
using UnityEngine.UIElements;
using Phase = UnityEngine.InputSystem.TouchPhase;

namespace RoadsterRace.Runtime.UI
{
    /// <summary>
    /// One screen. It is built again when the screen's size or text size changes, so a page keeps no choices: those are in
    /// <see cref="UiHost"/>. Everything a player can use or needs to hear is also an item for the screen reader.
    /// </summary>
    public abstract class Page
    {
        private readonly List<UiItem> _items = new List<UiItem>();
        private readonly List<Action> _refresh = new List<Action>();
        private readonly List<Texture2D> _pictures = new List<Texture2D>();
        private readonly List<(VisualElement Box, float Gap)> _gaps = new List<(VisualElement, float)>();
        private readonly List<Finger> _fingers = new List<Finger>(10);
        private ScrollView _scroll, _list;

        /// <summary>A touch that began on a control. It keeps the control's name and not the element: a page can be built again under it.</summary>
        private struct Finger { public int Id; public string Label; public Vector2 Start; }

        // Points a finger may wander on a button in a list before it moves the list.
        private const float Still = 10;

        protected UiHost App { get; private set; }
        protected UiFrame F { get; private set; }
        /// <summary>What fades and slides in.</summary>
        internal VisualElement Content { get; private set; }
        /// <summary>The whole screen, in points.</summary>
        protected VisualElement View { get; private set; }
        /// <summary>Inside the safe area.</summary>
        protected VisualElement Safe { get; private set; }

        /// <summary>For the diagnostics export and the tests.</summary>
        public abstract string Name { get; }
        /// <summary>In reading order.</summary>
        public IReadOnlyList<UiItem> Items => _items;
        /// <summary>The page hides the circuit completely, so the circuit need not be drawn.</summary>
        public virtual bool Covers => true;
        public float Scrolled => _scroll?.scrollOffset.y ?? 0;

        protected abstract void Build();
        /// <summary>Once per frame while the page shows.</summary>
        public virtual void Update() { }
        /// <summary>Every touch while the page shows, in pixels from the bottom left. The controls get theirs in <see cref="Touch"/>.</summary>
        public virtual void Receive(int id, Phase phase, double time, Vector2 position) { }
        /// <summary>Another page follows, or the app was interrupted: let go of every touch.</summary>
        public virtual void Release() { }
        /// <summary>Touches that begin now do not count.</summary>
        public virtual bool Deaf => false;
        /// <summary>The page is gone for good.</summary>
        protected virtual void Closed() { }

        internal void Open(UiHost app, VisualElement root, UiFrame frame)
        {
            App = app;
            F = frame;
            _items.Clear();
            _refresh.Clear();
            _gaps.Clear();
            _scroll = _list = null;
            root.Clear();
            root.Add(Content = new VisualElement { pickingMode = PickingMode.Ignore });
            root.style.backgroundColor = Covers ? Look.Night : Color.clear;
            Content.Add(View = new VisualElement { pickingMode = PickingMode.Ignore });
            View.style.width = frame.Width;
            View.style.height = frame.Height;
            Content.style.flexShrink = View.style.flexShrink = 0;
            View.style.overflow = Overflow.Hidden;
            View.style.unityFontDefinition = Look.Regular;
            View.style.color = Look.Text;
            View.style.fontSize = Look.Body*frame.Text;
            Safe = new VisualElement { pickingMode = PickingMode.Ignore };
            Safe.style.flexDirection = FlexDirection.Column;
            var held = _pictures.ToArray();
            _pictures.Clear();
            Build();
            if (App.Phase == GamePhase.TourExit) AskLeaving();
            foreach (var old in held) if (!_pictures.Contains(old)) Resources.UnloadAsset(old);
            Refresh();
            foreach (var finger in _fingers) Control(finger.Label)?.Hold(true);
        }

        internal void LetGo()
        {
            for (int i = _fingers.Count-1; i >= 0; i--) Drop(i);
            Release();
        }

        internal void Close()
        {
            LetGo();
            Closed();
            foreach (var picture in _pictures) Resources.UnloadAsset(picture);
            _pictures.Clear();
        }

        /// <summary>After a choice, or when something became available.</summary>
        internal void Refresh()
        {
            foreach (var refresh in _refresh) refresh();
            foreach (var (box,gap) in _gaps) box.Spread(gap);
        }

        protected void OnRefresh(Action refresh) => _refresh.Add(refresh);

        // ---- Fingers on the controls

        private Press Control(string label)
        {
            foreach (var item in _items) if (item.Element is Press press && item.Label == label) return press;
            return null;
        }

        private void Drop(int index)
        {
            string label = _fingers[index].Label;
            _fingers.RemoveAt(index);
            Control(label)?.Hold(false);
        }

        /// <summary>
        /// A control is pressed by the finger that begins and ends on it, whatever other fingers do. UI Toolkit cannot tell: with several
        /// fingers on the screen it gives each the place of the last (OI-28). Several people share one phone, so it matters.
        /// </summary>
        internal void Touch(int id, Phase phase, Vector2 pixels)
        {
            var point = new Vector2(pixels.x/F.Scale,F.Height-pixels.y/F.Scale);
            int index = _fingers.Count-1;
            while (index >= 0 && _fingers[index].Id != id) index--;
            if (phase == Phase.Began)
            {
                if (index >= 0) Drop(index);
                if (Deaf) return;
                // The topmost one: slanted neighbours share the width of their slant, and a list ends at its edge.
                var under = View.panel?.Pick(point) as Press;
                if (under == null || !under.enabledInHierarchy || under.Held) return;
                foreach (var item in _items)
                {
                    if (item.Element != under) continue;
                    _fingers.Add(new Finger { Id = id,Label = item.Label,Start = point });
                    under.Hold(true);
                    return;
                }
                return;
            }
            if (index < 0) return;
            var press = Control(_fingers[index].Label);
            bool inside = press != null && press.worldBound.Contains(point);
            if (phase == Phase.Moved || phase == Phase.Stationary)
            {
                if (press?.GetFirstAncestorOfType<ScrollView>() != null && (point-_fingers[index].Start).magnitude > Still) Drop(index);
                else press?.Hold(inside);
                return;
            }
            Drop(index);
            if (phase == Phase.Ended && inside && press.enabledInHierarchy) press.Pressed();
        }

        /// <summary>A control of this page is under this touch. It allocates nothing.</summary>
        internal bool Covered(Vector2 pixels)
        {
            foreach (var item in _items) if (item.IsControl && item.Frame.Contains(pixels)) return true;
            return false;
        }

        // ---- Building

        /// <summary>Adds the area inside the safe insets; call it after the full-screen background.</summary>
        protected VisualElement Inside(bool across = false, float gap = 0)
        {
            View.Add(Safe);
            if (gap > 0) _gaps.Add((Safe,gap));
            Safe.Place(F.Left,F.Top,F.Right,F.Bottom);
            Safe.style.flexDirection = across ? FlexDirection.Row : FlexDirection.Column;
            return Safe;
        }

        protected VisualElement Box(VisualElement parent, bool across = false, float gap = 0)
        {
            var box = new VisualElement { pickingMode = PickingMode.Ignore };
            box.style.flexDirection = across ? FlexDirection.Row : FlexDirection.Column;
            if (gap > 0) _gaps.Add((box,gap));
            parent.Add(box);
            return box;
        }

        internal T Put<T>(VisualElement parent, T element) where T : VisualElement
        {
            parent.Add(element);
            return element;
        }

        protected Texture2D Load(string name)
        {
            var texture = Resources.Load<Texture2D>("UI/" + name);
            if (texture && !name.StartsWith("icon-") && !_pictures.Contains(texture)) _pictures.Add(texture);
            return texture;
        }

        protected UiItem Item(UiKind kind, VisualElement element, string label, Action press = null, Func<string> value = null, Func<bool> selected = null, Func<bool> enabled = null)
        {
            var frame = F;
            var item = new UiItem { Kind = kind, Element = element, Label = label, Press = press, Value = value, Selected = selected, Enabled = enabled, List = _scroll };
            item.Bounds = () => frame.Pixels(element.worldBound);
            _items.Add(item);
            return item;
        }

        /// <summary>Plain text in points that already include the text size. It never wraps unless told to.</summary>
        protected static Label Write(VisualElement parent, string text, float size, Color? color = null, float line = 1.3f)
        {
            var label = new Label(text) { pickingMode = PickingMode.Ignore, enableRichText = false };
            label.style.fontSize = size;
            label.style.height = Mathf.Ceil(size*line);
            label.style.unityFontDefinition = Look.Semi;
            if (color.HasValue) label.style.color = color.Value;
            parent.Add(label);
            return label;
        }

        /// <summary>Barlow Condensed Bold Italic in capitals: names, titles, numbers.</summary>
        protected static Label Display(VisualElement parent, string text, float size, Color? color = null)
        {
            var label = Write(parent,text.ToUpperInvariant(),size,color,1);
            label.style.unityFontDefinition = Look.Display;
            label.style.letterSpacing = size*.01f;
            return label;
        }

        /// <summary>The size at which these capitals of <see cref="Display"/> surely stay within a width.</summary>
        protected static float Fitted(string text, float size, float width) => Mathf.Min(size,width/(text.Length*.45f));

        protected Label Caption(VisualElement parent, string text, Color? color = null, float size = Look.Caption, float most = UiFrame.LargestText) =>
            Write(parent,text,F.Grown(size,most),color ?? Look.Muted);

        /// <summary>Text that may take several lines.</summary>
        protected Label Paragraph(VisualElement parent, string text, float size = Look.Body, Color? color = null)
        {
            var label = Write(parent,text,F.Grown(size),color);
            if (size > Look.Caption) label.style.unityFontDefinition = Look.Regular;
            label.style.height = StyleKeyword.Auto;
            label.style.whiteSpace = WhiteSpace.Normal;
            label.style.flexShrink = 1;
            return label;
        }

        protected VisualElement Icon(VisualElement parent, string name, float size, Color? tint = null)
        {
            var icon = new VisualElement { pickingMode = PickingMode.Ignore };
            icon.style.width = icon.style.height = size;
            icon.style.flexShrink = 0;
            icon.style.backgroundImage = new StyleBackground(Load("icon-" + name));
            icon.style.unityBackgroundImageTintColor = tint ?? Look.Text;
            parent.Add(icon);
            return icon;
        }

        /// <summary>A driver's number on the paint.</summary>
        protected static VisualElement Chip(VisualElement parent, int number, Paint paint, float width = 30, float height = 26, float size = 18)
        {
            var chip = new Shape((pen,r) => Draw.Fill(pen,paint.Color,Draw.Slanted(r,6)));
            chip.style.width = width; chip.style.height = height; chip.style.flexShrink = 0;
            chip.Centred();
            parent.Add(chip);
            Display(chip,number.ToString(),size,paint.On);
            return chip;
        }

        internal Press Pressable(VisualElement parent, string spoken, Action press, Action<Press,Painter2D,Rect> draw, Func<bool> on = null, Func<bool> enabled = null, UiKind kind = UiKind.Button)
        {
            void Heard()
            {
                press();
                App.Hear(spoken);
            }
            var button = new Press(Heard,draw);
            parent.Add(button);
            Item(kind,button,spoken,Heard,null,on,enabled);
            if (on != null || enabled != null) _refresh.Add(() =>
            {
                if (enabled != null) button.Enable(enabled());
                if (on != null) button.On = on();
            });
            return button;
        }

        internal static void DrawPlate(Press p, Painter2D pen, Rect r, Color? free = null)
        {
            float slant = r.height*Look.Slant;
            Draw.Fill(pen,!p.enabledSelf ? Look.Off : p.On ? Look.White : p.Held ? Look.SteelHigh : free ?? Look.Steel,Draw.Slanted(r,slant));
            if (p.On) Draw.Fill(pen,Look.Red,new Vector2(slant,0),new Vector2(slant+8,0),new Vector2(8,r.yMax),new Vector2(0,r.yMax));
        }

        /// <summary>A slanted steel plate; white with a red edge when it is chosen.</summary>
        internal Press Plate(VisualElement parent, string text, string spoken, Action press, float height = Look.Plate, float size = Look.PlateText, bool display = true,
            string icon = null, Func<bool> on = null, Func<bool> enabled = null)
        {
            var plate = Pressable(parent,spoken,press,(p,pen,r) => DrawPlate(p,pen,r),on,enabled);
            plate.style.height = height;
            plate.style.flexDirection = FlexDirection.Row;
            plate.Centred();
            plate.style.paddingLeft = plate.style.paddingRight = height*Look.Slant+4;
            VisualElement mark = null;
            if (icon != null) { mark = Icon(plate,icon,24); mark.style.marginRight = 10; }
            var label = display ? Display(plate,text,size) : Write(plate,text,size);
            plate.Changed = () =>
            {
                var color = !plate.enabledSelf ? Look.OffText : plate.On ? Look.Ink : Look.Text;
                label.style.color = color;
                if (mark != null) mark.style.unityBackgroundImageTintColor = color;
            };
            return plate;
        }

        /// <summary>The one red button of a page. <paramref name="fill"/> (0 to 1) makes it fill up from the left.</summary>
        internal Press Main(VisualElement parent, string text, string spoken, Action press, float? height = null, float? size = null, Func<bool> enabled = null, Func<float> fill = null)
        {
            var main = Pressable(parent,spoken,press,(p,pen,r) =>
            {
                float slant = r.height*Look.Slant, share = fill?.Invoke() ?? 1;
                Color free = !p.enabledSelf ? Look.Off : p.Held ? Look.RedDeep : Look.Red;
                var shape = Draw.Slanted(r,slant);
                Draw.Fill(pen,share < 1 ? Look.Hex(0x8f1a24) : free,shape);
                if (share > 0 && share < 1)
                {
                    float x = slant+(r.width-slant)*share;
                    Draw.Fill(pen,free,new Vector2(slant,0),new Vector2(x,0),new Vector2(x-slant,r.yMax),new Vector2(0,r.yMax));
                }
                Draw.Fill(pen,p.enabledSelf ? Look.RedDeep : Look.Steel,Draw.Slanted(new Rect(r.xMax-70,0,70,r.height),slant));
            },null,enabled);
            main.style.height = height ?? (F.Short ? 60 : Look.Main);
            main.style.flexShrink = 0;
            main.style.flexDirection = FlexDirection.Row;
            main.style.alignItems = Align.Center;
            main.style.paddingLeft = (height ?? (F.Short ? 60 : Look.Main))*Look.Slant+10;
            main.style.paddingRight = 72;
            var label = Display(main,text,size ?? F.Grown(F.Short ? 28 : 32,1.1f));
            var arrow = Icon(main,"go",26);
            arrow.style.position = Position.Absolute;
            arrow.style.right = 23;
            main.Changed = () => label.style.color = arrow.style.unityBackgroundImageTintColor = main.enabledSelf ? Look.Text : Look.OffText;
            return main;
        }

        internal Press Round(VisualElement parent, string icon, string spoken, Action press, Func<bool> enabled = null)
        {
            var round = Pressable(parent,spoken,press,null,null,enabled);
            round.Changed = () => round.style.opacity = round.enabledSelf ? 1 : .35f;
            round.style.width = round.style.height = Look.Target;
            round.style.flexShrink = 0;
            round.style.backgroundColor = Look.Dark(.72f);
            round.Border(1,Look.Light(.22f,.1f),6);
            round.Centred();
            Icon(round,icon,24);
            return round;
        }

        /// <summary>A circuit's picture as a small slanted plate.</summary>
        internal VisualElement Thumb(VisualElement parent, Venue venue, float width, float height)
        {
            var thumb = Put(parent,new Picture(Load("thumb-" + venue.Id),.5f,.5f,height*Look.Slant));
            thumb.style.width = width;
            thumb.style.height = height;
            thumb.style.flexShrink = 0;
            return thumb;
        }

        /// <summary>To Home. From a tournament with races left it asks first, and nothing that counts is lost.</summary>
        internal Press HomeButton(VisualElement parent) => Round(parent,"home",App.AsksBeforeLeaving ? "Save and exit" : "Home",App.GoHome);

        /// <summary>The races of a tournament as numbers: raced, the one that is now or next, still to come.</summary>
        protected VisualElement Rounds(VisualElement parent, Tournament tour, int at, string word)
        {
            var races = tour.Series.Rounds;
            var strip = Box(parent,true);
            strip.style.flexShrink = 0;
            for (int i = 0; i < races.Count; i++)
            {
                int race = i;
                var cell = new Shape((pen,r) => Draw.Fill(pen,race == at ? Look.Red : race < at ? Look.SteelHigh : Look.Panel,Draw.Slanted(r,6)));
                cell.Fill();
                cell.style.height = 28;
                cell.Centred();
                if (i > 0) cell.style.marginLeft = -3;
                strip.Add(cell);
                Display(cell,(i+1).ToString(),F.Grown(17,1.1f),i <= at ? Look.Text : Look.Muted);
            }
            Item(UiKind.Text,strip,"Races",null,() => string.Join("; ",races.Select((race,i) => (i+1) + " " + Venue.Of(race.CircuitId).Name + (i < at ? ", complete" : i == at ? ", " + word : ""))));
            return strip;
        }

        /// <summary>The question before a tournament is left. It stands over the page that the player leaves.</summary>
        private void AskLeaving()
        {
            var ask = Ask("Take a pit stop?",App.Shown == GamePhase.Results ? "Your points are saved. The next race waits for you." : "Completed points are kept. This unfinished race will need fresh lines when you return.");
            Main(ask,"Keep playing","Keep playing",App.Return);
            Answer(ask,"Save and exit",App.SaveAndExit);
        }

        /// <summary>Plates side by side, of which one is chosen. Neighbours overlap their slants, so the gap between them is even.</summary>
        internal VisualElement Choice(VisualElement parent, IReadOnlyList<string> texts, IReadOnlyList<string> spoken, Func<int> chosen, Action<int> choose,
            float height, float size, bool display = false, IReadOnlyList<string> icons = null)
        {
            var row = Box(parent,true);
            for (int i = 0; i < texts.Count; i++)
            {
                int index = i;
                var plate = Plate(row,texts[i],spoken[i],() => { choose(index); App.Refresh(); },height,size,display,icons?[i],() => chosen() == index);
                plate.Fill();
                plate.style.paddingLeft = plate.style.paddingRight = height*Look.Slant*.7f;
                if (icons?[i] != null)
                {
                    plate[0].style.width = plate[0].style.height = 18;
                    plate[0].style.marginRight = 5;
                }
                // A long choice takes two lines before it touches its neighbour.
                var label = (Label)plate[plate.childCount-1];
                label.style.whiteSpace = WhiteSpace.Normal;
                label.style.height = StyleKeyword.Auto;
                label.style.flexShrink = 1;
                // Room for rounding: a label that only just holds its text can break it.
                label.style.paddingLeft = label.style.paddingRight = 1;
                label.style.unityTextAlign = TextAnchor.MiddleCenter;
                if (i > 0) plate.style.marginLeft = 5-height*Look.Slant;
            }
            return row;
        }

        /// <summary>A row of the settings: flat, with a small icon and something at the end.</summary>
        internal Press Setting(VisualElement parent, string icon, string text, string spoken, Action press, UiKind kind = UiKind.Button, Func<bool> on = null)
        {
            var row = Pressable(parent,spoken,press,(p,pen,r) => { },on,null,kind);
            row.style.height = F.Short ? 44 : 52;
            row.style.flexShrink = 0;
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.style.paddingLeft = row.style.paddingRight = 16;
            row.style.backgroundColor = Look.Steel;
            row.Border(0,Color.clear,6);
            if (icon != null) Icon(row,icon,24,Look.Muted).style.marginRight = 12;
            Write(row,text,F.Grown(Look.Body)).style.flexGrow = 1;
            return row;
        }

        internal Press Switch(VisualElement parent, string icon, string text, Func<bool> on, Action<bool> change)
        {
            var row = Setting(parent,icon,text,text,() => { change(!on()); App.Refresh(); },UiKind.Switch,on);
            var track = new Shape((pen,r) =>
            {
                float y = r.height/2;
                pen.lineCap = LineCap.Round;
                pen.lineWidth = r.height;
                pen.strokeColor = row.On ? Look.White : Look.SteelHigh;
                pen.BeginPath();
                pen.MoveTo(new Vector2(y,y));
                pen.LineTo(new Vector2(r.width-y,y));
                pen.Stroke();
                Draw.Circle(pen,new Vector2(row.On ? r.width-y : y,y),12,row.On ? Look.Ink : Look.Hex(0xaab4be));
            });
            track.style.width = 52; track.style.height = 30; track.style.flexShrink = 0;
            row.Add(track);
            row.Changed = track.MarkDirtyRepaint;
            return row;
        }

        internal const float HeadRow = 48;
        /// <summary>How far the band reaches below the safe area's top edge.</summary>
        internal float BandHeight => F.Landscape ? F.Large ? 60 : 52 : F.Large ? 66 : 60;

        /// <summary>The red header with the white slash of the logo, from the top left corner of the phone to the buttons on its right.</summary>
        internal VisualElement Band(VisualElement parent, string title, string over = null, Action back = null, string backLabel = "Back to race setup")
        {
            float top = F.Top, left = F.Left, high = top+BandHeight;
            var band = new Shape((pen,r) =>
            {
                float lean = high*Look.Slant, red = r.width-19+top*Look.Slant, white = r.width+3+top*Look.Slant;
                Draw.Shade(pen,new[] { new Vector2(-left,-top), new Vector2(red,-top), new Vector2(red-lean,high-top), new Vector2(-left,high-top) },
                    new Vector2(0,-top),new Vector2(0,high-top),(0,Look.Hex(0xdd323d)),(1,Look.Hex(0xb21d28)));
                Draw.Fill(pen,Look.White,new Vector2(white-12,-top),new Vector2(white,-top),new Vector2(white-lean,high-top),new Vector2(white-12-lean,high-top));
            });
            band.style.flexDirection = FlexDirection.Row;
            band.style.alignItems = Align.Center;
            band.style.height = HeadRow;
            band.style.flexShrink = 0;
            if (F.Landscape) { band.style.marginRight = StyleKeyword.Auto; band.style.paddingRight = 36; }
            else band.Fill();
            parent.Add(band);
            if (back != null) Round(band,"back",backLabel,back).style.marginRight = 10;
            var words = Box(band);
            if (over != null) Caption(words,over,Color.white);
            var name = Display(words,title,over != null ? F.Grown(32,1.2f) : F.Grown(Look.Head,F.Short ? 1.15f : UiFrame.LargestText));
            if (over != null)
            {
                name.style.marginTop = -1;
                // Large text grows downwards, into the band, and not into the status bar.
                words.style.marginTop = Mathf.Max(0,F.Grown(Look.Caption)*1.3f+F.Grown(32,1.2f)-48);
            }
            else name.style.marginLeft = back != null ? 6 : 0;
            Item(UiKind.Header,words,over != null ? title + ", " + over : title);
            return band;
        }

        /// <summary>The band of the screens between race setup and the race.</summary>
        internal VisualElement RaceBand(VisualElement head, Action back = null) => Band(head,App.ModeName,App.Venue.Name + " · " + Words.Laps(App.Mode == GameMode.Tutorial ? TutorialRun.Laps : App.Settings.Race.Laps),back);

        /// <summary>A row of header buttons and a band.</summary>
        protected VisualElement Head(VisualElement parent)
        {
            var head = Box(parent,true,Look.Gap);
            head.style.alignItems = Align.Center;
            head.style.height = 48;
            head.style.flexShrink = 0;
            return head;
        }

        /// <summary>The number and the name over a group of choices, with a note at the right.</summary>
        protected Label Section(VisualElement parent, int number, string name, string note = null)
        {
            // The smallest phone on its side has the least room beside the choices.
            bool tight = F.Large && F.Short && F.Landscape;
            var row = Box(parent,true,tight ? 5 : 7);
            row.style.alignItems = Align.Center;
            row.style.flexShrink = 0;
            if (number > 0)
            {
                var tag = new Shape((pen,r) => Draw.Fill(pen,Look.Red,Draw.Slanted(r,4)));
                tag.style.paddingLeft = tight ? 6 : 8; tag.style.paddingRight = tight ? 6 : 9; tag.style.paddingTop = tag.style.paddingBottom = 2;
                row.Add(tag);
                Display(tag,number.ToString("00"),F.Grown(17,1.25f));
            }
            var label = Write(row,name,tight ? 15 : F.Grown(F.Short ? 14 : 15,F.Short ? 1.2f : 1.25f));
            Item(UiKind.Header,label,name);
            var small = Caption(row,note ?? "",null,Look.Caption,1.25f);
            small.style.marginLeft = StyleKeyword.Auto;
            small.Cut();
            return small;
        }

        /// <summary>A list that scrolls under a finger; everything built until <see cref="EndList"/> belongs to it.</summary>
        protected ScrollView List(VisualElement parent)
        {
            _scroll = new ScrollView(ScrollViewMode.Vertical)
            {
                verticalScrollerVisibility = ScrollerVisibility.Hidden, horizontalScrollerVisibility = ScrollerVisibility.Hidden,
                touchScrollBehavior = ScrollView.TouchScrollBehavior.Clamped,
            };
            _scroll.style.flexShrink = 1;
            parent.Add(_scroll);
            return _scroll;
        }

        /// <summary>What follows is outside the list again.</summary>
        protected void EndList() { _list = _scroll; _scroll = null; }

        /// <summary>The list moved since the last frame.</summary>
        internal bool ListMoved(ref float last)
        {
            float now = (_list ?? _scroll)?.scrollOffset.y ?? 0;
            if (now == last) return false;
            last = now;
            return true;
        }

        /// <summary>A line of text with a gold triangle, on a panel.</summary>
        protected VisualElement Notice(VisualElement parent, string text)
        {
            var notice = Box(parent,true);
            notice.style.backgroundColor = Look.Panel;
            notice.Border(0,Color.clear,6);
            notice.Padded(12,14);
            Icon(notice,"warn",24,Look.Gold).style.marginRight = 10;
            var words = Paragraph(notice,text,15);
            Item(UiKind.Text,notice,text);
            words.style.flexGrow = 1;
            return notice;
        }

        /// <summary>
        /// A question over the page. What is behind it stays in sight, but neither a finger nor the screen reader reaches it. The red
        /// button keeps things as they are; the others are <see cref="Answer"/>.
        /// </summary>
        protected VisualElement Ask(string title, string text)
        {
            _items.Clear();
            EndList();
            var dim = Box(View);
            dim.name = "question";
            dim.Place(0,0,0,0);
            dim.pickingMode = PickingMode.Position;
            dim.style.backgroundColor = Look.Dark(.78f);
            dim.Centred();
            var ask = Box(dim,false,12);
            float wide = F.Landscape ? 440 : F.Width-F.Left-F.Right;
            ask.style.width = wide;
            ask.style.backgroundColor = Look.Panel;
            ask.Border(0,Color.clear,6);
            ask.Padded(20,20);
            ask.style.paddingTop = 24;
            var name = Display(ask,title,Fitted(title,F.Grown(Look.Title,F.Short ? 1.1f : UiFrame.LargestText),wide-40));
            Item(UiKind.Header,name,title);
            var words = Paragraph(ask,text,Look.Body,Look.Muted);
            words.style.paddingBottom = 4;
            Item(UiKind.Text,words,text);
            return ask;
        }

        internal Press Answer(VisualElement ask, string text, Action press)
        {
            var plate = Plate(ask,text,text,press,Look.Plate,F.Grown(Look.PlateText));
            plate.style.justifyContent = Justify.FlexStart;
            plate.style.paddingLeft = 22;
            return plate;
        }

        /// <summary>
        /// The start line with a car on it, on the colour of its paint, and the driver's number behind it. Two who share a place stand side by
        /// side, each on his half.
        /// </summary>
        internal VisualElement Podium(VisualElement parent, Paint paint, string number, float floor, float carBottom, float carHeight, float carWidth, float carRight = 0, float numberRight = 0, bool fade = false, Paint second = null)
        {
            var podium = new Shape((pen,r) =>
            {
                if (second == null) Draw.Studio(pen,r,Draw.Slanted(r,0),Look.Mix(Look.Night,paint.Color,.34f),Look.Mix(Look.Night,paint.Color,.62f),.07f);
                else
                {
                    float middle = r.width/2, lean = r.height*Look.Slant/2;
                    Draw.Fill(pen,Look.Mix(Look.Night,paint.Color,.55f),Draw.Slanted(r,0));
                    Draw.Fill(pen,Look.Mix(Look.Night,second.Color,.55f),new Vector2(middle+lean,0),new Vector2(r.xMax,0),new Vector2(r.xMax,r.yMax),new Vector2(middle-lean,r.yMax));
                }
                float ground = Ground(r.height);
                if (ground > 0) Draw.Floor(pen,new Rect(r.xMin,r.yMax-ground,r.width,ground),16*ground/floor);
            });
            // On a low stage the floor is lower too, or no car would fit; the lowest one shows the paint only.
            float Ground(float high) => high < 60 ? 0 : high < 150 ? Mathf.Min(floor,high*.36f) : floor;
            podium.style.overflow = Overflow.Hidden;
            podium.style.flexGrow = 1; podium.style.flexShrink = 1; podium.style.flexBasis = 0; podium.style.minHeight = 0;
            parent.Add(podium);
            var big = Display(podium,number,100,Look.Light(.26f,.35f));
            big.style.position = Position.Absolute;
            var shadow = new Shape((pen,r) => { for (int i = 0; i < 6; i++) Draw.Ellipse(pen,r.center,r.width/2*(1-i*.12f),r.height/2*(1-i*.12f),new Color(.016f,.027f,.04f,.32f)); });
            shadow.style.position = Position.Absolute; shadow.style.height = 40;
            podium.Add(shadow);
            var car = Car(paint);
            var other = second != null ? Car(second) : null;
            VisualElement Car(Paint of)
            {
                var picture = new VisualElement { pickingMode = PickingMode.Ignore };
                picture.style.position = Position.Absolute;
                picture.style.backgroundImage = new StyleBackground(Load("car-" + of.Picture));
                podium.Add(picture);
                return picture;
            }
            if (fade)
            {
                var edge = new Shape((pen,r) => Draw.Shade(pen,r,true,(0,Look.Dark(0)),(1,Look.Night)));
                edge.Place(null,0,0,0);
                edge.style.width = Length.Percent(20);
                podium.Add(edge);
            }
            podium.RegisterCallback<GeometryChangedEvent>(_ =>
            {
                float w = podium.layout.width, h = podium.layout.height;
                bool room = Ground(h) > 0;
                float up = carBottom*Ground(h)/floor, over = h < 150 ? 6 : 20;
                car.style.display = shadow.style.display = room ? DisplayStyle.Flex : DisplayStyle.None;
                big.style.display = h >= 150 ? DisplayStyle.Flex : DisplayStyle.None;
                float high = Mathf.Min(carHeight,h-over-up), wide = Mathf.Min(high*2,Mathf.Min(carWidth,w*.94f-carRight));
                car.style.width = wide; car.style.height = wide/2; car.style.bottom = up;
                float x = (w-carRight-wide)/2;
                if (other != null)
                {
                    wide = Mathf.Min(wide,(w-carRight)*.53f);
                    x = (w-carRight-wide*1.78f)/2;
                    car.style.width = other.style.width = wide; car.style.height = other.style.height = wide/2;
                    other.style.bottom = up; other.style.left = x+wide*.78f;
                    other.style.display = car.style.display;
                }
                car.style.left = x;
                shadow.style.left = x+wide*.05f; shadow.style.width = wide*(other != null ? 1.68f : .9f); shadow.style.bottom = up-9;
                float size = Mathf.Min((h-floor-24)/.7f,300);
                big.style.fontSize = size; big.style.height = size; big.style.bottom = floor-2-size*.15f; big.style.right = numberRight+6+size*.1f;
            });
            return podium;
        }
    }

    /// <summary>Short names for the styles that pages set in code.</summary>
    internal static class Styles
    {
        public static void Place(this VisualElement e, float? left, float? top, float? right, float? bottom)
        {
            e.style.position = Position.Absolute;
            if (left.HasValue) e.style.left = left.Value;
            if (top.HasValue) e.style.top = top.Value;
            if (right.HasValue) e.style.right = right.Value;
            if (bottom.HasValue) e.style.bottom = bottom.Value;
        }

        public static T Fill<T>(this T e, float share = 1) where T : VisualElement
        {
            e.style.flexGrow = share; e.style.flexShrink = 1; e.style.flexBasis = 0; e.style.minWidth = 0; e.style.minHeight = 0;
            return e;
        }

        public static void Centred(this VisualElement e)
        {
            e.style.alignItems = Align.Center;
            e.style.justifyContent = Justify.Center;
        }

        public static void Border(this VisualElement e, float width, Color color, float radius)
        {
            var s = e.style;
            s.borderTopWidth = s.borderBottomWidth = s.borderLeftWidth = s.borderRightWidth = width;
            s.borderTopColor = s.borderBottomColor = s.borderLeftColor = s.borderRightColor = color;
            s.borderTopLeftRadius = s.borderTopRightRadius = s.borderBottomLeftRadius = s.borderBottomRightRadius = radius;
        }

        public static void Padded(this VisualElement e, float vertical, float horizontal)
        {
            e.style.paddingTop = e.style.paddingBottom = vertical;
            e.style.paddingLeft = e.style.paddingRight = horizontal;
        }

        /// <summary>Too long a text ends in an ellipsis.</summary>
        public static Label Cut(this Label label)
        {
            label.style.overflow = Overflow.Hidden;
            label.style.textOverflow = TextOverflow.Ellipsis;
            label.style.flexShrink = 1;
            label.style.minWidth = 0;
            return label;
        }

        /// <summary>Space between the children, which USS does not have. Hidden and placed ones do not count.</summary>
        public static void Spread(this VisualElement e, float gap)
        {
            bool across = e.style.flexDirection == FlexDirection.Row, first = true;
            foreach (var child in e.Children())
            {
                if (child.style.position == Position.Absolute || child.style.display == DisplayStyle.None) continue;
                if (first) { first = false; continue; }
                if (!across && child.style.marginTop.keyword != StyleKeyword.Auto) child.style.marginTop = gap;
                else if (across && child.style.marginLeft.keyword != StyleKeyword.Auto) child.style.marginLeft = gap;
            }
        }
    }
}
