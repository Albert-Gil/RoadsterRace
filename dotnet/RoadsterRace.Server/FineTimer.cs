using System;
using System.Runtime.InteropServices;

namespace RoadsterRace
{
    /// <summary>
    /// Windows wakes a sleeping thread about every 16 ms, nearly a whole tick; while this is in use it is 1 ms (measured on the
    /// owner's PC: a 1 ms sleep takes 15.9 ms without it and 1.5 ms with it). Linux needs nothing.
    /// </summary>
    internal static class FineTimer
    {
        [DllImport("winmm.dll")] private static extern uint timeBeginPeriod(uint milliseconds);

        /// <summary>For the life of the process; Windows undoes it at exit.</summary>
        public static void Use() { if (OperatingSystem.IsWindows()) _ = timeBeginPeriod(1); }
    }
}
