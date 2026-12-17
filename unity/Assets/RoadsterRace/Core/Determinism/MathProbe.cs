using System;
using System.Runtime.CompilerServices;

namespace RoadsterRace.Core.Determinism
{
    /// <summary>One probed operation: its inputs come from <see cref="MathProbe.Draw"/> with exponents in [MinExponent, MaxExponent].</summary>
    public sealed class ProbeOperation
    {
        public ProbeOperation(string id, int arity, int minExponent, int maxExponent, Func<double, double, double, double, double> run)
        {
            Id = id;
            Arity = arity;
            MinExponent = minExponent;
            MaxExponent = maxExponent;
            Run = run;
        }

        public ProbeOperation(string id, int arity, int minExponent, int maxExponent, Func<double[], double> run)
            : this(id, arity, minExponent, maxExponent, (Func<double, double, double, double, double>)null)
        {
            RunArray = run;
        }

        public string Id { get; }
        public int Arity { get; }
        public int MinExponent { get; }
        public int MaxExponent { get; }
        public Func<double, double, double, double, double> Run { get; }
        internal Func<double[], double> RunArray { get; }
    }

    /// <summary>Output of one operation: a hash of every input, a hash per block of outputs, and the first outputs as raw bits.</summary>
    public sealed class OperationResult
    {
        public string Id;
        public int Arity;
        public string InputHash;
        public string[] BlockHashes;
        public long[] Sample;
    }

    public sealed class ProbeResult
    {
        public long[] Constants;
        public long[] Witnesses;
        public OperationResult[] Operations;
        public long[] Drift;
    }

    /// <summary>
    /// U1.6: the floating-point operations the race simulation uses, run on identical inputs so two platforms can be compared
    /// bit for bit. Inputs are assembled from integer arithmetic only (never from floating-point arithmetic, which is what is
    /// being tested). tools/duel-audit/math-probe.mjs is the JavaScript twin: change both together and raise
    /// <see cref="Version"/>. This is a measurement, not part of the simulation port (NET-02).
    /// </summary>
    public static class MathProbe
    {
        public const int Version = 2;
        public const int BlockSize = 4096;
        public const int Blocks = 64;
        public const int SampleSize = 2048;

        private const double TwoPi = Math.PI * 2;

        // Minimax coefficients of the fdlibm sine and cosine kernels, and pi/2 split so that n * PiOver2High is exact.
        private const double S1 = -1.66666666666666324348e-01, S2 = 8.33333333332248946124e-03, S3 = -1.98412698298579493134e-04;
        private const double S4 = 2.75573137070700676789e-06, S5 = -2.50507602534068634195e-08, S6 = 1.58969099521155010221e-10;
        private const double C1 = 4.16666666666666019037e-02, C2 = -1.38888888888741095749e-03, C3 = 2.48015872894767294178e-05;
        private const double C4 = -2.75573143513906633035e-07, C5 = 2.08757232129817482790e-09, C6 = -1.13596475577881948265e-11;
        private const double PiOver2High = 1.57079632673412561417e+00, PiOver2Low = 6.07710050650619224932e-11, TwoOverPi = 6.36619772367581382433e-01;

        /// <summary>Literals as the compiler stored them; a difference here would explain every later one.</summary>
        private static readonly double[] ConstantValues =
        {
            Math.PI, 1.0 / 60.0, 0.1, 45.0, 0.12, S1, S2, S3, S4, S5, S6, C1, C2, C3, C4, C5, C6, PiOver2High, PiOver2Low, TwoOverPi,
        };

        /// <summary>Edge inputs: zeros, units, quarter turns, the smallest subnormal, one ulp above 1, large, infinite and NaN.</summary>
        private static readonly long[] EdgeBits =
        {
            0L, unchecked((long)0x8000000000000000UL), 0x3FF0000000000000L, unchecked((long)0xBFF0000000000000UL),
            0x3FE0000000000000L, unchecked((long)0xBFE0000000000000UL), 0x3FF921FB54442D18L, 0x400921FB54442D18L,
            unchecked((long)0xC00921FB54442D18UL), 1L, 0x3FF0000000000001L, 0x7FE0000000000000L, 0x7FF0000000000000L,
            0x7FF8000000000000L,
        };

        private static readonly double[] Q146Edges = CreateQ146Edges();

