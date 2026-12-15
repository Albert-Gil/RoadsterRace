using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using ETouch = UnityEngine.InputSystem.EnhancedTouch.Touch;
using ETouchPhase = UnityEngine.InputSystem.TouchPhase;

namespace RoadsterRace.Runtime.Diagnostics
{
    /// <summary>
    /// The owner's controls for U1.3: a status line and two buttons at the bottom of the safe area. "Export JSON" ends the
    /// run, saves the record and opens the share sheet (Save to Files, Mail, AirDrop); "Copy JSON" does the same and puts
    /// the text on the clipboard. Taps come from the Input System (EnhancedTouch, each touch judged by its own ID from
    /// start to end; cancelled touches do nothing), because the Input System cannot feed IMGUI and this project has no
    /// legacy input. IMGUI only draws. Its cost is part of what the skeleton measures.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class DiagnosticsOverlay : MonoBehaviour
    {
        private GUIStyle _label;
        private GUIStyle _button;
        private int _styleSize;

        private void OnEnable()
        {
            EnhancedTouchSupport.Enable();
        }

        private void OnDisable()
        {
            EnhancedTouchSupport.Disable();
        }

        private static DiagnosticsOverlayLayout CurrentLayout()
        {
            return new DiagnosticsOverlayLayout(Screen.safeArea, Screen.width, Screen.height);
        }

        private void Update()
        {
            DiagnosticsRecorder recorder = DiagnosticsRecorder.Instance;
            if (recorder == null || recorder.Session == null)
            {
                return;
            }
            DiagnosticsOverlayLayout layout = CurrentLayout();

            foreach (ETouch touch in ETouch.activeTouches)
            {
                if (touch.phase == ETouchPhase.Ended)
                {
                    Press(recorder, layout.Tapped(touch.startScreenPosition, touch.screenPosition));
                }
            }

            // Mouse, for the Editor and desktop players.
            Mouse mouse = Mouse.current;
            if (mouse != null && mouse.leftButton.wasReleasedThisFrame)
            {
                Vector2 position = mouse.position.ReadValue();
                Press(recorder, layout.ButtonAt(position));
            }
        }

        private static void Press(DiagnosticsRecorder recorder, int button)
        {
            if (button == DiagnosticsOverlayLayout.None)
            {
                return;
            }
            try
            {
                if (button == DiagnosticsOverlayLayout.ExportButton)
                {
                    recorder.Export(true);
                }
                else
                {
                    GUIUtility.systemCopyBuffer = recorder.Export(false).Json;
                }
            }
            catch (Exception exception)
            {
                Debug.LogError("[Diagnostics] Export failed: " + exception.Message);
            }
        }

        private void OnGUI()
        {
            DiagnosticsRecorder recorder = DiagnosticsRecorder.Instance;
            if (recorder == null || Event.current.type != EventType.Repaint)
            {
                return;
            }
            DiagnosticsOverlayLayout layout = CurrentLayout();
            EnsureStyles(layout.FontSize);
            GUI.Label(layout.Label, recorder.Status, _label);
            GUI.Box(layout.Export, "Export JSON", _button);
            GUI.Box(layout.Copy, "Copy JSON", _button);
        }

        private void EnsureStyles(int fontSize)
        {
            if (_label == null)
            {
                _label = new GUIStyle(GUI.skin.label) { wordWrap = true, alignment = TextAnchor.LowerLeft };
                _label.normal.textColor = Color.white;
                _button = new GUIStyle(GUI.skin.button) { alignment = TextAnchor.MiddleCenter };
            }
            if (_styleSize != fontSize)
            {
                _styleSize = fontSize;
                _label.fontSize = fontSize;
                _button.fontSize = fontSize;
            }
        }
    }
}
