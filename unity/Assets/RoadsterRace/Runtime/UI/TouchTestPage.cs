using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using Phase = UnityEngine.InputSystem.TouchPhase;

namespace RoadsterRace.Runtime.UI
{
    /// <summary>The touch test: four corners that count their touches. A touch stays with the corner where it began, wherever it moves.</summary>
    public sealed class TouchTestPage : Page
    {
        private readonly Dictionary<int,int> _owners = new Dictionary<int,int>();
        private readonly int[] _held = new int[4], _presses = new int[4], _cancels = new int[4];
        private readonly VisualElement[] _pads = new VisualElement[4];
        private readonly Label[] _states = new Label[4], _counts = new Label[4];
        // Seats run counterclockwise from the bottom left.
        private static readonly int[] Order = { 3,2,0,1 };

        public override string Name => "touch-test";
        public int Held(int player) => _held[player];
        public int Presses(int player) => _presses[player];
        public int Cancels(int player) => _cancels[player];

        protected override void Build()
        {
            Inside(false,F.Short ? 8 : F.Landscape ? 12 : 20);
            var head = Head(Safe);
            Band(head,"Touch test",null,App.Back,"Back to settings");
            HomeButton(head);
            var help = Paragraph(Safe,"Press together. Slide away. Each touch stays with its own corner.",15,Look.Muted);
            help.style.flexShrink = 0;
            Item(UiKind.Text,help,help.text);
            var grid = Box(Safe,false,8);
            grid.Fill();
            for (int line = 0; line < 2; line++)
            {
                var row = Box(grid,true,8);
                row.Fill();
                for (int side = 0; side < 2; side++) Pad(row,Order[line*2+side]);
            }
            Plate(Safe,"Reset counts","Reset counts",Reset,F.Short ? 44 : 48,F.Grown(15),false).style.flexShrink = 0;
            Count();
        }

        private void Pad(VisualElement parent, int player)
        {
            var paint = Paint.All[new[] { 0,2,3,4 }[player]];
            var pad = new Shape((pen,r) =>
            {
                Draw.Fill(pen,_held[player] > 0 ? paint.Color : Look.Mix(Look.Night,paint.Color,.42f),Draw.Slanted(r,12));
            });
            parent.Add(pad);
            pad.Fill();
            pad.Centred();
            // The players at the far side read it from there.
            if (player >= 2) pad.style.rotate = new Rotate(180);
            _pads[player] = pad;
            Display(pad,"Player " + (player+1),F.Grown(F.Short ? 24 : 28));
            _states[player] = Caption(pad,"",Look.Text);
            _counts[player] = Caption(pad,"",Look.Text);
            Item(UiKind.Pad,pad,"Player " + (player+1) + " touch pad",() => { _presses[player]++; Count(); },() => _states[player].text + ", " + _counts[player].text);
        }

        private void Reset()
        {
            for (int i = 0; i < 4; i++) _presses[i] = _cancels[i] = 0;
            Count();
        }

        private void Count()
        {
            for (int i = 0; i < 4; i++)
            {
                var paint = Paint.All[new[] { 0,2,3,4 }[i]];
                _states[i].text = _held[i] == 0 ? "Ready" : _held[i] == 1 ? "1 touch held" : _held[i] + " touches held";
                _counts[i].text = _presses[i] + (_presses[i] == 1 ? " press · " : " presses · ") + _cancels[i] + (_cancels[i] == 1 ? " cancel" : " cancels");
                foreach (var child in _pads[i].Children()) child.style.color = _held[i] > 0 ? paint.On : Look.Text;
                _pads[i].MarkDirtyRepaint();
            }
        }

        public override void Receive(int id, Phase phase, double time, Vector2 position)
        {
            if (phase == Phase.Began)
            {
                for (int i = 0; i < 4; i++)
                {
                    if (!F.Pixels(_pads[i].worldBound).Contains(position) || _owners.ContainsKey(id)) continue;
                    _owners.Add(id,i);
                    _held[i]++;
                    _presses[i]++;
                }
            }
            else if (phase == Phase.Ended || phase == Phase.Canceled)
            {
                if (!_owners.TryGetValue(id,out int player)) return;
                _owners.Remove(id);
                _held[player]--;
                if (phase == Phase.Canceled) _cancels[player]++;
            }
            else return;
            Count();
        }

        public override void Release()
        {
            foreach (int player in _owners.Values) { _held[player]--; _cancels[player]++; }
            _owners.Clear();
        }
    }
}
