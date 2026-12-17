using System;
using System.IO;

namespace RoadsterRace.Core.Tests
{
    /// <summary>Finds the Unity Core source folder the library compiles, from wherever the tests run.</summary>
    internal static class CoreSourceTree
    {
        public static string Root()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null)
            {
                string candidate = Path.Combine(dir.FullName, "unity", "Assets", "RoadsterRace", "Core");
                if (Directory.Exists(candidate)) return candidate;
                dir = dir.Parent;
            }
            throw new DirectoryNotFoundException("unity/Assets/RoadsterRace/Core not found above " + AppContext.BaseDirectory);
        }
    }
}
