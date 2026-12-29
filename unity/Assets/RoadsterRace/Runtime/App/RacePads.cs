using System;
using RoadsterRace.Core.Host;
using UnityEngine;
using Phase = UnityEngine.InputSystem.TouchPhase;

namespace RoadsterRace.Runtime.App
{
    /// <summary>
    /// U3.1.5: one person's Thrust and Hop pads. The UI only draws them and says where they are; the touches come from
    /// <see cref="TouchInput"/>, so that no press arrives twice (ADR-0012). A contact gets a pad only where it begins and keeps
    /// it until it is lifted or canceled, and each pad belongs to one contact, so two thumbs never disturb each other.
    /// </summary>
    public sealed class RacePads
    {
        private const int Free = int.MinValue;
        private readonly Rect[] _pads = new Rect[2];
        private readonly int[] _owners = { Free,Free };

        /// <summary>The pad's square in screen pixels from the bottom left; only the circle inside it counts.</summary>
        public Rect this[Ability ability] => _pads[(int)ability];

        /// <summary>A finger landed on a pad, whether or not the car can use it now.</summary>
        public event Action<Ability> Pressed;

        public bool Held(Ability ability) => _owners[(int)ability] != Free;
        /// <summary>This contact holds one of the two pads.</summary>
        public bool Owns(int id) => _owners[0] == id || _owners[1] == id;

        /// <summary>Call it as often as the layout may have changed. A pad that moved lets go of its contact.</summary>
        public void Place(Ability ability, Rect square)
        {
            if (_pads[(int)ability] == square) return;
            _pads[(int)ability] = square;
            _owners[(int)ability] = Free;
        }

        /// <summary>True when this record presses a pad: at the moment the finger lands, as on the web.</summary>
        public bool Receive(int id, Phase phase, Vector2 position, out Ability ability)
        {
            ability = default;
            int owned = Array.IndexOf(_owners,id);
            if (phase == Phase.Ended || phase == Phase.Canceled)
            {
                if (owned >= 0) _owners[owned] = Free;
                return false;
            }
            if (phase != Phase.Began || owned >= 0) return false;
            for (int i = 0; i < _pads.Length; i++)
            {
                if (_owners[i] != Free || (position-_pads[i].center).magnitude > _pads[i].width/2) continue;
                _owners[i] = id;
                ability = (Ability)i;
                Pressed?.Invoke(ability);
                return true;
            }
            return false;
        }

        public void CancelAll() => _owners[0] = _owners[1] = Free;
    }
}
