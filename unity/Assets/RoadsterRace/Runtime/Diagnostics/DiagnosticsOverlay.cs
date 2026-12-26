using System;
using UnityEngine;

namespace RoadsterRace.Runtime.Diagnostics
{
    // Bootstrap routes both diagnostic buttons through the same contact owners as drawing and pads.
    [DisallowMultipleComponent]
    public sealed class DiagnosticsOverlay : MonoBehaviour
    {
        private GUIStyle _label;
        private GUIStyle _button;
        private int _styleSize;

        /// <summary>Closed, the component is off: Unity then runs no OnGUI, which would cost memory in every racing frame.</summary>
        public bool Visible { get => enabled; set => enabled = value; }

        private void Awake() => enabled = false;

        public static void Press(DiagnosticsRecorder recorder, int button)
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
            var layout = new DiagnosticsOverlayLayout(Screen.safeArea, Screen.width, Screen.height);
            GUI.depth = -1;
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
