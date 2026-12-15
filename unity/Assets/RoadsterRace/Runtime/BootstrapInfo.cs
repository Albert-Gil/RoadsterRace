using System;
using System.IO;
using System.Text;
using RoadsterRace.Core;
using RoadsterRace.Runtime.Diagnostics;
using RoadsterRace.Runtime.Newport;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using Touch = UnityEngine.InputSystem.EnhancedTouch.Touch;
using Phase = UnityEngine.InputSystem.TouchPhase;

namespace RoadsterRace.Runtime
{
    [DisallowMultipleComponent]
    public sealed class BootstrapInfo : MonoBehaviour
    {
        private readonly IDiagnosticsPlatform _platform = DiagnosticsPlatforms.Create();
        private readonly VehicleView[] _views = new VehicleView[4];
        private SceneMeshes _assets;
        private Replay _replay;
        private ReplayAudio _audio;
        private ReplayHud _hud;
        private InkLine _ink;
        private Camera _camera;
        private DiagnosticsOverlay _stats;
        private Transform _gate;
        private Vector2 _screen;
        private ScreenOrientation _orientation;
        private double _elapsed;
        private bool _mergingDisabled, _paused, _unfocused;
        private string _message = "";
        private float _until;

        public Course Course { get; private set; }
        public TouchOwners Touches { get; } = new TouchOwners();
        public Controls Layout { get; private set; }
        public int CarCount { get; private set; } = 4;
        public double ReplayTime => _elapsed;

        private void Awake()
        {
            Application.targetFrameRate = 60;
            _camera = Camera.main;
            var ground = GameObject.Find("Ground");
            if (ground) ground.SetActive(false);
            Course = Course.Load();
            _replay = new Replay(Course.ticks,Course.every,Course.cars);
            _assets = new SceneMeshes();
            Transform Add(Mesh mesh) => _assets.Attach(transform,_assets.Own(mesh));
            Add(IslandGeometry.Terrain(Course));
            Add(IslandGeometry.Road(Course));
            _gate = Add(IslandGeometry.TouchGate(Course));
            foreach (var b in Course.barriers) Add(IslandGeometry.Parcel(b,Course.startFinish));
            foreach (var part in _assets.Read("Island","Harbour","Clubhouse","Gardens","Shore"))
                _assets.Attach(transform,part.Mesh);
            var car = _assets.Read("Roadster","Body","Fixed brakes","Front left","Front right","Rear left","Rear right");
            var shadow = _assets.Own(IslandGeometry.Contact(Course.scale));
            for (int i = 0; i < _views.Length; i++) _views[i] = new VehicleView(transform,Course,i,_assets,car,shadow);
            _audio = new ReplayAudio(gameObject);
            _hud = new ReplayHud(_assets);
            _ink = new InkLine(transform,_assets.Surface);
            _stats = DiagnosticsRecorder.Instance?.GetComponent<DiagnosticsOverlay>();
            SetCars(CarCount);
            Reframe();
        }

        private void SetCars(int cars)
        {
            CarCount = cars;
            _elapsed = 0;
            for (int i = 0; i < _views.Length; i++) _views[i].Show(i < cars);
            if (DiagnosticsRecorder.Instance) DiagnosticsRecorder.Instance.SetReplay(cars);
        }

        private void Reframe()
        {
            var size = new Vector2(Screen.width,Screen.height);
            var safe = Screen.safeArea;
            if (Layout != null && size == _screen && Layout.Safe == safe && _orientation == Screen.orientation) return;
            Touches.CancelAll();
            _screen = size;
            _orientation = Screen.orientation;
            var metrics = _platform.ReadDisplay();
            float scale = metrics.PointsWidth > 0 && metrics.PointsHeight > 0
                ? Mathf.Min(size.x,size.y) / Mathf.Min(metrics.PointsWidth.Value,metrics.PointsHeight.Value) : 1;
#if UNITY_EDITOR
            // iOS Game View presets report device pixels without UIKit point metrics.
            if (Mathf.Min(size.x,size.y) >= 1000 && Mathf.Max(size.x,size.y) > 2 * Mathf.Min(size.x,size.y)) scale = 3;
#endif
            Layout = new Controls(safe,size,scale,Course.camera);
            CourseView.Fit(_camera,Course,Layout.Area,size,Layout.Phone);
            _ink.Fit(_camera,scale);
        }

