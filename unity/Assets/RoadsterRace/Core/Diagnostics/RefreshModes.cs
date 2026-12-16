namespace RoadsterRace.Core.Diagnostics
{
    /// <summary>
    /// U1.7.3 refresh modes. <see cref="Capped60"/> is the default and the only mode outside a diagnostic run;
    /// <see cref="NativeMax"/> asks iOS for the display's own maximum (the platform may still pace or clamp it).
    /// Pure: the caller supplies the device maximum and applies the target.
    /// </summary>
    public static class RefreshModes
    {
        public const string Capped60 = "capped-60";
        public const string NativeMax = "native-max";
        public const int DefaultTarget = 60;

        public static string Next(string mode) => mode == NativeMax ? Capped60 : NativeMax;

        /// <summary>The requested target: 60 unless native-max is selected and the display reports more than 60.</summary>
        public static int TargetFor(string mode, int? nativeMax)
        {
            return mode == NativeMax && nativeMax.HasValue && nativeMax.Value > DefaultTarget ? nativeMax.Value : DefaultTarget;
        }

        public static string Label(string mode, int target) => mode == NativeMax ? "MAX " + target : "60";
    }
}
