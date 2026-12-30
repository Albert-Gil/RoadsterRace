using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace RoadsterRace.Runtime.UI
{
    /// <summary>Drawing with UI Toolkit's painter: the slanted plate is the one shape of the app.</summary>
    internal static class Draw
    {
        private static readonly float Shear = Mathf.Tan(46*Mathf.Deg2Rad);

        public static void Path(Painter2D pen, params Vector2[] points)
        {
            pen.BeginPath();
            pen.MoveTo(points[0]);
            for (int i = 1; i < points.Length; i++) pen.LineTo(points[i]);
            pen.ClosePath();
        }

        public static void Fill(Painter2D pen, Color color, params Vector2[] points)
        {
            Path(pen,points);
            pen.fillColor = color;
            pen.Fill();
        }

        public static void Fill(Painter2D pen, Rect r, Color color) => Fill(pen,color,r.min,new Vector2(r.xMax,r.yMin),r.max,new Vector2(r.xMin,r.yMax));

        public static Vector2[] Slanted(Rect r, float slant) => new[]
        {
            new Vector2(r.xMin+slant,r.yMin), new Vector2(r.xMax,r.yMin), new Vector2(r.xMax-slant,r.yMax), new Vector2(r.xMin,r.yMax),
        };

        /// <summary>Stops from top to bottom, or from left to right.</summary>
        public static void Shade(Painter2D pen, Vector2[] shape, Vector2 from, Vector2 to, params (float At, Color Color)[] stops)
        {
            var colors = new GradientColorKey[stops.Length];
            var alphas = new GradientAlphaKey[stops.Length];
            for (int i = 0; i < stops.Length; i++)
            {
                colors[i] = new GradientColorKey(stops[i].Color,stops[i].At);
                alphas[i] = new GradientAlphaKey(stops[i].Color.a,stops[i].At);
            }
            var gradient = new Gradient();
            gradient.SetKeys(colors,alphas);
            Path(pen,shape);
            pen.fillGradient = FillGradient.MakeLinearGradient(gradient,from,to,AddressMode.Clamp);
            pen.Fill();
        }

        public static void Shade(Painter2D pen, Rect r, bool across, params (float At, Color Color)[] stops) =>
            Shade(pen,Slanted(r,0),r.min,across ? new Vector2(r.xMax,r.yMin) : new Vector2(r.xMin,r.yMax),stops);

        /// <summary>The colour of a paint with the logo's two slanted strips of light.</summary>
        public static void Studio(Painter2D pen, Rect r, Vector2[] shape, Color top, Color low, float strength)
        {
            Shade(pen,shape,r.min,new Vector2(r.xMin,r.yMax),(0,top),(1,low));
            // linear-gradient(102deg): the strips lean like the plates.
            float lean = r.height*Look.Slant;
            foreach (var (from,to) in new[] { (.58f,.66f), (.70f,.73f) })
            {
                float a = r.xMin+r.width*from, b = r.xMin+r.width*to;
                Fill(pen,Look.Light(strength,.3f),new Vector2(a+lean/2,r.yMin),new Vector2(b+lean/2,r.yMin),new Vector2(b-lean/2,r.yMax),new Vector2(a-lean/2,r.yMax));
            }
        }

        /// <summary>The start line's floor: dark ground and three rows of slanted checks.</summary>
        public static void Floor(Painter2D pen, Rect r, float checksAt)
        {
            Shade(pen,r,false,(0,Look.Hex(0x0a0f15)),(.4f,Look.Steel),(.96f,Look.Night),(1,Look.Night));
            const float wide = 24, high = 12;
            Color white = Look.Hex(0xeef0f2), dark = Look.Hex(0x10171f);
            float top = r.yMin+checksAt;
            for (int row = 0; row < 3; row++)
            {
                float y = top+row*high, end = Mathf.Min(r.yMax,y+high);
                if (y >= end) break;
                float shift = -(y-top)*Shear, next = -(end-top)*Shear;
                for (int i = -1; i*wide < r.width+3*high*Shear+wide; i++)
                {
                    float x = r.xMin+i*wide;
                    Vector2 a = new Vector2(x+shift,y), b = new Vector2(x+wide+shift,y), c = new Vector2(x+wide+next,end), d = new Vector2(x+next,end);
                    if (b.x < r.xMin-40 || a.x > r.xMax+40) continue;
                    Fill(pen,((i+row)&1) == 0 ? white : dark,a,b,c,d);
                }
            }
        }

        public static void Ellipse(Painter2D pen, Vector2 center, float wide, float high, Color color)
        {
            const int steps = 28;
            pen.BeginPath();
            for (int i = 0; i < steps; i++)
            {
                float a = i*2*Mathf.PI/steps;
                var p = center+new Vector2(Mathf.Cos(a)*wide,Mathf.Sin(a)*high);
                if (i == 0) pen.MoveTo(p); else pen.LineTo(p);
            }
            pen.ClosePath();
            pen.fillColor = color;
            pen.Fill();
        }

        public static void Rounded(Painter2D pen, Rect r, float radius, Color color)
        {
            pen.BeginPath();
            pen.MoveTo(new Vector2(r.xMin+radius,r.yMin));
            pen.ArcTo(new Vector2(r.xMax,r.yMin),r.max,radius);
            pen.ArcTo(r.max,new Vector2(r.xMin,r.yMax),radius);
            pen.ArcTo(new Vector2(r.xMin,r.yMax),r.min,radius);
            pen.ArcTo(r.min,new Vector2(r.xMax,r.yMin),radius);
            pen.ClosePath();
            pen.fillColor = color;
            pen.Fill();
        }

        public static void Circle(Painter2D pen, Vector2 center, float radius, Color? fill, Color? edge = null, float width = 2)
        {
            pen.BeginPath();
            pen.Arc(center,radius,0,360);
            if (fill.HasValue) { pen.fillColor = fill.Value; pen.Fill(); }
            if (!edge.HasValue) return;
            pen.lineWidth = width;
            pen.strokeColor = edge.Value;
            pen.Stroke();
        }
    }

    /// <summary>An element that draws itself.</summary>
    internal class Shape : VisualElement
    {
        private readonly Action<Painter2D,Rect> _draw;

        public Shape(Action<Painter2D,Rect> draw)
        {
            _draw = draw;
            pickingMode = PickingMode.Ignore;
            generateVisualContent += context =>
            {
                var r = contentRect;
                if (r.width >= 1 && r.height >= 1) _draw(context.painter2D,new Rect(0,0,layout.width,layout.height));
            };
        }
    }

    /// <summary>A picture that fills its place; what does not fit is cut on both sides of the focus (0 to 1, from the top left).</summary>
    internal sealed class Picture : VisualElement
    {
        private readonly Texture2D _texture;
        private readonly Vector2 _focus;
        private readonly float _slant;

        public Picture(Texture2D texture, float x = .5f, float y = .5f, float slant = 0)
        {
            _texture = texture;
            _slant = slant;
            _focus = new Vector2(x,y);
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Fill;
        }

        private void Fill(MeshGenerationContext context)
        {
            var r = contentRect;
            if (!_texture || r.width < 1 || r.height < 1) return;
            float scale = Mathf.Max(r.width/_texture.width,r.height/_texture.height);
            float wide = r.width/(scale*_texture.width), high = r.height/(scale*_texture.height);
            float u = (1-wide)*_focus.x, v = (1-high)*(1-_focus.y);
            var mesh = context.Allocate(4,6,_texture);
            Rect part = mesh.uvRegion;
            Vertex At(float x, float y, float s, float t) => new Vertex
            {
                position = new Vector3(x,y,Vertex.nearZ), tint = Color.white, uv = new Vector2(part.x+s*part.width,part.y+t*part.height),
            };
            float lean = _slant/r.width*wide;
            mesh.SetAllVertices(new[] { At(r.xMin,r.yMax,u,v), At(r.xMin+_slant,r.yMin,u+lean,v+high), At(r.xMax,r.yMin,u+wide,v+high), At(r.xMax-_slant,r.yMax,u+wide-lean,v) });
            mesh.SetAllIndices(new ushort[] { 0,1,2,2,3,0 });
        }
    }

    /// <summary>
    /// A control: a button without Unity's looks that draws its own shape. The keyboard's focus ring shows only while keys are used,
    /// so that a touch never leaves one behind. The page hands it its touches, see <see cref="Page.Touch"/>.
    /// </summary>
    internal sealed class Press : Button
    {
        private static bool _keys;
        private readonly Action<Press,Painter2D,Rect> _draw;
        private bool _on;

        public readonly Action Pressed;
        /// <summary>A finger is on it.</summary>
        public bool Held { get; private set; }
        /// <summary>Chosen.</summary>
        public bool On
        {
            get => _on;
            set { if (_on == value) return; _on = value; Changed?.Invoke(); MarkDirtyRepaint(); }
        }
        /// <summary>The choice, the availability or the finger changed: recolour the content.</summary>
        public Action Changed;

        public Press(Action press, Action<Press,Painter2D,Rect> draw)
        {
            Pressed = press;
            _draw = draw;
            // Unity's own would press it a second time.
            clickable = null;
            ClearClassList();
            AddToClassList("press");
            RegisterCallback<PointerDownEvent>(_ => _keys = false,TrickleDown.TrickleDown);
            RegisterCallback<NavigationSubmitEvent>(_ => press());
            RegisterCallback<NavigationMoveEvent>(_ => _keys = true,TrickleDown.TrickleDown);
            RegisterCallback<FocusEvent>(_ => MarkDirtyRepaint());
            RegisterCallback<BlurEvent>(_ => MarkDirtyRepaint());
            generateVisualContent += context =>
            {
                var r = new Rect(0,0,layout.width,layout.height);
                if (r.width < 1 || r.height < 1) return;
                var pen = context.painter2D;
                _draw?.Invoke(this,pen,r);
                if (!_keys || focusController?.focusedElement != this) return;
                pen.lineWidth = 2;
                pen.strokeColor = Color.white;
                Draw.Path(pen,Draw.Slanted(new Rect(r.x-4,r.y-4,r.width+8,r.height+8),0));
                pen.Stroke();
            };
        }

        public void Hold(bool held)
        {
            if (Held == held) return;
            Held = held;
            Changed?.Invoke();
            MarkDirtyRepaint();
        }

        public void Enable(bool enabled)
        {
            if (enabledSelf == enabled) return;
            SetEnabled(enabled);
            Changed?.Invoke();
            MarkDirtyRepaint();
        }
    }

    /// <summary>
    /// One label per character. A label needs a string for its text, so a running clock in one label would create one per frame. In a
    /// running clock every character keeps its place; a time that stands still, or is not there, takes the room of its characters.
    /// </summary>
    internal sealed class Digits : VisualElement
    {
        private static readonly string[] Characters = Make();
        private readonly Label[] _cells = new Label[8];
        private readonly char[] _text = new char[8], _shown = new char[8];

        private static string[] Make()
        {
            var made = new string[':'-'.'+1];
            for (int i = 0; i < made.Length; i++) made[i] = ((char)('.'+i)).ToString();
            return made;
        }

        public Digits(float size, bool running = true)
        {
            pickingMode = PickingMode.Ignore;
            style.flexDirection = FlexDirection.Row;
            style.height = size;
            for (int i = 0; i < _cells.Length; i++)
            {
                Add(_cells[i] = new Label { pickingMode = PickingMode.Ignore, enableRichText = false });
                _cells[i].style.unityFontDefinition = Look.Display;
                _cells[i].style.fontSize = size;
                if (running) _cells[i].style.width = size*(i == 2 || i == 5 ? .24f : .46f);
                _cells[i].style.unityTextAlign = TextAnchor.MiddleCenter;
            }
        }

        public void Set(double seconds)
        {
            Words.Time(seconds,_text);
            for (int i = 0; i < _cells.Length; i++)
                if (_text[i] != _shown[i]) _cells[i].text = Characters[(_shown[i] = _text[i])-'.'];
        }

        public void Clear()
        {
            for (int i = 0; i < _cells.Length; i++)
            {
                if (_shown[i] == default) continue;
                _shown[i] = default;
                _cells[i].text = "";
            }
        }
    }
}
