using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace RoadsterRace.Runtime.UI.Spike
{
    /// <summary>U3.1.5: the test pages in uGUI with TextMesh Pro. The event system exists only while this screen does.</summary>
    public sealed class CanvasScreen : ISpikeScreen
    {
        private const int DragPoints = 10;
        private readonly GameObject _host;
        private readonly RectTransform _root;
        private readonly CanvasScaler _scaler;
        private readonly EventSystem _events;
        private readonly TMP_FontAsset _font;
        private readonly Texture2D _texture;
        private readonly Sprite _solid, _outline, _circle, _ring;
        private readonly List<Action> _refresh = new List<Action>();
        private readonly char[] _clock = "<mspace=.58em>00<mspace=.3em>:<mspace=.58em>00<mspace=.3em>.<mspace=.58em>00".ToCharArray();
        private readonly char[] _digits = new char[8];
        private static readonly int[] ClockAt = Enumerable.Range(0,8).Select(ClockIndex).ToArray();
        private SpikeFrame _frame;
        private ScrollRect _list;
        private TMP_Text _time, _lap, _place, _countdown;
        private PadView _thrust, _hop;
        private int _shownLap, _shownPlace, _shownCountdown;

        public string Name => "uGUI";
        public float Scroll => _list ? _list.content.anchoredPosition.y : 0;

        public CanvasScreen(Transform parent)
        {
            _font = Resources.Load<TMP_FontAsset>("Spike/Barlow SDF");
            _texture = Shapes(out _solid,out _outline,out _circle,out _ring);
            _host = new GameObject("uGUI screen",typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));
            _host.transform.SetParent(parent,false);
            var canvas = _host.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            // Otherwise dark colours lose steps on their way to linear light and the page turns bluish.
            canvas.vertexColorAlwaysGammaSpace = true;
            canvas.additionalShaderChannels = AdditionalCanvasShaderChannels.TexCoord1;
            _scaler = _host.GetComponent<CanvasScaler>();
            _scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
            _root = (RectTransform)_host.transform;
            var events = new GameObject("Event system",typeof(EventSystem),typeof(InputSystemUIInputModule));
            events.transform.SetParent(_host.transform,false);
            events.GetComponent<InputSystemUIInputModule>().AssignDefaultActions();
            _events = events.GetComponent<EventSystem>();
        }

        public void Dispose()
        {
            _host.SetActive(false);
            Object.Destroy(_host);
            foreach (var sprite in new[] { _solid,_outline,_circle,_ring }) Object.Destroy(sprite);
            Object.Destroy(_texture);
        }

        // A rounded square of 20 pixels radius and its outline, and a disc and its ring, in one texture.
        private static Texture2D Shapes(out Sprite solid, out Sprite outline, out Sprite circle, out Sprite ring)
        {
            const int small = 64, big = 256;
            var texture = new Texture2D(2*big,big+small,TextureFormat.Alpha8,false) { wrapMode = TextureWrapMode.Clamp };
            var pixels = new byte[texture.width*texture.height];
            void Draw(int left, int bottom, int size, float radius, float line)
            {
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        float half = size/2f-1, dx = Mathf.Max(0,Mathf.Abs(x+.5f-size/2f)-(half-radius)), dy = Mathf.Max(0,Mathf.Abs(y+.5f-size/2f)-(half-radius));
                        float inside = radius-Mathf.Sqrt(dx*dx+dy*dy);
                        if (dx == 0 && dy == 0) inside = radius;
                        else if (dx == 0 || dy == 0) inside = radius-Mathf.Max(dx,dy);
                        float alpha = Mathf.Clamp01(inside+.5f);
                        if (line > 0) alpha = Mathf.Min(alpha,Mathf.Clamp01(line-inside+.5f));
                        pixels[(bottom+y)*texture.width+left+x] = (byte)(alpha*255);
                    }
            }
            Draw(0,0,big,big/2f-1,0);
            Draw(big,0,big,big/2f-1,big*3/73.6f);
            Draw(0,big,small,20,0);
            Draw(small,big,small,20,2);
            texture.LoadRawTextureData(pixels);
            texture.Apply(false,true);
            Sprite Cut(int x, int y, int size, int border) => Sprite.Create(texture,new Rect(x,y,size,size),new Vector2(.5f,.5f),100,0,
                SpriteMeshType.FullRect,new Vector4(border,border,border,border));
            circle = Cut(0,0,big,0); ring = Cut(big,0,big,0); solid = Cut(0,big,small,24); outline = Cut(small,big,small,24);
            return texture;
        }

        public void Show(SpikePage page, SpikeFrame frame)
        {
            _frame = frame;
            _scaler.scaleFactor = frame.Scale;
            _events.pixelDragThreshold = Mathf.RoundToInt(DragPoints*frame.Scale);
            _refresh.Clear();
            for (int i = _root.childCount-1; i >= 0; i--)
            {
                var old = _root.GetChild(i).gameObject;
                if (old == _events.gameObject) continue;
                old.SetActive(false);
                Object.Destroy(old);
            }
            _list = null;
            var view = Node(_root,"Page");
            view.anchorMin = view.anchorMax = view.pivot = new Vector2(0,1);
            view.anchoredPosition = Vector2.zero;
            view.sizeDelta = new Vector2(frame.Width,frame.Height);
            if (page.Layout == SpikeLayout.List) List(view,page);
            else if (page.Layout == SpikeLayout.Panel) Panel(view,page);
            else Race(view,page);
            Refresh();
        }

        public void Refresh()
        {
            foreach (var refresh in _refresh) refresh();
        }

        private static RectTransform Node(Transform parent, string name)
        {
            var node = new GameObject(name,typeof(RectTransform));
            node.transform.SetParent(parent,false);
            return (RectTransform)node.transform;
        }

        private static void Fill(RectTransform node, float inset = 0)
        {
            node.anchorMin = Vector2.zero; node.anchorMax = Vector2.one;
            node.offsetMin = new Vector2(inset,inset); node.offsetMax = new Vector2(-inset,-inset);
        }

        private static RectTransform Behind(RectTransform parent, string name)
        {
            var node = Node(parent,name);
            Fill(node);
            node.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            return node;
        }

        private static Image Picture(RectTransform node, Sprite sprite, Color color, bool touch = false)
        {
            var image = node.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            image.raycastTarget = touch;
            if (sprite && sprite.border != Vector4.zero)
            {
                image.type = Image.Type.Sliced;
                // The corner is 20 texture pixels.
                image.pixelsPerUnitMultiplier = 20/SpikeStyle.Radius;
            }
            return image;
        }

        private static T Stack<T>(RectTransform node, float gap, RectOffset padding, TextAnchor align, bool wide = true) where T : HorizontalOrVerticalLayoutGroup
        {
            var group = node.gameObject.AddComponent<T>();
            group.spacing = gap;
            group.padding = padding;
            group.childAlignment = align;
            group.childControlWidth = group.childControlHeight = true;
            group.childForceExpandWidth = wide && typeof(T) == typeof(VerticalLayoutGroup);
            group.childForceExpandHeight = false;
            return group;
        }

        private static LayoutElement Size(Component node, float width = -1, float height = -1, float grow = -1, float tall = -1)
        {
            var size = node.gameObject.AddComponent<LayoutElement>();
            size.minWidth = width; size.minHeight = height; size.flexibleWidth = grow; size.flexibleHeight = tall;
            return size;
        }

        private static RectOffset Inset(float left, float right, float top, float bottom) =>
            new RectOffset(Mathf.CeilToInt(left),Mathf.CeilToInt(right),Mathf.CeilToInt(top),Mathf.CeilToInt(bottom));

        private TMP_Text Text(Transform parent, string text, float size, Color color, TextAlignmentOptions align = TextAlignmentOptions.Left, bool scaled = true)
        {
            var label = Node(parent,"Text").gameObject.AddComponent<TextMeshProUGUI>();
            label.font = _font;
            label.fontSize = scaled ? size*_frame.Text : size;
            label.color = color;
            label.alignment = align;
            label.raycastTarget = false;
            label.richText = false;
            label.text = text;
            return label;
        }

        private static readonly Vector3[] Corners = new Vector3[4];

        private void Place(SpikeItem item, RectTransform node)
        {
            var list = _list;
            float height = _frame.Screen.y;
            item.Frame = () =>
            {
                // An overlay canvas has its corners in screen pixels from the bottom left; the page hangs from the top.
                node.GetWorldCorners(Corners);
                var at = new Vector2(Corners[0].x,Corners[0].y-Screen.height+height);
                return new Rect(at,Corners[2]-Corners[0]);
            };
            item.Reveal = !list || !node.IsChildOf(list.content) ? (Action)null : () =>
            {
                Canvas.ForceUpdateCanvases();
                var bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(list.viewport,node);
                var view = list.viewport.rect;
                float move = bounds.max.y > view.yMax ? view.yMax-bounds.max.y : bounds.min.y < view.yMin ? view.yMin-bounds.min.y : 0;
                list.StopMovement();
                var at = list.content.anchoredPosition;
                at.y = Mathf.Clamp(at.y+move,0,Mathf.Max(0,list.content.rect.height-view.height));
                list.content.anchoredPosition = at;
            };
        }

        private TMP_Text Caption(Transform parent, SpikeItem item, float size, Color color)
        {
            var label = Text(parent,item.Text,size,color);
            Place(item,label.rectTransform);
            if (item.Value != null) _refresh.Add(() => label.text = item.Value());
            return label;
        }

        private RectTransform Press(Transform parent, SpikeItem item)
        {
            bool main = item.Kind == SpikeKind.Primary, card = item.Kind == SpikeKind.Card;
            var node = Node(parent,item.Text);
            // Not on the button itself: a picture asks for the size of its corners and would make every button 47 points tall.
            var back = Picture(Behind(node,"Back"),_solid,main ? SpikeStyle.Fill : SpikeStyle.Soft,touch: true);
            var edge = Picture(Behind(node,"Line"),_outline,main ? SpikeStyle.Fill : SpikeStyle.Line);
            var button = node.gameObject.AddComponent<Button>();
            button.targetGraphic = back;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            var tint = button.colors;
            tint.disabledColor = Color.white;
            tint.pressedColor = new Color(.7f,.7f,.7f,1);
            tint.fadeDuration = 0;
            button.colors = tint;
            button.onClick.AddListener(() => item.Press?.Invoke());
            var fade = node.gameObject.AddComponent<CanvasGroup>();
            var share = Size(node,SpikeStyle.Target,main ? SpikeStyle.Main : card ? 64 : SpikeStyle.Target,0);
            var stack = Stack<VerticalLayoutGroup>(node,2,Inset(main ? 20 : 10,main ? 20 : 10,6,6),card ? TextAnchor.UpperLeft : TextAnchor.MiddleCenter);
            if (card)
            {
                Text(node,item.Detail,SpikeStyle.DetailSize,SpikeStyle.Muted);
                Size(Node(node,"Space"),-1,-1,-1,1);
                Text(node,item.Text,SpikeStyle.NameSize,SpikeStyle.Text);
            }
            else if (item.Kind == SpikeKind.Swatch)
            {
                stack.childForceExpandWidth = false;
                var dot = Node(node,"Dot");
                Picture(dot,_circle,item.Color);
                var size = Size(dot,24,24);
                size.preferredWidth = size.preferredHeight = 24;
            }
            else
            {
                var label = Text(node,item.Text,SpikeStyle.ButtonSize,main ? Color.white : SpikeStyle.Text,TextAlignmentOptions.Center);
                // A row shrinks its children down to this; without it a word breaks in the middle.
                share.minWidth = Mathf.Max(SpikeStyle.Target,label.GetPreferredValues(item.Text).x+(main ? 41 : 21));
                if (item.Value != null) _refresh.Add(() => label.text = item.Value());
            }
            _refresh.Add(() =>
            {
                button.interactable = item.IsEnabled;
                fade.alpha = item.IsEnabled ? 1 : .45f;
                if (main) return;
                back.color = item.IsSelected ? SpikeStyle.Chosen : SpikeStyle.Soft;
                edge.color = item.IsSelected ? SpikeStyle.Accent : SpikeStyle.Line;
            });
            Place(item,node);
            return node;
        }

        private void Field(Transform parent, SpikeItem item)
        {
            var node = Node(parent,"Field");
            var back = Picture(node,_solid,SpikeStyle.Soft,touch: true);
            Size(node,-1,Mathf.Max(SpikeStyle.Target,SpikeStyle.FieldSize*_frame.Text*1.8f));
            var area = Node(node,"Area");
            Fill(area);
            area.offsetMin = new Vector2(12,0); area.offsetMax = new Vector2(-12,0);
            area.gameObject.AddComponent<RectMask2D>();
            var text = Text(area,"",SpikeStyle.FieldSize,SpikeStyle.Text);
            Fill(text.rectTransform);
            text.textWrappingMode = TextWrappingModes.NoWrap;
            node.gameObject.SetActive(false);
            var input = node.gameObject.AddComponent<TMP_InputField>();
            input.targetGraphic = back;
            input.textViewport = area;
            input.textComponent = text;
            input.fontAsset = _font;
            input.pointSize = SpikeStyle.FieldSize*_frame.Text;
            input.characterLimit = 18;
            input.richText = false;
            input.customCaretColor = true;
            input.caretColor = SpikeStyle.Text;
            node.gameObject.SetActive(true);
            input.SetTextWithoutNotify(item.Value());
            input.onValueChanged.AddListener(value => item.Type(value));
            Place(item,node);
            item.Press = () => input.ActivateInputField();
        }

        // A vertical list that scrolls inside whatever height it gets.
        private RectTransform Scroller(RectTransform node)
        {
            _list = node.gameObject.AddComponent<ScrollRect>();
            // Without a picture a drag that starts between the controls would find nothing.
            Picture(node,null,Color.clear,touch: true);
            node.gameObject.AddComponent<RectMask2D>();
            var content = Node(node,"Content");
            content.anchorMin = new Vector2(0,1); content.anchorMax = Vector2.one; content.pivot = new Vector2(.5f,1);
            content.sizeDelta = Vector2.zero;
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            _list.viewport = node;
            _list.content = content;
            _list.horizontal = false;
            return content;
        }

        private void List(RectTransform view, SpikePage page)
        {
            Picture(view,null,SpikeStyle.Surface,touch: true);
            Stack<VerticalLayoutGroup>(view,0,new RectOffset(),TextAnchor.UpperLeft);
            float left = _frame.Left+SpikeStyle.Margin, right = _frame.Right+SpikeStyle.Margin;
            var top = Node(view,"Top");
            Stack<HorizontalLayoutGroup>(top,12,Inset(left,right,_frame.Top+SpikeStyle.Gap,SpikeStyle.Gap),TextAnchor.MiddleLeft);
            Size(Caption(top,page.Title,SpikeStyle.TitleSize,SpikeStyle.Text),0,-1,1);
            Press(top,page.Corner);

            var list = Node(view,"List");
            Size(list,-1,0,-1,1).preferredHeight = 0;
            var content = Scroller(list);
            Stack<VerticalLayoutGroup>(content,SpikeStyle.Gap,Inset(left,right,0,SpikeStyle.Gap),TextAnchor.UpperLeft);
            foreach (var section in page.Sections)
            {
                var heading = Node(content,"Heading");
                Stack<HorizontalLayoutGroup>(heading,12,Inset(0,0,10,0),TextAnchor.MiddleLeft);
                Size(Caption(heading,section.Items[0],SpikeStyle.HeadingSize,SpikeStyle.Text),0,-1,1);
                var note = Text(heading,section.Note,SpikeStyle.NoteSize,SpikeStyle.Muted,TextAlignmentOptions.Right);
                Size(note,0,-1,1);
                Rows(content,section);
            }

            var bottom = Node(view,"Bottom");
            Picture(bottom,null,SpikeStyle.Panel);
            Stack<HorizontalLayoutGroup>(bottom,12,Inset(left,right,SpikeStyle.Gap,_frame.Bottom+SpikeStyle.Gap),TextAnchor.MiddleLeft);
            Size(Caption(bottom,page.Footer[0],SpikeStyle.NoteSize,SpikeStyle.Muted),0,-1,1);
            Press(bottom,page.Footer[1]);
        }

        // Rows of equal columns. The first item of a section is its heading.
        private void Rows(RectTransform parent, SpikeSection section)
        {
            var body = new SpikeSection();
            foreach (var item in section.Items.Skip(1))
            {
                if (item.Kind == SpikeKind.Field) Field(parent,item);
                else body.Items.Add(item);
            }
            if (body.Items.Count == 0) return;
            int columns = _frame.Columns(body);
            RectTransform row = null;
            for (int i = 0; i < Mathf.CeilToInt(body.Items.Count/(float)columns)*columns; i++)
            {
                if (i%columns == 0)
                {
                    row = Node(parent,"Row");
                    Stack<HorizontalLayoutGroup>(row,SpikeStyle.Gap,new RectOffset(),TextAnchor.UpperLeft).childForceExpandHeight = true;
                }
                var cell = i < body.Items.Count ? Press(row,body.Items[i]) : Node(row,"Empty");
                var size = cell.GetComponent<LayoutElement>() ? cell.GetComponent<LayoutElement>() : cell.gameObject.AddComponent<LayoutElement>();
                // Equal shares, whatever the text would prefer.
                size.minWidth = 0; size.preferredWidth = 0; size.flexibleWidth = 1;
            }
        }

        private void Panel(RectTransform view, SpikePage page)
        {
            var panel = Node(view,"Panel");
            Picture(panel,_solid,new Color(SpikeStyle.Panel.r,SpikeStyle.Panel.g,SpikeStyle.Panel.b,.98f),touch: true);
            var content = Scroller(Node(panel,"List"));
            Fill(_list.viewport);
            Stack<VerticalLayoutGroup>(content,SpikeStyle.Gap,Inset(18,18,18,18),TextAnchor.UpperLeft);
            Caption(content,page.Title,SpikeStyle.TitleSize,SpikeStyle.Text);
            foreach (var section in page.Sections)
                foreach (var item in section.Items) Caption(content,item,SpikeStyle.ButtonSize,SpikeStyle.Muted);
            foreach (var item in page.Footer) Press(content,item);

            float width = Mathf.Min(420,_frame.Width-_frame.Left-_frame.Right-2*SpikeStyle.Margin);
            panel.anchorMin = panel.anchorMax = new Vector2(.5f,.5f);
            panel.anchoredPosition = new Vector2(_frame.Left-_frame.Right,_frame.Bottom-_frame.Top)/2;
            panel.sizeDelta = new Vector2(width,0);
            LayoutRebuilder.ForceRebuildLayoutImmediate(content);
            panel.sizeDelta = new Vector2(width,Mathf.Min(content.rect.height,_frame.Height-_frame.Top-_frame.Bottom-2*SpikeStyle.Gap));
        }

        private void Race(RectTransform view, SpikePage page)
        {
            var hud = Node(view,"HUD");
            Picture(hud,_solid,SpikeStyle.Glass);
            bool side = _frame.Landscape;
            if (side)
            {
                Stack<VerticalLayoutGroup>(hud,SpikeStyle.Gap,Inset(4,4,4,4),TextAnchor.UpperCenter,wide: false);
                hud.anchorMin = hud.anchorMax = hud.pivot = new Vector2(0,1);
                hud.anchoredPosition = new Vector2(_frame.Left+3,-_frame.Top-SpikeStyle.Gap);
                hud.gameObject.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            }
            else
            {
                Stack<HorizontalLayoutGroup>(hud,SpikeStyle.Gap,Inset(8,4,4,4),TextAnchor.MiddleLeft);
                hud.anchorMin = new Vector2(0,1); hud.anchorMax = Vector2.one; hud.pivot = new Vector2(.5f,1);
                hud.offsetMin = new Vector2(_frame.Left+3,0); hud.offsetMax = new Vector2(-_frame.Right-3,-_frame.Top-3);
                hud.gameObject.AddComponent<ContentSizeFitter>();
            }
            hud.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            TMP_Text Value(SpikeItem item)
            {
                var group = Node(hud,item.Text);
                Stack<VerticalLayoutGroup>(group,0,new RectOffset(),TextAnchor.UpperCenter);
                if (!side) Size(group,0,-1,1);
                Text(group,item.Text,SpikeStyle.DetailSize,SpikeStyle.Muted,TextAlignmentOptions.Center);
                Place(item,group);
                // The changing text has a canvas of its own, so that it does not rebuild the others.
                var own = Node(group,"Value");
                own.gameObject.AddComponent<Canvas>().overrideSorting = false;
                Stack<VerticalLayoutGroup>(own,0,new RectOffset(),TextAnchor.UpperCenter);
                return Text(own,"",SpikeStyle.ButtonSize,SpikeStyle.Text,TextAlignmentOptions.Center);
            }
            _time = Value(page.Footer[0]);
            _time.richText = true;
            _lap = Value(page.Footer[1]);
            _place = Value(page.Footer[2]);
            _shownLap = _shownPlace = _shownCountdown = -1;
            Press(hud,page.Corner);
            _countdown = Text(view,"",96,SpikeStyle.Text,TextAlignmentOptions.Center);
            Fill(_countdown.rectTransform);
            _thrust = new PadView(this,view,page.Footer[3],_frame.Points(_frame.Thrust),page.Paint);
            _hop = new PadView(this,view,page.Footer[4],_frame.Points(_frame.Hop),page.Paint);
        }

        // Where the clock's eight characters are among the spacing tags.
        private static int ClockIndex(int character)
        {
            const string clock = "<mspace=.58em>00<mspace=.3em>:<mspace=.58em>00<mspace=.3em>.<mspace=.58em>00";
            bool tag = false;
            for (int i = 0; i < clock.Length; i++)
            {
                if (clock[i] == '<') tag = true;
                else if (clock[i] == '>') tag = false;
                else if (!tag && character-- == 0) return i;
            }
            throw new ArgumentOutOfRangeException(nameof(character));
        }

        public void Draw(in SpikeHud hud)
        {
            SpikeText.Time(hud.Time,_digits);
            bool changed = _shownLap < 0;
            for (int i = 0; i < _digits.Length; i++)
            {
                changed |= _clock[ClockAt[i]] != _digits[i];
                _clock[ClockAt[i]] = _digits[i];
            }
            if (changed) _time.SetCharArray(_clock,0,_clock.Length);
            // These change a few times per race, so a new string is fine.
            if (_shownLap != hud.Lap) _lap.text = SpikeText.Of(_shownLap = hud.Lap,hud.Laps);
            if (_shownPlace != hud.Place) _place.text = SpikeText.Of(_shownPlace = hud.Place,hud.Cars);
            if (_shownCountdown != hud.Countdown) _countdown.text = (_shownCountdown = hud.Countdown) > 0 ? hud.Countdown.ToString() : "";
            _thrust.Draw(hud.Thrust);
            _hop.Draw(hud.Hop);
        }

        private sealed class PadView
        {
            private readonly RectTransform _pad;
            private readonly Image _charge, _face;
            private readonly TMP_Text _title, _status;
            private readonly Color _paint;
            private SpikeHud.Pad _shown = new SpikeHud.Pad { Charge = -1 };

            public PadView(CanvasScreen screen, RectTransform parent, SpikeItem item, Rect at, Color paint)
            {
                _paint = paint;
                _pad = Node(parent,item.Text);
                _pad.gameObject.AddComponent<Canvas>().overrideSorting = false;
                _pad.anchorMin = _pad.anchorMax = new Vector2(0,1);
                _pad.anchoredPosition = new Vector2(at.center.x,-at.center.y);
                _pad.sizeDelta = at.size;
                var track = Node(_pad,"Track");
                Fill(track);
                Picture(track,screen._ring,SpikeStyle.Track);
                var charge = Node(_pad,"Charge");
                Fill(charge);
                _charge = Picture(charge,screen._ring,paint);
                _charge.type = Image.Type.Filled;
                _charge.fillMethod = Image.FillMethod.Radial360;
                _charge.fillOrigin = (int)Image.Origin360.Top;
                _charge.fillClockwise = true;
                var face = Node(_pad,"Face");
                Fill(face,3);
                _face = Picture(face,screen._circle,paint);
                var stack = Stack<VerticalLayoutGroup>(face,0,new RectOffset(),TextAnchor.MiddleCenter);
                // The pads keep their size, so their text does too.
                _title = screen.Text(face,item.Text,SpikeStyle.HeadingSize,Color.white,TextAlignmentOptions.Center,scaled: false);
                _status = screen.Text(face,"",SpikeStyle.DetailSize,Color.white,TextAlignmentOptions.Center,scaled: false);
                screen.Place(item,_pad);
            }

            public void Draw(in SpikeHud.Pad pad)
            {
                bool first = _shown.Charge < 0;
                if (first || (pad.Charge >= 1) != (_shown.Charge >= 1))
                {
                    _face.color = pad.Charge >= 1 ? _paint : SpikeStyle.Dim(_paint);
                    _title.color = _status.color = SpikeStyle.Ink(_face.color);
                }
                if (first || pad.Held != _shown.Held) _pad.localScale = pad.Held ? new Vector3(.97f,.97f,1) : Vector3.one;
                if (!ReferenceEquals(pad.Status,_shown.Status)) _status.text = pad.Status;
                if (pad.Charge != _shown.Charge) _charge.fillAmount = pad.Charge;
                _shown = pad;
            }
        }
    }
}
