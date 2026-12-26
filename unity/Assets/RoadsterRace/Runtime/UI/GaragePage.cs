using RoadsterRace.Game.Saves;
using UnityEngine;
using UnityEngine.UIElements;

namespace RoadsterRace.Runtime.UI
{
    /// <summary>
    /// UX-14.2 the garage: the car on its start line, the driver's name and the paint. While the name is typed, only it and the car
    /// stay, above iOS's keyboard.
    /// </summary>
    public sealed class GaragePage : Page
    {
        private VisualElement _bench, _colours, _foot, _entry;
        private TextField _field;
        private Label _count;
        private bool _typing;
        private float _keys;

        public override string Name => "garage";
        public bool Typing => _typing;
        private DriverProfile Driver => App.Settings.Race.Drivers[0];

        protected override void Build()
        {
            _typing = false;
            _keys = 0;
            bool land = F.Landscape;
            var paint = Paint.Of(Driver.Paint);
            float gap = land ? 6 : 12, wide = (F.Width-F.Left-F.Right)*.56f;
            // The car stands behind the header, so it comes first.
            var podium = land
                ? Podium(View,paint,"1",F.Short ? 72 : 112,F.Short ? 6 : 26,F.Height,420,wide*.08f,wide*.17f,true)
                : Podium(View,paint,"1",F.Short ? 72 : 128,F.Short ? 6 : 26,F.Height,420,0,F.Right);
            Inside(false,gap);
            var head = Head(Safe);
            Band(head,"Garage",null,App.Back);
            HomeButton(head);
            var space = Box(Safe);
            space.Fill();
            _bench = Box(Safe,false,land ? 8 : 12);
            _bench.style.flexShrink = 0;
            if (land)
            {
                podium.Place(0,0,null,0);
                podium.style.width = wide;
                _bench.style.width = Length.Percent(48);
                _bench.style.alignSelf = Align.FlexEnd;
            }
            else
            {
                podium.Place(0,0,0,null);
                // Its floor ends just above the name, whatever the text size or the keyboard leave.
                _bench.RegisterCallback<GeometryChangedEvent>(_ => podium.style.height = F.Top+_bench.layout.y-12);
            }
            Entry(_bench);
            _colours = Box(_bench,false,6);
            var row = Section(_colours,0,"Paint",paint.Name);
            row.style.color = Look.Muted;
            Swatches(_colours);
            _foot = Box(_bench);
            Main(_foot,"Done","Done",App.Back,F.Short ? land ? 52 : 58 : land ? 58 : 68);
        }

        private void Entry(VisualElement parent)
        {
            _entry = Box(parent,true);
            _entry.style.alignItems = Align.Center;
            _entry.style.height = F.Short && F.Landscape ? 46 : 52;
            _entry.style.paddingLeft = _entry.style.paddingRight = 14;
            _entry.style.backgroundColor = Look.Steel;
            _field = new TextField { maxLength = DriverNames.Longest, autoCorrection = false, hideMobileInput = true, value = Driver.Name };
            _field.textEdition.placeholder = DriverNames.Default(0);
            _field.ClearClassList();
            _field.AddToClassList("unity-base-field");
            _field.AddToClassList("unity-text-field");
            _field.AddToClassList("entry");
            _field.style.fontSize = F.Grown(29,1.1f);
            _field.style.unityFontDefinition = Look.Display;
            _entry.Add(_field);
            // At rest the name stands in capitals like everywhere else. The field keeps what the player typed.
            var shown = Display(_entry,Driver.Name,F.Grown(29,1.1f));
            shown.Place(14,0,48,0);
            shown.style.height = StyleKeyword.Auto;
            shown.Cut();
            _count = Caption(_entry,"");
            _count.style.marginLeft = 8;
            var pencil = Icon(_entry,"draw",24,Look.Muted);
            _field.RegisterValueChangedCallback(_ => Count());
            _field.RegisterCallback<FocusInEvent>(_ => Type(true));
            _field.RegisterCallback<FocusOutEvent>(_ => Type(false));
            Item(UiKind.Field,_entry,"Driver name",() => _field.Focus(),() => _field.value);
            // The whole row is the field, the pencil too.
            _entry.pickingMode = PickingMode.Position;
            _entry.RegisterCallback<ClickEvent>(e => { if (e.target == _entry) _field.Focus(); });
            OnRefresh(() =>
            {
                _count.style.display = _typing ? DisplayStyle.Flex : DisplayStyle.None;
                pencil.style.display = _typing ? DisplayStyle.None : DisplayStyle.Flex;
                _entry.Border(_typing ? 2 : 0,Look.White,6);
                _colours.style.display = _foot.style.display = _typing && _keys > 0 ? DisplayStyle.None : DisplayStyle.Flex;
                _field.style.opacity = _typing ? 1 : 0;
                shown.text = Driver.Name.ToUpperInvariant();
                shown.style.display = _typing ? DisplayStyle.None : DisplayStyle.Flex;
                Count();
            });
        }

        private void Count() => _count.text = _field.value.Length + " / " + DriverNames.Longest;

        private void Type(bool typing)
        {
            if (_typing == typing) return;
            _typing = typing;
            if (!typing)
            {
                Driver.Name = DriverNames.Clean(_field.value,0);
                _field.SetValueWithoutNotify(Driver.Name);
                App.Settings.SaveRace();
            }
            App.Refresh();
        }

        private void Swatches(VisualElement parent)
        {
            var row = Box(parent,true,6);
            foreach (var paint in Paint.All)
            {
                var own = paint;
                var swatch = Pressable(row,own.Name + " paint",() => Choose(own),(p,pen,r) =>
                {
                    Draw.Fill(pen,p.On ? Look.White : own.Color,Draw.Slanted(r,10));
                    if (p.On) Draw.Fill(pen,own.Color,Draw.Slanted(new Rect(r.x+6,r.y+4,r.width-12,r.height-8),9));
                },() => Driver.Paint == own.Id);
                swatch.Fill();
                swatch.style.height = F.Short && F.Landscape ? 44 : 48;
                swatch.Centred();
                var check = Icon(swatch,"check",24,own.On);
                swatch.Changed = () => check.style.display = swatch.On ? DisplayStyle.Flex : DisplayStyle.None;
                swatch.Changed();
            }
        }

        private void Choose(Paint paint)
        {
            if (Driver.Paint == paint.Id) return;
            Driver.Paint = paint.Id;
            App.Settings.SaveRace();
            App.Repaint();
        }

        public override void Update()
        {
            float keys = _typing ? App.Keyboard()/F.Scale : 0;
            if (keys == _keys) return;
            _keys = keys;
            Safe.style.bottom = Mathf.Max(F.Bottom,keys);
            App.Refresh();
            App.Reader.Moved();
        }

        public override void Release()
        {
            if (_typing) _field.Blur();
        }
    }
}
