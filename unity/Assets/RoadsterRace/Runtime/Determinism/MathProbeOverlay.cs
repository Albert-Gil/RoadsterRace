using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using RoadsterRace.Core.Determinism;
using RoadsterRace.Core.Diagnostics;
using RoadsterRace.Runtime.Diagnostics;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using ETouch = UnityEngine.InputSystem.EnhancedTouch.Touch;
using ETouchPhase = UnityEngine.InputSystem.TouchPhase;

namespace RoadsterRace.Runtime.Determinism
{
    /// <summary>
    /// U1.6: one button that runs the Core math probe on this device and opens the share sheet with its JSON. The run blocks
    /// one frame, so a launch used for it is not a U1.3 frame-time measurement. Temporary, like the rest of the skeleton.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MathProbeOverlay : MonoBehaviour
    {
        private IDiagnosticsPlatform _platform;
        private int _runInFrames;
        private string _status = "U1.6: compares this device's math with Linux .NET";
        private GUIStyle _label;
        private GUIStyle _button;

        public static MathProbeOverlay Instance { get; private set; }

        public string Status => _status;

        /// <summary>The file the last run wrote, or null.</summary>
        public string LastPath { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void AutoCreate()
        {
            var host = new GameObject("MathProbe") { hideFlags = HideFlags.HideInHierarchy };
            DontDestroyOnLoad(host);
            host.AddComponent<MathProbeOverlay>();
        }

        private void Awake()
        {
            Instance = this;
            _platform = DiagnosticsPlatforms.Create();
        }

        private void OnEnable()
        {
            EnhancedTouchSupport.Enable();
        }

        private void OnDisable()
        {
            EnhancedTouchSupport.Disable();
        }

        public void SetPlatform(IDiagnosticsPlatform platform)
        {
            _platform = platform;
        }

        /// <summary>Runs two frames from now, so "Running" is on screen while the probe blocks.</summary>
        public void Request()
        {
            if (_runInFrames > 0) return;
            _runInFrames = 2;
            _status = "Running…";
        }

        private void Update()
        {
            if (_runInFrames > 0 && --_runInFrames == 0)
            {
                RunNow();
            }
            var layout = new MathProbeLayout(Screen.safeArea, Screen.width, Screen.height);
            foreach (ETouch touch in ETouch.activeTouches)
            {
                if (touch.phase == ETouchPhase.Ended && layout.Tapped(touch.startScreenPosition, touch.screenPosition))
                {
                    Request();
                }
            }
            Mouse mouse = Mouse.current;
            if (mouse != null && mouse.leftButton.wasReleasedThisFrame && layout.Tapped(mouse.position.ReadValue(), mouse.position.ReadValue()))
            {
                Request();
            }
        }

        private void RunNow()
        {
            try
            {
                ProbeResult result = MathProbe.Run();
                string json = MathProbeExport.ToJson(result, Runtime(_platform.ReadDevice()));
                string name = "roadster-u16-" + DateTime.UtcNow.ToString("yyyy-MM-dd'T'HH-mm-ss'Z'", CultureInfo.InvariantCulture) + ".json";
                string path = Path.Combine(Application.persistentDataPath, name);
                File.WriteAllText(path, json, new UTF8Encoding(false));
                LastPath = path;
                bool shared = _platform.Share(path);
                if (!shared)
                {
                    GUIUtility.systemCopyBuffer = json;
                }
                _status = "Done. Saved " + name + (shared ? " (share sheet open)" : " (no share sheet: JSON copied)");
            }
            catch (Exception exception)
            {
                _status = "Failed: " + exception.Message;
                Debug.LogError("[MathProbe] " + exception);
            }
        }

        private static List<KeyValuePair<string, string>> Runtime(DeviceInfo device)
        {
            var items = new List<KeyValuePair<string, string>>();
            void Add(string key, string value) => items.Add(new KeyValuePair<string, string>(key, value));
            Add("label", "unity-" + device.ScriptingBackend + "-" + device.Machine);
            Add("framework", "Unity " + device.UnityVersion + " " + device.ScriptingBackend);
            Add("os", device.SystemName + " " + device.SystemVersion);
            Add("architecture", System.Runtime.InteropServices.RuntimeInformation.ProcessArchitecture.ToString());
            Add("buildId", DiagnosticsRecorder.BuildId());
            return items;
        }

        private void OnGUI()
        {
            if (Event.current.type != EventType.Repaint) return;
            var layout = new MathProbeLayout(Screen.safeArea, Screen.width, Screen.height);
            if (_label == null)
            {
                _label = new GUIStyle(GUI.skin.label) { wordWrap = true, alignment = TextAnchor.UpperCenter };
                _label.normal.textColor = Color.white;
                _button = new GUIStyle(GUI.skin.button) { alignment = TextAnchor.MiddleCenter };
            }
            _label.fontSize = layout.FontSize;
            _button.fontSize = layout.FontSize;
            GUI.Box(layout.Button, "Math probe", _button);
            GUI.Label(layout.Result, _status, _label);
        }
    }
}
