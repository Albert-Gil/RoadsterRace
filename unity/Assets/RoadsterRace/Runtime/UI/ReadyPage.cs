using System.Collections.Generic;
using RoadsterRace.Core.Host;
using UnityEngine;
using UnityEngine.UIElements;
using Phase = UnityEngine.InputSystem.TouchPhase;

namespace RoadsterRace.Runtime.UI
{
    /// <summary>
    /// UX-14.8 "Take your corner": every driver taps the pad in his corner, where Thrust is during the race. The race starts when all are
    /// ready. One driver alone never comes here, as on the web.
    /// </summary>
    public sealed class ReadyPage : TurnPage
    {
        private readonly List<Shape> _pads = new List<Shape>();

        public override string Name => "ready";
        public override bool Covers => false;

        protected override void Build()
        {
            _pads.Clear();
            bool land = F.Landscape;
            var racers = App.Racers;
            int people = App.Turns.Humans;
            View.style.backgroundColor = Look.Dark(.45f);
            Inside();
            Safe.style.justifyContent = Justify.Center;
            var card = Box(Safe,false,10);
            card.style.backgroundColor = Look.Panel;
            card.Border(0,Color.clear,6);
            card.Padded(14,14);
            if (land)
            {
                card.style.width = Mathf.Min(440,F.Width-F.Left-F.Right-156);
                card.style.alignSelf = Align.Center;
            }
            StageBar(card,1);
            var top = Box(card,true,8);
            top.style.justifyContent = Justify.SpaceBetween;
            top.style.alignItems = Align.Center;
            var title = Display(top,"Take your corner.",F.Grown(30,1.1f));
            Item(UiKind.Header,title,"Take your corner");
            HomeButton(top);
            const string line = "Tap your numbered pad. Cars pass through each other for the first 3 s.";
            Item(UiKind.Text,Paragraph(card,line,Look.Body,Look.Soft),line);

            for (int row = 0; row < people; row += 2)
            {
                var names = Box(card,true);
                for (int seat = row; seat < row+2; seat++)
                {
                    var name = Box(names,true,7);
                    name.Fill();
                    name.style.height = F.Large && F.Short ? 34 : 40;
                    name.style.alignItems = Align.Center;
                    name.style.paddingLeft = name.style.paddingRight = 8;
                    if (seat >= people) continue;
                    Chip(name,seat+1,racers[seat].Paint);
                    Write(name,racers[seat].Name,F.Grown(Look.Body,1.25f)).Cut();
                    var tick = Icon(name,"check",18);
                    tick.style.marginLeft = StyleKeyword.Auto;
                    int driver = seat;
                    OnRefresh(() => tick.style.visibility = App.Turns.IsReady(driver) ? Visibility.Visible : Visibility.Hidden);
                }
            }
            var actions = Box(card,true,5-44*Look.Slant);
            Plate(actions,"New lines","New lines",App.BeginDrawing,44,F.Grown(Look.Body,1.25f),false).Fill();
            // The choices of race setup are made for the whole tournament.
            if (!App.AsksBeforeLeaving) Plate(actions,"Setup","Race setup",App.GoSetup,44,F.Grown(Look.Body,1.25f),false).Fill();
            for (int seat = 0; seat < people; seat++) Pad(seat,people,racers[seat]);
        }

        private void Pad(int seat, int people, Racer racer)
        {
            var paint = racer.Paint;
            Color waiting = Look.Mix(Look.Night,paint.Color,.42f);
            bool Ready() => App.Turns.IsReady(seat);
            var pad = new Shape((pen,r) => Draw.Circle(pen,r.center,r.width/2-1.5f,Ready() ? paint.Color : waiting,Color.white,3));
            View.Add(pad);
            pad.Centred();
            PadView.Stand(pad,F,seat,people,Ability.Thrust);
            var number = Write(pad,"P" + (seat+1),13,null,1);
            var word = Display(pad,"Tap",17);
            word.style.marginTop = 2;
            var tick = Icon(pad,"check",15);
            OnRefresh(() =>
            {
                bool ready = Ready();
                word.text = ready ? "READY" : "TAP";
                number.style.color = word.style.color = tick.style.unityBackgroundImageTintColor = ready ? paint.On : Color.white;
                tick.style.display = ready ? DisplayStyle.Flex : DisplayStyle.None;
                pad.MarkDirtyRepaint();
            });
            _pads.Add(pad);
            Item(UiKind.Pad,pad,"Player " + (seat+1) + ", " + racer.Name,() => App.GetReady(seat),() => Ready() ? "ready" : "tap when ready",Ready);
        }

        /// <summary>A pad counts when the finger lands, like Thrust in the race.</summary>
        public override void Receive(int id, Phase phase, double time, Vector2 position)
        {
            if (phase != Phase.Began) return;
            for (int seat = 0; seat < _pads.Count; seat++)
            {
                var pad = F.Pixels(_pads[seat].worldBound);
                if ((position-pad.center).magnitude <= pad.width/2) { App.GetReady(seat); return; }
            }
        }
    }
}
