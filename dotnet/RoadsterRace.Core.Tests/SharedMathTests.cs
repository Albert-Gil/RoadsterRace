using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using RoadsterRace.Core.Determinism;
using Xunit;
using Xunit.Abstractions;

namespace RoadsterRace.Core.Tests
{
    /// <summary>U2.R.1 (Q146): accuracy, edge cases and fixed output bits of the shared simulation math.</summary>
    public class SharedMathTests
    {
        private const double Inf = double.PositiveInfinity, NaN = double.NaN, Tiny = double.Epsilon, Huge = double.MaxValue;
        private const double SmallestNormal = 2.2250738585072014e-308;
        private static readonly double Small = Math.Pow(2, -700);

        /// <summary>Samples per range; set SHARED_MATH_SAMPLES for a longer run.</summary>
        private static readonly int Samples =
            int.TryParse(Environment.GetEnvironmentVariable("SHARED_MATH_SAMPLES"), out int count) ? count : 20000;

        private readonly ITestOutputHelper _output;

        public SharedMathTests(ITestOutputHelper output) => _output = output;

        // Ranges are the ones the corpus races reach (U2.R.0 inventory, R6), then the whole domain.
        [Fact]
        public void SinAndCosAreAccurate()
        {
            Accuracy1("sin +-222", 1, SharedMath.Sin, HighPrecision.SinError, Uniform(-222, 222));
            Accuracy1("cos +-11.3", 1, SharedMath.Cos, HighPrecision.CosError, Uniform(-11.3, 11.3));
            Accuracy1("cos +-222", 1, SharedMath.Cos, HighPrecision.CosError, Uniform(-222, 222));
            Accuracy1("sin 2^-60..2^20", 1, SharedMath.Sin, HighPrecision.SinError, LogUniform(-60, 20));
            Accuracy1("cos 2^-60..2^20", 1, SharedMath.Cos, HighPrecision.CosError, LogUniform(-60, 20));
            Accuracy1("sin 2^20..2^1023", 1, SharedMath.Sin, HighPrecision.SinError, LogUniform(20, 1023));
            Accuracy1("cos 2^20..2^1023", 1, SharedMath.Cos, HighPrecision.CosError, LogUniform(20, 1023));
        }

        // Next to a multiple of pi/2 almost every bit cancels, so a weak argument reduction shows here first.
        [Fact]
        public void SinAndCosAreAccurateNextToQuarterTurns()
        {
            double NearQuarterTurn(Random random)
            {
                double x = random.Next(1, random.Next(2) == 0 ? 143 : 1100000) * (Math.PI / 2);
                return BitConverter.Int64BitsToDouble(BitConverter.DoubleToInt64Bits(x) + random.Next(-3, 4));
            }
            Accuracy1("sin near n*pi/2", 1, SharedMath.Sin, HighPrecision.SinError, NearQuarterTurn);
            Accuracy1("cos near n*pi/2", 1, SharedMath.Cos, HighPrecision.CosError, NearQuarterTurn);
            // The double closest to a multiple of pi/2 in the whole range, and both sides of the reduction switch.
            foreach (double x in new[] { 6381956970095103.0 * Math.Pow(2, 797), 1647098.9999999998, 1647099.0, 1647099.0000000002, Huge })
            {
                Assert.InRange(HighPrecision.SinError(SharedMath.Sin(x), x), 0, 1);
                Assert.InRange(HighPrecision.CosError(SharedMath.Cos(x), x), 0, 1);
            }
        }

        [Fact]
        public void ExpIsAccurate()
        {
            Accuracy1("exp -49.5..0", 1, SharedMath.Exp, HighPrecision.ExpError, Uniform(-49.6, 0));
            Accuracy1("exp -708..709.78", 1, SharedMath.Exp, HighPrecision.ExpError, Uniform(-708, 709.78));
            Accuracy1("exp subnormal result", 1, SharedMath.Exp, HighPrecision.ExpError, Uniform(-745.13, -708));
            Accuracy1("exp 2^-60..1", 1, SharedMath.Exp, HighPrecision.ExpError, LogUniform(-60, -1));
        }