        private static double[] CreateQ146Edges()
        {
            long[] extraBits =
            {
                unchecked((long)0x8000000000000001UL), 0x3FDFFFFFFFFFFFFFL, unchecked((long)0xBFDFFFFFFFFFFFFFUL),
                unchecked((long)0xBFE0000000000001UL), 0x3FF8000000000000L, unchecked((long)0xBFF8000000000000UL),
                unchecked((long)0xFFF0000000000000UL), 0x7FEFFFFFFFFFFFFFL, 0x0010000000000000L, 0x3FE921FB54442D18L,
            };
            double[] boundaries = { 1647098.9999999998, 1647099, -745.1332191019411, 709.782712893384 };
            var edges = new double[EdgeBits.Length + extraBits.Length + boundaries.Length];
            Array.ConvertAll(EdgeBits, BitConverter.Int64BitsToDouble).CopyTo(edges, 0);
            Array.ConvertAll(extraBits, BitConverter.Int64BitsToDouble).CopyTo(edges, EdgeBits.Length);
            boundaries.CopyTo(edges, EdgeBits.Length + extraBits.Length);
            return edges;
        }

        public static readonly string[] WitnessNames = { "madd", "maddCast", "maddCall", "lerp", "dotFirst", "dotSecond" };

        public static readonly ProbeOperation[] Operations =
        {
            new ProbeOperation("add", 2, -12, 12, (a, b, c, d) => a + b),
            new ProbeOperation("sub", 2, -12, 12, (a, b, c, d) => a - b),
            new ProbeOperation("mul", 2, -12, 12, (a, b, c, d) => a * b),
            new ProbeOperation("div", 2, -12, 12, (a, b, c, d) => a / b),
            new ProbeOperation("rem", 2, -8, 9, (a, b, c, d) => a % b),
            new ProbeOperation("sqrt", 1, -20, 20, (a, b, c, d) => Math.Sqrt(Math.Abs(a))),
            new ProbeOperation("floor", 1, -4, 20, (a, b, c, d) => Math.Floor(a)),
            new ProbeOperation("ceil", 1, -4, 20, (a, b, c, d) => Math.Ceiling(a)),
            new ProbeOperation("round", 1, -4, 20, (a, b, c, d) => SharedMath.Round(a)),
            new ProbeOperation("min", 2, -12, 12, (a, b, c, d) => Math.Min(a, b)),
            new ProbeOperation("max", 2, -12, 12, (a, b, c, d) => Math.Max(a, b)),
            new ProbeOperation("madd", 3, -8, 8, (a, b, c, d) => a * b + c),
            new ProbeOperation("maddCast", 3, -8, 8, (a, b, c, d) => (double)(a * b) + c),
            new ProbeOperation("maddCall", 3, -8, 8, (a, b, c, d) => Product(a, b) + c),
            new ProbeOperation("lerp", 3, -8, 8, (a, b, c, d) => a + (b - a) * c),
            new ProbeOperation("dot", 4, -8, 8, (a, b, c, d) => a * b + c * d),
            new ProbeOperation("angleDelta", 2, -8, 5, (a, b, c, d) => AngleDelta(a, b)),
            new ProbeOperation("hypotSqrt", 2, -8, 9, (a, b, c, d) => Math.Sqrt(a * a + b * b)),
            // The C# form a port would use; the JavaScript twin runs Math.hypot here, which is what src/core calls.
            new ProbeOperation("hypot", 2, -8, 9, (a, b, c, d) => Math.Sqrt(a * a + b * b)),
            new ProbeOperation("sin", 1, -12, 5, (a, b, c, d) => Math.Sin(a)),
            new ProbeOperation("cos", 1, -12, 5, (a, b, c, d) => Math.Cos(a)),
            new ProbeOperation("atan2", 2, -8, 9, (a, b, c, d) => Math.Atan2(a, b)),
            new ProbeOperation("exp", 1, -12, 2, (a, b, c, d) => Math.Exp(a)),
            new ProbeOperation("sinShared", 1, -12, 5, (a, b, c, d) => SharedSin(a)),
            new ProbeOperation("sinSharedStrict", 1, -12, 5, (a, b, c, d) => SharedSinStrict(a)),
            new ProbeOperation("q146Sin", 1, -1022, 1023, (a, b, c, d) => SharedMath.Sin(a)),
            new ProbeOperation("q146Cos", 1, -1022, 1023, (a, b, c, d) => SharedMath.Cos(a)),
            new ProbeOperation("q146Atan2", 2, -1022, 1023, (a, b, c, d) => SharedMath.Atan2(a, b)),
            new ProbeOperation("q146Exp", 1, -12, 9, (a, b, c, d) => SharedMath.Exp(a)),
            new ProbeOperation("q146Hypot", 2, -1022, 1023, (a, b, c, d) => SharedMath.Hypot(a, b)),
            new ProbeOperation("q146Round", 1, -52, 52, (a, b, c, d) => SharedMath.Round(a)),
            new ProbeOperation("q146Min", 2, -12, 12, (a, b, c, d) => SharedMath.Min(a, b)),
            new ProbeOperation("q146Max", 2, -12, 12, (a, b, c, d) => SharedMath.Max(a, b)),
            new ProbeOperation("q146MinArray", 5, -12, 12, values => SharedMath.Min(values)),
            new ProbeOperation("q146MaxArray", 5, -12, 12, values => SharedMath.Max(values)),
            new ProbeOperation("q146MinEmpty", 0, 0, 0, values => SharedMath.Min(values)),
            new ProbeOperation("q146MaxEmpty", 0, 0, 0, values => SharedMath.Max(values)),
        };

