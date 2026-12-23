using RoadsterRace.Core.Computer;

namespace RoadsterRace.Game.Saves
{
    /// <summary>
    /// The player's choices while the app runs. Names, paints, laps, circuit, views, race camera, zoom and graphics are stored as
    /// soon as they change; difficulty, like the Sound switch, lasts until the app closes, as on the web.
    /// </summary>
    public sealed class GameSettings
    {
        internal const string PreferencesFile = "preferences.v1.json", GraphicsFile = "graphics.v1.json",
            CameraFile = "race-camera.txt", ZoomFile = "race-zoom.txt";

        private readonly SaveFolder _folder;
        private GraphicsChoice _graphics;
        private bool _follow;
        private double _zoom;

        public GameSettings(SaveFolder folder)
        {
            _folder = folder;
            Race = RacePreferences.Parse(folder.Read(PreferencesFile));
            _graphics = DevicePreferences.ParseGraphics(folder.Read(GraphicsFile));
            _follow = DevicePreferences.ParseFollow(folder.Read(CameraFile));
            _zoom = DevicePreferences.ParseZoom(folder.Read(ZoomFile));
        }

        /// <summary>Call <see cref="SaveRace"/> after changing it.</summary>
        public RacePreferences Race { get; }

        /// <summary>False when it could not be stored; the choices still hold until the app closes.</summary>
        public bool SaveRace() => _folder.Write(PreferencesFile, Race.ToJson());

        public GraphicsChoice Graphics
        {
            get => _graphics;
            set
            {
                if (_graphics == value) return;
                _graphics = value;
                _folder.Write(GraphicsFile, DevicePreferences.GraphicsToJson(value));
            }
        }

        /// <summary>The race camera follows the car; false shows the whole course.</summary>
        public bool FollowCamera
        {
            get => _follow;
            set
            {
                if (_follow == value) return;
                _follow = value;
                _folder.Write(CameraFile, DevicePreferences.FollowToText(value));
            }
        }

        /// <summary>The race zoom, 1 for the default view. Set it when a race pauses or ends: storing it can take a frame.</summary>
        public double ZoomFactor
        {
            get => _zoom;
            set
            {
                if (_zoom == value) return;
                _zoom = value;
                _folder.Write(ZoomFile, DevicePreferences.ZoomToText(value));
            }
        }

        /// <summary>Not stored.</summary>
        public Difficulty Difficulty { get; set; } = Difficulty.Normal;
    }
}