        [Fact]
        public void Atan2IsAccurate()
        {
            Accuracy2("atan2 +-43", 1.5, SharedMath.Atan2, HighPrecision.Atan2Error, Uniform(-43, 43));
            Accuracy2("atan2 2^-60..2^60", 1.5, SharedMath.Atan2, HighPrecision.Atan2Error, LogUniform(-60, 60));
        }

        [Fact]
        public void HypotIsAccurate()
        {
            Accuracy2("hypot +-421", 1.25, SharedMath.Hypot, HighPrecision.HypotError, Uniform(-421, 421));
            Accuracy2("hypot 2^-12..2^9", 1.25, SharedMath.Hypot, HighPrecision.HypotError, LogUniform(-12, 9));
            Accuracy2("hypot 2^500..2^1022", 1.25, SharedMath.Hypot, HighPrecision.HypotError, LogUniform(500, 1022));
            Accuracy2("hypot 2^-1022..2^-440", 1.25, SharedMath.Hypot, HighPrecision.HypotError, LogUniform(-1022, -440));
        }

        // A reference that agreed with any answer would prove nothing: an error of a few ulps must be seen as such.
        [Fact]
        public void ReferenceSeesSmallErrors()
        {
            double Off(double value) => BitConverter.Int64BitsToDouble(BitConverter.DoubleToInt64Bits(value) + 3);
            Assert.InRange(HighPrecision.SinError(Off(Math.Sin(200.5)), 200.5), 1.9, 4.1);
            Assert.InRange(HighPrecision.CosError(Off(Math.Cos(-10.25)), -10.25), 1.9, 4.1);
            Assert.InRange(HighPrecision.ExpError(Off(Math.Exp(-33.3)), -33.3), 1.9, 4.1);
            Assert.InRange(HighPrecision.Atan2Error(Off(Math.Atan2(3.5, -7.25)), 3.5, -7.25), 1.9, 4.1);
            Assert.InRange(HighPrecision.HypotError(Off(5), 3, 4), 2.9, 3.1);
        }

        [Fact]
        public void SinCosEdgeCases()
        {
            foreach (double x in new[] { 0.0, -0.0, Tiny, -Tiny, SmallestNormal, 1e-9, -1e-9 })
            {
                Same(x, SharedMath.Sin(x));
                Same(1, SharedMath.Cos(x));
            }
            foreach (double x in new[] { Inf, -Inf, NaN })
            {
                Same(NaN, SharedMath.Sin(x));
                Same(NaN, SharedMath.Cos(x));
            }
            foreach (double x in new[] { 0.5, 2.0, 100.0, 219.0, 1e5, 1e7, 1e300 })
            {
                Same(-SharedMath.Sin(x), SharedMath.Sin(-x));
                Same(SharedMath.Cos(x), SharedMath.Cos(-x));
            }
        }

        [Fact]
        public void ExpEdgeCases()
        {
            foreach (double x in new[] { 0.0, -0.0, Tiny, -Tiny, 1e-17, -1e-17 }) Same(1, SharedMath.Exp(x));
            Same(Inf, SharedMath.Exp(Inf));
            Same(Inf, SharedMath.Exp(709.7827128933841));
            Same(Inf, SharedMath.Exp(Huge));
            Assert.InRange(SharedMath.Exp(709.782712893383973096), 1.797e308, Huge);
            Same(0, SharedMath.Exp(-Inf));
            Same(0, SharedMath.Exp(-Huge));
            Same(0, SharedMath.Exp(-745.1332191019412));
            Same(Tiny, SharedMath.Exp(-745.13321910194110842));
            Same(NaN, SharedMath.Exp(NaN));
        }

