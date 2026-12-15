using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using RoadsterRace.Core.Determinism;

/// <summary>Usage: dotnet run -c Release --project unity/Tools/MathProbe -- OUTPUT.json [LABEL]</summary>
internal static class Program
{
    private static int Main(string[] args)
    {
        if (args.Length < 1 || args.Length > 2)
        {
            Console.Error.WriteLine("usage: MathProbe OUTPUT.json [LABEL]");
            return 2;
        }
        var runtime = new List<KeyValuePair<string, string>>
        {
            new KeyValuePair<string, string>("label", args.Length == 2 ? args[1] : RuntimeInformation.RuntimeIdentifier),
            new KeyValuePair<string, string>("framework", RuntimeInformation.FrameworkDescription),
            new KeyValuePair<string, string>("os", RuntimeInformation.OSDescription),
            new KeyValuePair<string, string>("architecture", RuntimeInformation.ProcessArchitecture.ToString()),
            new KeyValuePair<string, string>("libc", Libc()),
            new KeyValuePair<string, string>("tunables", Environment.GetEnvironmentVariable("GLIBC_TUNABLES")),
        };
        File.WriteAllText(args[0], MathProbeExport.ToJson(MathProbe.Run(), runtime), new UTF8Encoding(false));
        Console.WriteLine(args[0]);
        return 0;
    }

    [DllImport("libc", EntryPoint = "gnu_get_libc_version")]
    private static extern IntPtr GnuLibcVersion();

    /// <summary>The C library supplies sin, cos, atan2 and exp on Linux, so its version is part of the result.</summary>
    private static string Libc()
    {
        if (!RuntimeInformation.IsOSPlatform(OSPlatform.Linux)) return null;
        try
        {
            return "glibc " + Marshal.PtrToStringAnsi(GnuLibcVersion());
        }
        catch (Exception error) when (error is EntryPointNotFoundException || error is DllNotFoundException)
        {
            return "not glibc";
        }
    }
}
