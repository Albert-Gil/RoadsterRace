using RoadsterRace.Game.Cameras;
using RoadsterRace.Runtime.Cameras;
using UnityEngine;
using UnityEngine.UIElements;

namespace RoadsterRace.Runtime.UI
{
    /// <summary>
    /// U3.3.23: where the number of every car stands on the screen, in points from the top left. Each is right behind its car, as on the web
    /// (src/ui/grid-labels.ts). Cars on the grid are closer together than numbers can be, so those move apart sideways, in the order of
    /// their cars; the line from a number to its car says which is whose (Q303 A). Nothing here allocates after the constructor.
    /// </summary>
    public sealed class CarNumbers
    {
        /// <summary>Of race time: so long several people see the numbers after the start (RACE_CHIP_SECONDS of the web).</summary>
        public const double Seconds = 2;
        /// <summary>Points from a car's tail to the edge of its number, so that a line fits between.</summary>
        private const float Behind = 7;
        // Numbers of one row push each other aside until all fit; 4 cars need about 30 rounds.
        private const int Rounds = 80;

        private readonly Vector2[] _place, _tail, _back;
        private readonly bool[] _shown;

        public CarNumbers(int cars, float text)
        {
            _place = new Vector2[cars];
            _tail = new Vector2[cars];
            _back = new Vector2[cars];
            _shown = new bool[cars];
            Radius = 14*Mathf.Min(text,1.2f);
        }

        public int Count => _place.Length;
        /// <summary>Of a number with its ring.</summary>
        public float Radius { get; }
        /// <summary>The middle of a car's number.</summary>
        public Vector2 this[int car] => _place[car];
        /// <summary>Where the line from the number ends.</summary>
        public Vector2 Tail(int car) => _tail[car];
        public bool Shown(int car) => _shown[car];

        /// <summary>Where a car is drawn now: its middle and the middle of its rear bumper. Call <see cref="Place"/> after the last one.</summary>
        public void Set(int car, Vector2 middle, Vector2 tail)
        {
            _shown[car] = true;
            _tail[car] = tail;
            // A car seen from its end has its number above it.
            _back[car] = (tail-middle).sqrMagnitude < 1e-6f ? Vector2.down : (tail-middle).normalized;
        }

        public void Hide(int car) => _shown[car] = false;

        /// <summary>Gives every shown number its place: behind its car, apart from the others and inside this rectangle.</summary>
        public void Place(Rect inside)
        {
            var back = Vector2.zero;
            for (int i = 0; i < Count; i++)
            {
                if (!_shown[i]) continue;
                back += _back[i];
                _place[i] = Within(inside,_tail[i]+_back[i]*(Radius+Behind));
            }
            // The row runs across the way the cars point.
            back = back.sqrMagnitude < 1e-6f ? Vector2.down : back.normalized;
            var across = new Vector2(-back.y,back.x);
            float apart = 2*Radius+2;
            for (int round = 0; round < Rounds; round++)
            {
                bool moved = false;
                for (int a = 0; a < Count; a++)
                    for (int b = a+1; b < Count; b++)
                    {
                        if (!_shown[a] || !_shown[b]) continue;
                        var between = _place[b]-_place[a];
                        // A little less than the push aims at, or the last hundredths would take all rounds.
                        if (between.sqrMagnitude >= (apart-.5f)*(apart-.5f)) continue;
                        float along = Vector2.Dot(between,across), deep = Vector2.Dot(between,back);
                        bool after = Vector2.Dot(_tail[b]-_tail[a],across) >= 0;
                        float need = Mathf.Sqrt(Mathf.Max(0,apart*apart-deep*deep))-(after ? along : -along);
                        var push = across*(after ? need/2 : -need/2);
                        _place[a] = Within(inside,_place[a]-push);
                        _place[b] = Within(inside,_place[b]+push);
                        moved = true;
                    }
                if (!moved) return;
            }
        }

        private Vector2 Within(Rect inside, Vector2 at) => new Vector2(
            Mathf.Clamp(at.x,inside.xMin+Radius,Mathf.Max(inside.xMin+Radius,inside.xMax-Radius)),
            Mathf.Clamp(at.y,inside.yMin+Radius,Mathf.Max(inside.yMin+Radius,inside.yMax-Radius)));