        [Fact]
        public void Atan2EdgeCases()
        {
            // y, x, result: the ECMAScript list. The (+0, x < 0) row is the branch cut the races cross most.
            double[][] cases =
            {
                new[] { 0.0, 1, 0.0 }, new[] { -0.0, 1, -0.0 }, new[] { 0.0, 0.0, 0.0 }, new[] { -0.0, 0.0, -0.0 },
                new[] { 0.0, -0.0, Math.PI }, new[] { -0.0, -0.0, -Math.PI }, new[] { 0.0, -1, Math.PI }, new[] { -0.0, -1, -Math.PI },
                new[] { 0.0, -Inf, Math.PI }, new[] { -0.0, Inf, -0.0 },
                new[] { 1, 0.0, Math.PI / 2 }, new[] { 1, -0.0, Math.PI / 2 }, new[] { -1, 0.0, -Math.PI / 2 }, new[] { -1, -0.0, -Math.PI / 2 },
                new[] { Tiny, 0.0, Math.PI / 2 }, new[] { 1, Inf, 0.0 }, new[] { -1, Inf, -0.0 }, new[] { 1, -Inf, Math.PI }, new[] { -1, -Inf, -Math.PI },
                new[] { Inf, 1, Math.PI / 2 }, new[] { Inf, -1, Math.PI / 2 }, new[] { -Inf, 1, -Math.PI / 2 }, new[] { -Inf, -1, -Math.PI / 2 },
                new[] { Inf, Inf, Math.PI / 4 }, new[] { Inf, -Inf, 3 * Math.PI / 4 }, new[] { -Inf, Inf, -Math.PI / 4 }, new[] { -Inf, -Inf, -3 * Math.PI / 4 },
                new[] { Tiny, 1, Tiny }, new[] { -Tiny, 1, -Tiny }, new[] { Tiny, Huge, 0.0 }, new[] { -Tiny, Huge, -0.0 },
                new[] { Tiny, -1, Math.PI }, new[] { -Tiny, -Huge, -Math.PI }, new[] { Huge, Tiny, Math.PI / 2 }, new[] { Huge, -Tiny, Math.PI / 2 },
                new[] { Huge, Huge, Math.PI / 4 }, new[] { Tiny, Tiny, Math.PI / 4 }, new[] { 1, 1, Math.PI / 4 }, new[] { 1, -1, 3 * Math.PI / 4 },
                new[] { NaN, 1, NaN }, new[] { 1, NaN, NaN }, new[] { NaN, Inf, NaN }, new[] { 0.0, NaN, NaN },
            };
            foreach (double[] c in cases) Same(c[2], SharedMath.Atan2(c[0], c[1]), $"atan2({c[0]:R}, {c[1]:R})");
        }

        [Fact]
        public void HypotEdgeCases()
        {
            double[][] cases =
            {
                new[] { 0.0, 0.0, 0.0 }, new[] { -0.0, 0.0, 0.0 }, new[] { -0.0, -0.0, 0.0 }, new double[] { -3, 4, 5 }, new[] { 0.0, -7.5, 7.5 },
                new[] { Inf, NaN, Inf }, new[] { NaN, -Inf, Inf }, new[] { -Inf, 1, Inf }, new[] { Inf, Inf, Inf },
                new[] { NaN, 0.0, NaN }, new[] { 1, NaN, NaN }, new[] { NaN, NaN, NaN },
                new[] { Tiny, 0.0, Tiny }, new[] { 3 * Tiny, 4 * Tiny, 5 * Tiny }, new[] { -SmallestNormal, 0.0, SmallestNormal },
                new[] { 3 * Small, 4 * Small, 5 * Small }, new[] { 3 / Small, -4 / Small, 5 / Small }, new[] { Huge, 0.0, Huge }, new[] { Huge, 1, Huge }, new[] { Huge, Huge, Inf },
            };
            foreach (double[] c in cases)
            {
                Same(c[2], SharedMath.Hypot(c[0], c[1]), $"hypot({c[0]:R}, {c[1]:R})");
                Same(c[2], SharedMath.Hypot(c[1], c[0]), $"hypot({c[1]:R}, {c[0]:R})");
            }
        }

