using System;
using System.IO;
using System.IO.Compression;
using System.Runtime.InteropServices;
using RoadsterRace.Core.Determinism;
using Xunit;
using Xunit.Abstractions;

namespace RoadsterRace.Core.Tests
{
    public class SharedMathVectorTests
    {
        private readonly ITestOutputHelper _output;

        public SharedMathVectorTests(ITestOutputHelper output) => _output = output;

        [Fact]
        public void MatchesAtLeastOneMillionQ146Vectors()
        {
            using var file = File.OpenRead(Path.Combine(AppContext.BaseDirectory, "q146-v1.bin.gz"));
            using var gzip = new GZipStream(file, CompressionMode.Decompress);
            using var reader = new BinaryReader(gzip);
            Assert.Equal("Q146VEC1", new string(reader.ReadChars(8)));

            Span<double> buffer = stackalloc double[626];
            uint total = 0;
            string fusedControl = null;
            foreach (string section in new[] { "edges", "corpus", "sweep" })
            {
                uint count = reader.ReadUInt32();
                int[] seen = new int[8];
                for (uint row = 0; row < count; row++)
                {
                    int operation = reader.ReadByte();
                    int arity = reader.ReadUInt16();
                    bool valid = operation switch
                    {
                        0 or 1 or 3 or 5 => arity == 1,
                        2 or 4 => arity == 2,
                        6 or 7 => arity <= buffer.Length,
                        _ => false,
                    };
                    if (!valid) throw new InvalidDataException($"Invalid Q146 vector {section}/{row}: operation {operation}, arity {arity}");
                    Span<double> args = buffer[..arity];
                    for (int i = 0; i < args.Length; i++) args[i] = reader.ReadDouble();
                    double expected = reader.ReadDouble();
                    double actual = Evaluate(operation, args);
                    if (!SameBits(expected, actual)) CheckResult(expected, actual, $"{section}/{row} operation {operation}, arity {arity}");
                    seen[operation]++;

                    if (operation is 6 or 7 && arity is 2 or 3 or 5)
                    {
                        double spanResult = operation == 6 ? SharedMath.Min(args) : SharedMath.Max(args);
                        if (!SameBits(expected, spanResult)) CheckResult(expected, spanResult, $"{section}/{row} span operation {operation}, arity {arity}");
                    }

                    // Find a real row that would diverge if Hypot fused its fast-path sum of squares.
                    if (fusedControl == null && operation == 4 && expected > 1e-135 && expected < 1e150)
                    {
                        double fused = Math.Sqrt(Math.FusedMultiplyAdd(args[0], args[0], args[1] * args[1]));
                        if (!SameBits(expected, fused))
                        {
                            fusedControl = $"{section}/{row} hypot";
                            Assert.Throws<InvalidDataException>(() => CheckResult(expected, fused, fusedControl));
                        }
                    }
                }
                foreach (int i in seen)
                {
                    if (section == "sweep") Assert.Equal(131_072, i);
                    else Assert.True(i > 0);
                }
                total += count;
            }
            Assert.Equal(-1, gzip.ReadByte());
            Assert.True(total >= 1_000_000);
            Assert.NotNull(fusedControl);
            _output.WriteLine($"Q146: {total} vectors, 0 bit mismatches ({RuntimeInformation.RuntimeIdentifier}, .NET {Environment.Version}). Fused control rejected at {fusedControl}.");
        }

        [Fact]
        public void RejectsOneBitZeroSignAndNaNClassMutations()
        {
            Assert.Throws<InvalidDataException>(() => CheckResult(1, double.BitIncrement(1), "one-bit control"));
            Assert.Throws<InvalidDataException>(() => CheckResult(-0.0, 0, "zero control"));
            Assert.Throws<InvalidDataException>(() => CheckResult(double.NaN, double.PositiveInfinity, "NaN control"));
            CheckResult(double.NaN, BitConverter.Int64BitsToDouble(0x7ff8000000000146L), "NaN class");
        }

        private static double Evaluate(int operation, ReadOnlySpan<double> args) => operation switch
        {
            0 => SharedMath.Sin(args[0]),
            1 => SharedMath.Cos(args[0]),
            2 => SharedMath.Atan2(args[0], args[1]),
            3 => SharedMath.Exp(args[0]),
            4 => SharedMath.Hypot(args[0], args[1]),
            5 => SharedMath.Round(args[0]),
            6 => args.Length switch
            {
                2 => SharedMath.Min(args[0], args[1]),
                3 => SharedMath.Min(args[0], args[1], args[2]),
                5 => SharedMath.Min(args[0], args[1], args[2], args[3], args[4]),
                _ => SharedMath.Min(args),
            },
            7 => args.Length switch
            {
                2 => SharedMath.Max(args[0], args[1]),
                3 => SharedMath.Max(args[0], args[1], args[2]),
                5 => SharedMath.Max(args[0], args[1], args[2], args[3], args[4]),
                _ => SharedMath.Max(args),
            },
            _ => throw new InvalidDataException($"Unknown Q146 operation {operation}"),
        };

        private static bool SameBits(double expected, double actual) =>
            BitConverter.DoubleToInt64Bits(expected) == BitConverter.DoubleToInt64Bits(actual)
            || (double.IsNaN(expected) && double.IsNaN(actual));

        private static void CheckResult(double expected, double actual, string context)
        {
            if (!SameBits(expected, actual))
                throw new InvalidDataException($"{context}: expected {BitConverter.DoubleToInt64Bits(expected):x16}, got {BitConverter.DoubleToInt64Bits(actual):x16}");
        }
    }
}