        public static ProbeResult Run()
        {
            var operations = new OperationResult[Operations.Length];
            for (int i = 0; i < operations.Length; i++)
            {
                operations[i] = RunOperation(Operations[i], i);
            }
            return new ProbeResult
            {
                Constants = Array.ConvertAll(ConstantValues, Bits),
                Witnesses = RunWitnesses(),
                Operations = operations,
                Drift = DriftProbe.Run(),
            };
        }

        public static OperationResult RunOperation(ProbeOperation operation, int index)
        {
            uint seed = unchecked(0x9E3779B9u * (uint)(index + 1));
            var inputs = new ProbeHash(0);
            var blocks = new string[Blocks];
            var sample = new long[SampleSize];
            var v = new double[operation.RunArray == null ? 4 : operation.Arity];
            bool q146 = operation.Id.StartsWith("q146", StringComparison.Ordinal);
            double[] edges = q146 ? Q146Edges : Array.ConvertAll(EdgeBits, BitConverter.Int64BitsToDouble);
            int edgeCases = operation.Arity == 1 ? edges.Length
                : operation.Arity == 2 || (q146 && operation.Arity > 2) ? edges.Length * edges.Length : 0;
            int n = 0;
            for (int block = 0; block < Blocks; block++)
            {
                var outputs = new ProbeHash(0);
                for (int i = 0; i < BlockSize; i++, n++)
                {
                    for (int k = 0; k < operation.Arity; k++)
                    {
                        if (n < edgeCases)
                        {
                            v[k] = edges[k == 0 ? n % edges.Length : k == 1 ? n / edges.Length : k % 2];
                        }
                        else
                        {
                            v[k] = Draw(ref seed, operation.MinExponent, operation.MaxExponent);
                        }
                        inputs.Add(Bits(v[k]));
                    }
                    long result = Bits(operation.RunArray == null ? operation.Run(v[0], v[1], v[2], v[3]) : operation.RunArray(v));
                    outputs.Add(result);
                    if (n < SampleSize)
                    {
                        sample[n] = result;
                    }
                }
                blocks[block] = outputs.ToString();
            }
            return new OperationResult { Id = operation.Id, Arity = operation.Arity, InputHash = inputs.ToString(), BlockHashes = blocks, Sample = sample };
        }

        /// <summary>
        /// With m = 1 + 2^-27, m * m is 1 + 2^-26 + 2^-54, which rounds to 1 + 2^-26. Subtracting 1 + 2^-26 gives exactly 0 when
        /// the product is rounded first and 2^-54 when multiply and add are fused into one rounding.
        /// </summary>
        private static long[] RunWitnesses()
        {
            double m = BitConverter.Int64BitsToDouble(0x3FF0000002000000L);
            double minus = BitConverter.Int64BitsToDouble(unchecked((long)0xBFF0000004000000UL));
            double lerpEnd = BitConverter.Int64BitsToDouble(unchecked((long)0xBE40000000000000UL)); // -2^-27, so (b - a) is m exactly
            double one = BitConverter.Int64BitsToDouble(0x3FF0000000000000L);
            return new[]
            {
                Bits(Find("madd").Run(m, m, minus, 0)),
                Bits(Find("maddCast").Run(m, m, minus, 0)),
                Bits(Find("maddCall").Run(m, m, minus, 0)),
                Bits(Find("lerp").Run(minus, lerpEnd, m, 0)),
                Bits(Find("dot").Run(m, m, one, minus)),
                Bits(Find("dot").Run(one, minus, m, m)),
            };
        }