        [Fact]
        public void RoundFollowsJavaScript()
        {
            double[][] cases =
            {
                new[] { 0.5, 1 }, new[] { 1.5, 2 }, new[] { 2.5, 3 }, new[] { 3.5, 4 }, new[] { -1.5, -1 }, new[] { -2.5, -2 }, new[] { -3.5, -3 },
                new[] { -0.5, -0.0 }, new[] { -0.0, -0.0 }, new[] { 0.0, 0.0 }, new[] { -Tiny, -0.0 }, new[] { Tiny, 0.0 }, new[] { -0.25, -0.0 }, new[] { 0.25, 0.0 },
                new[] { 0.49999999999999994, 0.0 }, new[] { -0.49999999999999994, -0.0 }, new[] { -0.5000000000000001, -1 }, new[] { 0.5000000000000001, 1 },
                new[] { 427126.73199999996, 427127 }, new[] { -1.0097159426785702, -1 },
                new[] { 4503599627370495.5, 4503599627370496 }, new[] { -4503599627370495.5, -4503599627370495 }, new double[] { 4503599627370497, 4503599627370497 },
                new double[] { 9007199254740991, 9007199254740991 }, new[] { Huge, Huge }, new[] { -Huge, -Huge },
                new[] { Inf, Inf }, new[] { -Inf, -Inf }, new[] { NaN, NaN },
            };
            foreach (double[] c in cases) Same(c[1], SharedMath.Round(c[0]), $"round({c[0]:R})");
            for (int i = -2000; i < 2000; i++) // every tie in the range goes up
            {
                double expected = i + 1 == 0 ? -0.0 : i + 1;
                Same(expected, SharedMath.Round(i + 0.5));
            }
        }

        [Fact]
        public void MinAndMaxOrderZerosAndPropagateNaN()
        {
            double[] values = { -Inf, -Huge, -1, -Tiny, -0.0, 0.0, Tiny, 1, Huge, Inf }; // ascending, -0 below +0
            for (int i = 0; i < values.Length; i++)
            {
                for (int j = 0; j < values.Length; j++)
                {
                    Same(values[Math.Min(i, j)], SharedMath.Min(values[i], values[j]));
                    Same(values[Math.Max(i, j)], SharedMath.Max(values[i], values[j]));
                    for (int k = 0; k < values.Length; k++)
                    {
                        Same(values[Math.Min(Math.Min(i, j), k)], SharedMath.Min(values[i], values[j], values[k]));
                        Same(values[Math.Max(Math.Max(i, j), k)], SharedMath.Max(values[i], values[j], values[k]));
                    }
                }
                Same(NaN, SharedMath.Min(values[i], NaN));
                Same(NaN, SharedMath.Min(NaN, values[i]));
                Same(NaN, SharedMath.Max(values[i], NaN));
                Same(NaN, SharedMath.Max(NaN, values[i]));
                Same(NaN, SharedMath.Min(values[i], NaN, values[i]));
                Same(NaN, SharedMath.Max(values[i], NaN, values[i]));
            }
        }

        // 5 arguments and arrays of every length up to 626, the longest spread in the races.
        [Fact]
        public void MinAndMaxFormsAgree()
        {
            Same(Inf, SharedMath.Min(new double[0]));
            Same(-Inf, SharedMath.Max(ReadOnlySpan<double>.Empty));
            var random = new Random(5);
            double Pick() => random.Next(4) == 0 ? (random.Next(2) == 0 ? 0.0 : -0.0) : random.Next(-3, 4) * random.NextDouble();
            for (int length = 1; length <= 626; length++)
            {
                double[] values = Enumerable.Range(0, length).Select(_ => Pick()).ToArray();
                double[] sorted = values.OrderBy(v => v).ThenBy(v => BitConverter.DoubleToInt64Bits(v) < 0 ? 0 : 1).ToArray();
                Same(sorted[0], SharedMath.Min(values));
                Same(sorted[length - 1], SharedMath.Max(values));
                if (length == 1) continue;
                values[random.Next(length)] = NaN;
                Same(NaN, SharedMath.Min(values));
                Same(NaN, SharedMath.Max(new ReadOnlySpan<double>(values)));
            }
            for (int i = 0; i < 2000; i++)
            {
                double a = Pick(), b = Pick(), c = Pick(), d = Pick(), e = i % 50 == 0 ? NaN : Pick();
                Same(SharedMath.Min(new[] { a, b, c, d, e }), SharedMath.Min(a, b, c, d, e));
                Same(SharedMath.Max(new[] { a, b, c, d, e }), SharedMath.Max(a, b, c, d, e));
            }
        }