        /// <summary>
        /// The smallest move, sideways or up and down, that takes the parts of a box off everything that is taken and keeps them inside. Zero
        /// if they are clear already, or if there is no such place.
        /// </summary>
        public static Vector2 Aside(Rect[] box, Rect[] taken, Rect inside)
        {
            const float step = 2;
            for (float far = 0; far < Mathf.Max(inside.width,inside.height); far += step)
                foreach (var way in Ways)
                    if (Clear(box,way*far,taken,inside)) return way*far;
            return Vector2.zero;
        }

        private static readonly Vector2[] Ways = { Vector2.up,Vector2.down,Vector2.right,Vector2.left };

        private static bool Clear(Rect[] box, Vector2 move, Rect[] taken, Rect inside)
        {
            foreach (var part in box)
            {
                var r = new Rect(part.position+move,part.size);
                if (r.xMin < inside.xMin || r.xMax > inside.xMax || r.yMin < inside.yMin || r.yMax > inside.yMax) return false;
                foreach (var other in taken) if (r.Overlaps(other)) return false;
            }
            return true;
        }

        /// <summary>A place in the scene as the camera shows it, in points from the top left: now, or once it shows the whole course.</summary>
        public static Vector2 On(CourseCamera camera, Vector3 place, bool whole = false)
        {
            var frame = camera.View.Frame;
            var (x,y) = frame.Project(new Vec3(place.x,place.y,place.z),whole ? frame.Position(frame.Course) : camera.View.Position);
            return new Vector2((float)(x*camera.Area.Width),(float)((1-y)*camera.Area.Height));
        }
    }

    /// <summary>
    /// Draws the numbers in the paint of their cars. One layer over the course that is drawn again, and not an element for each that moves:
    /// a style must not change in a racing frame (TwoTone in RacePage.cs).
    /// </summary>
    internal sealed class NumberLayer : VisualElement
    {
        private static readonly string[] Digits = { "1","2","3","4" };
        // Half the width of what each digit of Barlow Condensed Bold Italic shows, from where its writing begins, and the middle of its
        // height below the top of the line; both per point of size, from the font file.
        private static readonly float[] Half = { .184f,.226f,.239f,.245f };
        private const float Middle = .65f;

        private readonly CarNumbers _numbers;
        private readonly Paint[] _paints;
        private bool _drawn;

        public NumberLayer(CarNumbers numbers, Paint[] paints)
        {
            _numbers = numbers;
            _paints = paints;
            pickingMode = PickingMode.Ignore;
            style.unityFontDefinition = Look.Display;
            this.Place(0,0,0,0);
            generateVisualContent += Paint;
        }

        /// <summary>The numbers have moved, came or went.</summary>
        public void Show(bool any)
        {
            if (any || _drawn) MarkDirtyRepaint();
            _drawn = any;
        }

        private void Paint(MeshGenerationContext context)
        {
            var pen = context.painter2D;
            float size = _numbers.Radius;
            // First all lines, so that none crosses a number.
            for (int i = 0; i < _numbers.Count; i++) if (_numbers.Shown(i)) Line(pen,i,4.5f,Look.Night);
            for (int i = 0; i < _numbers.Count; i++) if (_numbers.Shown(i)) Line(pen,i,2,Look.White);
            for (int i = 0; i < _numbers.Count; i++)
            {
                if (!_numbers.Shown(i)) continue;
                var at = _numbers[i];
                Draw.Circle(pen,at,size,Look.Night);
                Draw.Circle(pen,at,size-1.5f,Look.White);
                Draw.Circle(pen,at,size-3.5f,_paints[i].Color);
                float letter = size*1.3f;
                // The place is in points, as everything here, but the size in pixels.
                context.DrawText(Digits[i],at-new Vector2(Half[i],Middle)*letter,letter*scaledPixelsPerPoint,_paints[i].On);
            }
        }

        private void Line(Painter2D pen, int car, float width, Color color)
        {
            pen.BeginPath();
            pen.MoveTo(_numbers[car]);
            pen.LineTo(_numbers.Tail(car));
            pen.lineWidth = width;
            pen.lineCap = LineCap.Round;
            pen.strokeColor = color;
            pen.Stroke();
        }
    }
}