        private static ProbeOperation Find(string id)
        {
            return Array.Find(Operations, o => o.Id == id);
        }

        /// <summary>Bits with every NaN made canonical, as the race state hash does (docs/NET_PROTOCOL_V1.md section 8).</summary>
        public static long Bits(double value)
        {
            return double.IsNaN(value) ? 0x7FF8000000000000L : BitConverter.DoubleToInt64Bits(value);
        }

        /// <summary>A random sign, exponent and 52-bit mantissa, from three xorshift32 draws.</summary>
        public static double Draw(ref uint seed, int minExponent, int maxExponent)
        {
            uint first = Next(ref seed), high = Next(ref seed), low = Next(ref seed);
            uint exponent = (uint)(1023 + minExponent) + (first & 0x7FFFFFFFu) % (uint)(maxExponent - minExponent + 1);
            ulong bits = ((ulong)((first & 0x80000000u) | (exponent << 20) | (high & 0xFFFFFu)) << 32) | low;
            return BitConverter.Int64BitsToDouble(unchecked((long)bits));
        }

        private static uint Next(ref uint seed)
        {
            seed ^= seed << 13;
            seed ^= seed >> 17;
            seed ^= seed << 5;
            return seed;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static double Product(double a, double b)
        {
            return a * b;
        }

        internal static double AngleDelta(double from, double to)
        {
            double v = to - from + Math.PI;
            return (v % TwoPi + TwoPi) % TwoPi - Math.PI;
        }

        /// <summary>A sine built only from + - * and floor: would one shared C# function agree where the platforms' own do not?</summary>
        private static double SharedSin(double x)
        {
            if (!(Math.Abs(x) < 100000)) return double.NaN;
            double n = Math.Floor(x * TwoOverPi + 0.5);
            double r = x - n * PiOver2High - n * PiOver2Low, z = r * r;
            int quadrant = (int)n & 3;
            double value = (quadrant & 1) == 0
                ? r + r * z * (S1 + z * (S2 + z * (S3 + z * (S4 + z * (S5 + z * S6)))))
                : 1 - 0.5 * z + z * z * (C1 + z * (C2 + z * (C3 + z * (C4 + z * (C5 + z * C6)))));
            return (quadrant & 2) == 0 ? value : -value;
        }

        /// <summary>The same sine with every product behind a call, so no compiler can fuse it with the following addition.</summary>
        private static double SharedSinStrict(double x)
        {
            if (!(Math.Abs(x) < 100000)) return double.NaN;
            double n = Math.Floor(Product(x, TwoOverPi) + 0.5);
            double r = x - Product(n, PiOver2High) - Product(n, PiOver2Low), z = Product(r, r);
            int quadrant = (int)n & 3;
            double value;
            if ((quadrant & 1) == 0)
            {
                double p = S5 + Product(z, S6);
                p = S4 + Product(z, p);
                p = S3 + Product(z, p);
                p = S2 + Product(z, p);
                p = S1 + Product(z, p);
                value = r + Product(Product(r, z), p);
            }
            else
            {
                double p = C5 + Product(z, C6);
                p = C4 + Product(z, p);
                p = C3 + Product(z, p);
                p = C2 + Product(z, p);
                p = C1 + Product(z, p);
                value = 1 - Product(0.5, z) + Product(Product(z, z), p);
            }
            return (quadrant & 2) == 0 ? value : -value;
        }
    }

    /// <summary>Two 32-bit multiplicative lanes over 32-bit words: exact and quick in both C# and JavaScript. Not cryptographic.</summary>
    public struct ProbeHash
    {
        private uint _a;
        private uint _b;

        public ProbeHash(uint seed)
        {
            _a = 0x811C9DC5u ^ seed;
            _b = 0x9747B28Cu ^ seed;
        }

        public void Add(long bits)
        {
            Word(unchecked((uint)bits));
            Word(unchecked((uint)((ulong)bits >> 32)));
        }

        private void Word(uint word)
        {
            unchecked
            {
                _a = (_a ^ word) * 16777619u;
                _b = (((_b << 13) | (_b >> 19)) ^ word) * 0x85EBCA6Bu;
            }
        }

        public override string ToString()
        {
            return _a.ToString("x8") + _b.ToString("x8");
        }
    }
}