        // The same hash on Windows and on Linux CI shows identical bits; a changed constant or order of operations changes it.
        [Fact]
        public void OutputBitsAreFixed()
        {
            uint seed = 0x5EED1234u;
            var hash = new ProbeHash(0);
            void Add(double value) => hash.Add(MathProbe.Bits(value));
            for (int i = 0; i < 200000; i++)
            {
                double angle = MathProbe.Draw(ref seed, -12, 8), wide = MathProbe.Draw(ref seed, -300, 1023);
                double x = MathProbe.Draw(ref seed, -12, 9), z = MathProbe.Draw(ref seed, -12, 9);
                Add(SharedMath.Sin(angle));
                Add(SharedMath.Cos(angle));
                Add(SharedMath.Sin(wide));
                Add(SharedMath.Cos(wide));
                Add(SharedMath.Exp(MathProbe.Draw(ref seed, -12, 9)));
                Add(SharedMath.Atan2(x, z));
                Add(SharedMath.Atan2(wide, x));
                Add(SharedMath.Hypot(x, z));
                Add(SharedMath.Hypot(wide, x));
                Add(SharedMath.Round(x));
                Add(SharedMath.Min(x, z, angle));
                Add(SharedMath.Max(x, z, angle));
            }
            Assert.Equal("1479f90eb301df68", hash.ToString());
        }

        [Fact]
        public void SourceUsesOnlyExactMathFunctions()
        {
            string source = File.ReadAllText(Path.Combine(CoreSourceTree.Root(), "Determinism", "SharedMath.cs"));
            string[] used = Regex.Matches(source, @"\bMathF?\.(\w+)\(").Select(m => m.Groups[1].Value).Distinct().OrderBy(n => n, StringComparer.Ordinal).ToArray();
            Assert.Equal(new[] { "Abs", "Floor", "Sqrt" }, used);
        }

        private static Func<Random, double> Uniform(double low, double high) => random => low + (high - low) * random.NextDouble();

        private static Func<Random, double> LogUniform(int low, int high) => random =>
            (random.Next(2) == 0 ? 1 : -1) * (1 + random.NextDouble()) * Math.Pow(2, random.Next(low, high + 1));

        private void Accuracy1(string name, double limit, Func<double, double> run, Func<double, double, double> error, Func<Random, double> draw)
        {
            Accuracy(name, limit, random =>
            {
                double x = draw(random);
                return (error(run(x), x), x.ToString("R"));
            });
        }

        private void Accuracy2(string name, double limit, Func<double, double, double> run, Func<double, double, double, double> error, Func<Random, double> draw)
        {
            Accuracy(name, limit, random =>
            {
                double a = draw(random), b = draw(random);
                return (error(run(a, b), a, b), $"{a:R}, {b:R}");
            });
        }

        private void Accuracy(string name, double limit, Func<Random, (double Error, string At)> sample)
        {
            var random = new Random(20261217);
            double worst = 0, total = 0;
            string at = "";
            for (int i = 0; i < Samples; i++)
            {
                (double error, string where) = sample(random);
                total += error;
                if (!(error <= worst)) (worst, at) = (error, where);
            }
            _output.WriteLine($"{name}: max {worst:F3} ulp, mean {total / Samples:F3}, n {Samples}, worst at {at}");
            Assert.True(worst < limit, $"{name}: {worst} ulp at {at}");
        }

        private static void Same(double expected, double actual, string what = "")
        {
            Assert.True(MathProbe.Bits(expected) == MathProbe.Bits(actual), $"{what} expected {expected:R}, got {actual:R}");
        }
    }
}
