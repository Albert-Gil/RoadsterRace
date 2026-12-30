using System;
using System.Collections.Generic;
using System.Linq;
using RoadsterRace.Core.Route;
using RoadsterRace.Core.Track;
using RoadsterRace.Core.Vehicle;
using RoadsterRace.Game.Flow;
using RoadsterRace.Game.Session;
using UnityEngine;
using UnityEngine.UIElements;
using Phase = UnityEngine.InputSystem.TouchPhase;

namespace RoadsterRace.Runtime.UI
{
    /// <summary>
    /// UX-14.1: drawing the line, and its preview. The circuit fills the screen; the rail holds the driver's number and the tools. The
    /// tools for drawing by sector stand on the opposite side, where the race has its times; the choice before the first line is in the rail.
    /// </summary>
    public sealed class DrawingPage : Page
    {
        private VisualElement _marks, _notice;
        private string _shown;
        private bool Preview => App.Shown == GamePhase.Preview;
        private DrawingTurn Turn => App.Drawing;
        private bool Learning => App.Mode == GameMode.Tutorial;

        public override string Name => Preview ? "preview" : "drawing";
        public override bool Covers => false;

        protected override void Build()
        {
            _marks = Put(View,new Shape(Marks));
            _marks.Place(0,0,0,0);
            Inside();
            bool land = F.Landscape;
            // Screen readers start with where the player is.
            var title = Box(Safe);
            title.Place(0,0,null,null);
            title.style.width = title.style.height = 1;
            Item(UiKind.Header,title,Preview ? "Your line is ready" : "Draw your line");

            _notice = Box(Safe);
            // Sideways the start box is at the bottom left, so a message about the start goes to the top.
            if (!land) _notice.Place(0,null,0,76);
            else
            {
                if (Preview) _notice.Place(0,null,null,0); else _notice.Place(Turn?.Sectors is { Overview: false } ? 90 : 0,0,null,null);
                _notice.style.width = 330;
            }
            Tell();

            if (Learning && _shown == null && Turn != null && !Turn.Checking && !Turn.Session.Pointer.HasValue) Card(Preview ? Coach.Preview : Coach.Draw);

            var rail = Box(Safe,!land,8);
            if (land) rail.Place(null,0,0,0); else rail.Place(0,null,0,0);
            rail.Centred();
            int seat = App.Turns.Turn;
            var paint = App.Racers[seat].Paint;
            var chip = Chip(rail,seat+1,paint,42,36,24);
            if (App.Turns.Humans > 1) Item(UiKind.Text,chip,App.Racers[seat].Name + ", player " + (seat+1) + " of " + App.Turns.Humans);
            var tools = Tools(rail,!land);
            var view = Turn?.Sectors;
            if (view is { Overview: true })
            {
                Tool(tools,"draw","Sectors","Start sector 1",Turn.StartSectors,true,null,land ? 78 : 92,16);
                Tool(tools,"lap","Whole lap","Draw whole circuit",Turn.ChooseWhole,false,null,land ? 78 : 70);
            }
            else
            {
                bool several = App.Turns.Humans > 1;
                if (Preview) Tool(tools,"flag",several ? "Lock in" : "Race",several ? "Lock in my line" : "Race this line",App.RaceThisLine,true,() => Turn != null && !App.Race.Preparing);
                if (Learning && !Preview) Tool(tools,"example","Example","Show an example line",Turn == null ? (Action)null : Turn.Example,false,() => Turn != null && !Turn.Checking,60);
                Tool(tools,"restart","Redraw",Preview ? "Redraw" : "Start again",App.BeginDrawing);
            }
            if (App.AsksBeforeLeaving || Learning) Tool(tools,"home","Exit",Learning ? "Leave tutorial" : "Leave tournament",App.GoHome);
            else
            {
                Tool(tools,"setup","Setup","Race setup",App.GoSetup);
                Tool(tools,"home","Home","Home",App.GoHome);
            }

            if (!view.HasValue || view.Value.Overview) return;
            var place = Box(Safe);
            if (land) place.Place(0,0,null,0); else place.Place(0,0,0,null);
            place.Centred();
            var sectors = Tools(place,!land);
            var count = Box(sectors);
            count.style.width = 62;
            count.Centred();
            Caption(count,"Sector",null,Look.Caption,1);
            Display(count,view.Value.Index+1 + "/" + view.Value.Total,22);
            Item(UiKind.Text,count,"Sector " + (view.Value.Index+1) + " of " + view.Value.Total);
            Func<bool> resting = () => !Turn.Session.Pointer.HasValue;
            if (view.Value.Index > 0) Tool(sectors,"back","Previous","Edit previous sector",() => App.Edit(t => t.Redraw(t.Session.SectorIndex-1)),false,resting,62);
            if (!view.Value.Continuing) return;
            Tool(sectors,"restart","Retry","Restart this sector",() => App.Edit(t => t.Redraw(t.Session.SectorIndex)),false,resting,62);
            if (view.Value.CanUndo) Tool(sectors,"undo","Undo","Undo the last stroke",() => App.Edit(t => t.Undo()),false,resting,62);
        }

