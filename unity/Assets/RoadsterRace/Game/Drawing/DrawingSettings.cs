namespace RoadsterRace.Game.Drawings
{
    /// <summary>Drawing values of sectorDrawingAppearance in src/presentation/themes.ts.</summary>
    public static class DrawingSettings
    {
        /// <summary>How far back a continuing touch may retake the line, in metres.</summary>
        public const double RetakeMetres = 30;
        /// <summary>How near the glowing end a touch must land to continue, in points.</summary>
        public const double ContinueRadius = 46;

        /// <summary>How much closer the camera is while drawing by sector; it also scales the pace of the finger.</summary>
        public static double Zoom(int sectors) => sectors switch { 2 => 1.6, 3 => 2, 4 => 2.3, _ => 1 };
    }
}