        private void OnEnable()
        {
            EnhancedTouchSupport.Enable();
            _mergingDisabled = InputSystem.settings.disableRedundantEventsMerging;
            InputSystem.settings.disableRedundantEventsMerging = true;
            Touch.onFingerDown += FingerEvent;
            Touch.onFingerMove += FingerEvent;
            Touch.onFingerUp += FingerEvent;
        }

        private void OnDisable()
        {
            Touch.onFingerDown -= FingerEvent;
            Touch.onFingerMove -= FingerEvent;
            Touch.onFingerUp -= FingerEvent;
            InputSystem.settings.disableRedundantEventsMerging = _mergingDisabled;
            EnhancedTouchSupport.Disable();
            Touches.CancelAll();
            if (_stats) _stats.Visible = false;
        }

        private void OnDestroy() => _assets?.Dispose();

        private void OnApplicationPause(bool paused)
        {
            _paused = paused;
            Interrupt();
        }

        private void OnApplicationFocus(bool focused)
        {
            _unfocused = !focused;
            Interrupt();
        }

        private void Interrupt()
        {
            if (_paused || _unfocused) Touches.CancelAll();
            _audio?.SetInterrupted(_paused || _unfocused);
        }

        private void FingerEvent(Finger finger)
        {
            // Callback per history record, including several moves and the lift within one frame.
            var touch = finger.lastTouch;
            Receive(touch.touchId,touch.phase,touch.time,touch.screenPosition);
        }

        private void Notice(string text)
        {
            _message = text;
            _until = Time.unscaledTime + 2;
        }

        private void Receive(int id, Phase phase, double time, Vector2 position)
        {
            if (_paused || _unfocused) return;
            Reframe();
            if (phase == Phase.Began) _audio.Gesture();
            var hit = Layout.Hit(position,_stats && _stats.Visible);
            var command = Touches.Receive(id,phase,time,hit,CourseView.Ground(_camera,position),Course);
            if (command == Control.None) return;
            _audio.Press(command);
            switch (command)
            {
                case Control.Cars:
                    SetCars(CarCount == 4 ? 1 : 4);
                    break;
                case Control.Stats:
                    if (_stats)
                    {
                        Touches.CancelAll();
                        _stats.Visible = !_stats.Visible;
                    }
                    break;
                case Control.Export:
                case Control.Copy:
                    DiagnosticsOverlay.Press(DiagnosticsRecorder.Instance,command == Control.Export
                        ? DiagnosticsOverlayLayout.ExportButton : DiagnosticsOverlayLayout.CopyButton);
                    break;
                case Control.Trace:
                    if (!Touches.Trace.Complete) { Notice("Start in the green box"); break; }
                    try
                    {
                        string path = Path.Combine(Application.persistentDataPath,"newport-trace.json");
                        File.WriteAllText(path,Touches.Trace.ToJson(),new UTF8Encoding(false));
                        if (!_platform.Share(path)) Notice("Trace saved");
                    }
                    catch (Exception ex) { Notice("Trace export failed"); Debug.LogError(ex.Message); }
                    break;
            }
        }

        private void Update()
        {
            Reframe();
#if UNITY_EDITOR
            var mouse = Mouse.current;
            if (mouse != null)
            {
                var button = mouse.leftButton;
                var p = mouse.position.ReadValue();
                if (button.wasPressedThisFrame) Receive(-1,Phase.Began,Time.realtimeSinceStartupAsDouble,p);
                else if (button.isPressed && mouse.delta.ReadValue() != Vector2.zero)
                    Receive(-1,Phase.Moved,Time.realtimeSinceStartupAsDouble,p);
                if (button.wasReleasedThisFrame) Receive(-1,Phase.Ended,Time.realtimeSinceStartupAsDouble,p);
            }
#endif
            if (!_paused) _elapsed = (_elapsed + Time.deltaTime) % _replay.Duration;
            for (int i = 0; i < CarCount; i++)
            {
                var pose = _replay.Sample(i,_elapsed);
                _views[i].Present(pose);
                if (i == 0) _audio.Motor(pose.Speed);
            }
            _ink.Refresh(Touches,_camera);
            _gate.gameObject.SetActive(!Touches.Held(Control.Drawing));
        }

        private void OnGUI()
        {
            if (Layout != null) _hud.Draw(Layout,Touches,CarCount,_views[0].Paint,_audio.Muted,
                _stats && _stats.Visible,Time.unscaledTime < _until ? _message : "");
        }
    }
}