        /// <summary>What to do now, in the place of the messages. It goes when the finger lands, so it never covers a line being drawn.</summary>
        private void Card(Coach coach)
        {
            float most = F.Short ? 1.15f : 1.25f;
            _notice.style.backgroundColor = Look.Dark(.88f);
            _notice.Border(0,Color.clear,6);
            _notice.Padded(12,14);
            Display(_notice,coach.Title,F.Grown(26,most));
            var body = Paragraph(_notice,coach.Body,F.Grown(15,most)/F.Text);
            body.style.marginTop = 4;
            Item(UiKind.Text,_notice,coach.Spoken);
        }

        private VisualElement Tools(VisualElement parent, bool across)
        {
            var tools = Box(parent,across,2);
            tools.style.backgroundColor = Look.Dark(.88f);
            tools.Border(0,Color.clear,6);
            tools.Padded(4,4);
            tools.style.alignItems = Align.Center;
            return tools;
        }

        private void Tool(VisualElement parent, string icon, string text, string spoken, Action press, bool go = false, Func<bool> enabled = null, float width = 56, float size = Look.Caption)
        {
            var tool = Pressable(parent,spoken,press,(p,pen,r) =>
            {
                if (go || p.Held) Draw.Rounded(pen,r,4,!p.enabledSelf ? Look.Off : go ? p.Held ? Look.RedDeep : Look.Red : Look.SteelHigh);
            },null,enabled);
            tool.style.width = width;
            tool.style.height = 52;
            tool.style.flexShrink = 0;
            tool.Centred();
            var mark = Icon(tool,icon,22);
            var label = Display(tool,text,size);
            label.style.marginTop = 4;
            tool.Changed = () => label.style.color = mark.style.unityBackgroundImageTintColor = tool.enabledSelf ? Look.Text : Look.OffText;
        }

        private void Tell()
        {
            _shown = Turn?.Message;
            _notice.Clear();
            if (_shown != null) Notice(_notice,_shown);
        }

        public override void Receive(int id, Phase phase, double time, Vector2 position)
        {
            if (Preview || Turn == null || phase == Phase.Began && Covered(position)) return;
            Turn.Receive(id,phase,time,position,position/F.Scale);
        }

        public override void Release() => Turn?.Cancel();

        public override void Update()
        {
            if (_shown != Turn?.Message) { App.Repaint(); return; }
            _marks.MarkDirtyRepaint();
        }

        // ---- What is drawn over the course

        private Vector2 On(TrackPoint point)
        {
            var (x,y) = App.Circuit.Camera.Project(point);
            return new Vector2((float)x,F.Height-(float)y);
        }

        private void Marks(Painter2D pen, Rect r)
        {
            if (App.Circuit?.Camera.View == null || Turn == null) return;
            var session = Turn.Session;
            float pulse = App.Calm ? .5f : .5f+.5f*Mathf.Sin(Time.unscaledTime*4);
            Color start = Look.Hex(0x56f29d);
            if (Preview)
            {
                var hazards = Turn.Route.Hazards;
                if (hazards != null && hazards.Count > 0)
                {
                    var stretch = Turn.Route.Points.Where(p => p.Distance >= hazards[0].From && p.Distance <= hazards[0].To).Select(p => On(p.Point)).ToArray();
                    if (stretch.Length > 1) Line(pen,stretch,Look.Red,6);
                    Ring(pen,On(RouteSampler.Sample(Turn.Route,hazards[0].From).Point),Look.Red,pulse);
                }
                foreach (var ramp in Turn.Ramps) Ring(pen,On(ramp.Point),Look.Gold,pulse);
                return;
            }
            if (Turn.Fault.HasValue) Ring(pen,On(Turn.Fault.Value),Look.Red,pulse);
            if (session.Pointer.HasValue || session.Overview || Turn.Checking) return;
            if (session.CanContinue)
            {
                var end = On(session.Samples[session.Samples.Count-1].Point);
                Draw.Circle(pen,end,20+4*pulse,new Color(start.r,start.g,start.b,.35f),start,3);
                Draw.Circle(pen,end,7,Color.white);
                return;
            }
            // Left back, left front, right back, right front.
            var box = App.Circuit.Drawing.StartBox().Select(On).ToArray();
            Draw.Fill(pen,new Color(start.r,start.g,start.b,.12f+.14f*pulse),box[0],box[1],box[3],box[2]);
            Line(pen,new[] { box[0],box[1],box[3],box[2],box[0],box[1] },start,2.5f);
            Vector2 back = (box[0]+box[2])/2, along = (box[1]+box[3])/2-back, side = (box[2]-box[0])*.13f;
            for (int i = 0; i < 3; i++)
            {
                var tip = back+along*(.34f+.24f*i);
                Line(pen,new[] { tip-along*.13f-side,tip,tip-along*.13f+side },new Color(1,1,1,.65f+.35f*pulse),4);
            }
        }

        private static void Line(Painter2D pen, IReadOnlyList<Vector2> points, Color color, float width)
        {
            pen.lineCap = LineCap.Round;
            pen.lineJoin = LineJoin.Round;
            pen.lineWidth = width;
            pen.strokeColor = color;
            pen.BeginPath();
            pen.MoveTo(points[0]);
            for (int i = 1; i < points.Count; i++) pen.LineTo(points[i]);
            pen.Stroke();
        }

        private static void Ring(Painter2D pen, Vector2 at, Color color, float pulse)
        {
            Draw.Circle(pen,at,16+3*pulse,null,Color.white,6);
            Draw.Circle(pen,at,16+3*pulse,null,color,3.5f);
        }
    }
}
