using System;
using System.Numerics;

namespace RoadsterRace.Core.Tests
{
    /// <summary>
    /// Reference values for <see cref="SharedMathTests"/> from integer fixed-point arithmetic with 256 fraction bits (pi with
    /// 1,500), independent of every floating-point library. Each method returns the error of a result in ulps of the true value.
    /// </summary>
    internal static class HighPrecision
    {
        private const int Bits = 256;
        private const int PiBits = 1500;
        private static readonly BigInteger One = BigInteger.One << Bits;
        private static readonly BigInteger HalfPi = (16 * InverseArctangent(5) - 4 * InverseArctangent(239)) >> 1; // Machin
        private static readonly BigInteger Ln2 = NaturalLogOfTwo();

        public static double SinError(double got, double x) => TrigError(got, x, 0);

        public static double CosError(double got, double x) => TrigError(got, x, 1);

        public static double ExpError(double got, double x)
        {
            BigInteger value = Fixed(x, Bits);
            BigInteger k = Nearest(value, Ln2);
            BigInteger r = value - k * Ln2, term = One, sum = One;
            for (int i = 1; !term.IsZero; i++)
            {
                term = Shift(term * r, -Bits) / i;
                sum += term;
            }
            return Error(got, sum, (int)k - Bits);
        }

        /// <summary>With got as the angle, tan(true - got) follows from its sine and cosine, and the difference is tiny.</summary>
        public static double Atan2Error(double got, double y, double x)
        {
            SinCos(got, out BigInteger sin, out BigInteger cos);
            int exponent = Math.Min(Exponent(y), Exponent(x));
            BigInteger yInteger = Fixed(y, -exponent), xInteger = Fixed(x, -exponent);
            BigInteger across = yInteger * cos - xInteger * sin, along = xInteger * cos + yInteger * sin;
            if (along.Sign <= 0) return double.PositiveInfinity; // more than a quarter turn away
            BigInteger delta = (across << Bits) / along;
            return Math.Abs((double)delta * Math.Pow(2, -Bits)) / Ulp(got, got > 0 ? delta.Sign : -delta.Sign);
        }

        public static double HypotError(double got, double x, double z)
        {
            int exponent = Math.Min(Exponent(got), Math.Min(Exponent(x), Exponent(z)));
            BigInteger a = Fixed(x, -exponent), b = Fixed(z, -exponent), g = Fixed(got, -exponent);
            BigInteger difference = a * a + b * b - g * g; // (true - got) * (true + got)
            double error = (double)((difference << 64) / (2 * g)) * Math.Pow(2, -64); // in units of 2^exponent
            return Math.Abs(error) / Math.Pow(2, UlpExponent(got, difference.Sign) - exponent);
        }

        private static double TrigError(double got, double x, int quarter)
        {
            Reduce(x, out BigInteger r, out int quadrant);
            Series(r, out BigInteger sin, out BigInteger cos);
            return Error(got, Pick(sin, cos, quadrant + quarter), -Bits);
        }

        private static void SinCos(double x, out BigInteger sin, out BigInteger cos)
        {
            Reduce(x, out BigInteger r, out int quadrant);
            Series(r, out BigInteger s, out BigInteger c);
            sin = Pick(s, c, quadrant);
            cos = Pick(s, c, quadrant + 1);
        }

        private static BigInteger Pick(BigInteger sin, BigInteger cos, int quadrant)
        {
            BigInteger value = (quadrant & 1) == 0 ? sin : cos;
            return (quadrant & 2) == 0 ? value : -value;
        }

        private static void Reduce(double x, out BigInteger r, out int quadrant)
        {
            BigInteger value = Fixed(x, PiBits), n = Nearest(value, HalfPi);
            quadrant = (int)(n & 3);
            r = Shift(value - n * HalfPi, Bits - PiBits);
        }

        private static void Series(BigInteger r, out BigInteger sin, out BigInteger cos)
        {
            BigInteger term = One;
            sin = BigInteger.Zero;
            cos = One;
            for (int i = 1; !term.IsZero; i++)
            {
                term = Shift(term * r, -Bits) / i;
                BigInteger signed = (i & 2) == 0 ? term : -term;
                if ((i & 1) == 0) cos += signed; else sin += signed;
            }
        }

        /// <summary>|got - value * 2^scale| in ulps of the true value.</summary>
        private static double Error(double got, BigInteger value, int scale)
        {
            int ulp = Math.Max((int)BigInteger.Abs(value).GetBitLength() + scale - 53, -1074);
            BigInteger difference = Fixed(got, -scale) - value;
            return Math.Abs((double)difference) * Math.Pow(2, scale - ulp);
        }

        /// <summary>The spacing on the side of got where the true value lies (sign: away from zero or towards it).</summary>
        private static int UlpExponent(double got, int sign)
        {
            int exponent = Exponent(got);
            bool powerOfTwo = (BitConverter.DoubleToInt64Bits(got) & 0xFFFFFFFFFFFFFL) == 0;
            return powerOfTwo && sign < 0 && exponent > -1074 ? exponent - 1 : exponent;
        }

        private static double Ulp(double got, int sign) => Math.Pow(2, UlpExponent(got, sign));

        private static int Exponent(double value) => Math.Max((int)((BitConverter.DoubleToInt64Bits(value) >> 52) & 0x7FF), 1) - 1075;

        private static BigInteger Fixed(double value, int fractionBits)
        {
            long bits = BitConverter.DoubleToInt64Bits(value);
            long mantissa = bits & 0xFFFFFFFFFFFFFL;
            if (((bits >> 52) & 0x7FF) != 0) mantissa |= 0x10000000000000L;
            return Shift(bits < 0 ? -mantissa : mantissa, Exponent(value) + fractionBits);
        }

        private static BigInteger Shift(BigInteger value, int left) => left >= 0 ? value << left : value >> -left;

        private static BigInteger Nearest(BigInteger value, BigInteger unit)
        {
            BigInteger twice = 2 * value + unit, quotient = BigInteger.DivRem(twice, 2 * unit, out BigInteger rest);
            return rest.Sign < 0 ? quotient - 1 : quotient;
        }

        private static BigInteger InverseArctangent(int n)
        {
            BigInteger power = (BigInteger.One << PiBits) / n, sum = power;
            for (int i = 3; !power.IsZero; i += 2)
            {
                power /= n * n;
                sum += (i & 2) != 0 ? -(power / i) : power / i;
            }
            return sum;
        }

        private static BigInteger NaturalLogOfTwo()
        {
            BigInteger power = One, sum = BigInteger.Zero; // sum of 1 / (i * 2^i)
            for (int i = 1; !power.IsZero; i++)
            {
                power >>= 1;
                sum += power / i;
            }
            return sum;
        }
    }
}
