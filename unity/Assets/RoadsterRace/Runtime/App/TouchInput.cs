using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using Phase = UnityEngine.InputSystem.TouchPhase;
using Touch = UnityEngine.InputSystem.EnhancedTouch.Touch;

namespace RoadsterRace.Runtime.App
{
    /// <summary>
    /// The app's only source of touches (ADR-0012). It reports every history record of every contact, including several moves
    /// and the lift within one frame, with the contact's ID and its own time. In the Editor the mouse is contact -1.
    /// </summary>
    public sealed class TouchInput
    {
        public delegate void Receiver(int id, Phase phase, double time, Vector2 position);

        private readonly Receiver _receive;
        private bool _mergingDisabled;

        public TouchInput(Receiver receive)
        {
            _receive = receive;
        }

        public void Enable()
        {
            EnhancedTouchSupport.Enable();
            _mergingDisabled = InputSystem.settings.disableRedundantEventsMerging;
            InputSystem.settings.disableRedundantEventsMerging = true;
            Touch.onFingerDown += FingerEvent;
            Touch.onFingerMove += FingerEvent;
            Touch.onFingerUp += FingerEvent;
        }

        public void Disable()
        {
            Touch.onFingerDown -= FingerEvent;
            Touch.onFingerMove -= FingerEvent;
            Touch.onFingerUp -= FingerEvent;
            InputSystem.settings.disableRedundantEventsMerging = _mergingDisabled;
            EnhancedTouchSupport.Disable();
        }

        private void FingerEvent(Finger finger)
        {
            // Callback per history record, including several moves and the lift within one frame.
            var touch = finger.lastTouch;
            _receive(touch.touchId,touch.phase,touch.time,touch.screenPosition);
        }

        [System.Diagnostics.Conditional("UNITY_EDITOR")]
        public void ReadMouse()
        {
            var mouse = Mouse.current;
            if (mouse == null) return;
            var button = mouse.leftButton;
            var p = mouse.position.ReadValue();
            if (button.wasPressedThisFrame) _receive(-1,Phase.Began,Time.realtimeSinceStartupAsDouble,p);
            else if (button.isPressed && mouse.delta.ReadValue() != Vector2.zero)
                _receive(-1,Phase.Moved,Time.realtimeSinceStartupAsDouble,p);
            if (button.wasReleasedThisFrame) _receive(-1,Phase.Ended,Time.realtimeSinceStartupAsDouble,p);
        }
    }
}
