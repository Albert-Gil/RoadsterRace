using System;

namespace RoadsterRace.Core.Determinism
{
    /// <summary>
    /// U2.R.1 (Q146): the eight Math functions whose results differ between platforms, written so that iPhone, server and
    /// CI give the same bits. The simulation port calls these, never the Math versions. Only IEEE basic operations are used
    /// (+ - * /, sqrt, floor, comparisons) plus exact integer work; no platform library function and no fused multiply-add.
    /// The order of operations is part of the contract: the JavaScript twin (U2.R.2) repeats it line by line, so any edit
    /// changes the specification in dotnet/README.md and every recorded corpus.
    /// </summary>
    // Sine, cosine, arctangent and exponential are adapted from fdlibm:
    // Copyright (C) 1993 by Sun Microsystems, Inc. All rights reserved. Developed at SunPro, a Sun Microsystems, Inc.
    // business. Permission to use, copy, modify, and distribute this software is freely granted, provided that this
    // notice is preserved.
    public static class SharedMath
    {
        private const double PiHigh = 3.14159265358979311600e+00, PiLow = 1.22464679914735320717e-16;
        private const double PiOver2 = 1.57079632679489655800e+00, PiOver2Tail = 6.12323399573676603587e-17;
        private const double PiOver4 = 7.85398163397448278999e-01, ThreePiOver4 = 2.35619449019234483700e+00;
        private const double TwoOverPi = 6.36619772367581382433e-01;

        // pi/2 in three 33-bit parts and a tail: n * part is exact for n up to 2^20.
        private const double Part1 = 1.57079632673412561417e+00, Part2 = 6.07710050630396597660e-11;
        private const double Part3 = 2.02226624871116645580e-21, Part3Tail = 8.47842766036889956997e-32;
        private const double MediumLimit = 1647099.0; // just under 2^20 * pi/2

        private const double S1 = -1.66666666666666324348e-01, S2 = 8.33333333332248946124e-03, S3 = -1.98412698298579493134e-04;
        private const double S4 = 2.75573137070700676789e-06, S5 = -2.50507602534068634195e-08, S6 = 1.58969099521155010221e-10;
        private const double C1 = 4.16666666666666019037e-02, C2 = -1.38888888888741095749e-03, C3 = 2.48015872894767294178e-05;
        private const double C4 = -2.75573143513906633035e-07, C5 = 2.08757232129817482790e-09, C6 = -1.13596475577881948265e-11;

        private const double A0 = 3.33333333333329318027e-01, A1 = -1.99999999998764832476e-01, A2 = 1.42857142725034663711e-01;
        private const double A3 = -1.11111104054623557880e-01, A4 = 9.09088713343650656196e-02, A5 = -7.69187620504482999495e-02;
        private const double A6 = 6.66107313738753120669e-02, A7 = -5.83357013379057348645e-02, A8 = 4.97687799461593236017e-02;
        private const double A9 = -3.65315727442169155270e-02, A10 = 1.62858201153657823623e-02;
        private const double AtanHalf = 4.63647609000806093515e-01, AtanHalfTail = 2.26987774529616870924e-17;
        private const double AtanOneTail = 3.06161699786838301793e-17;
        private const double AtanThreeHalves = 9.82793723247329054082e-01, AtanThreeHalvesTail = 1.39033110312309984516e-17;

        private const double E1 = 1.66666666666666019037e-01, E2 = -2.77777777770155933842e-03, E3 = 6.61375632143793436117e-05;
        private const double E4 = -1.65339022054652515390e-06, E5 = 4.13813679705723846039e-08;
        private const double Ln2High = 6.93147180369123816490e-01, Ln2Low = 1.90821492927058770002e-10;
        private const double OneOverLn2 = 1.44269504088896338700e+00;
        private const double ExpOverflow = 7.09782712893383973096e+02, ExpUnderflow = -7.45133219101941108420e+02;

        private const double TwoPowMinus24 = 1.0 / 16777216.0;
        private const double TwoPowMinus27 = 1.0 / 134217728.0;
        private const double TwoPow60 = 1152921504606846976.0;
        private const double SplitFactor = 134217729.0; // 2^27 + 1 (Dekker)

        /// <summary>2/pi in base 2^24, for angles past <see cref="MediumLimit"/>.</summary>
        private static readonly int[] TwoOverPiDigits =
        {
            0xA2F983, 0x6E4E44, 0x1529FC, 0x2757D1, 0xF534DD, 0xC0DB62, 0x95993C, 0x439041, 0xFE5163, 0xABDEBB,
            0xC561B7, 0x246E3A, 0x424DD2, 0xE00649, 0x2EEA09, 0xD1921C, 0xFE1DEB, 0x1CB129, 0xA73EE8, 0x8235F5,
            0x2EBB44, 0x84E99C, 0x7026B4, 0x5F7E41, 0x3991D6, 0x398353, 0x39F49C, 0x845F8B, 0xBDF928, 0x3B1FF8,
            0x97FFDE, 0x05980F, 0xEF2F11, 0x8B5A0A, 0x6D1F6D, 0x367ECF, 0x27CB09, 0xB74F46, 0x3F669E, 0x5FEA2D,
            0x7527BA, 0xC7EBE5, 0xF17B3D, 0x0739F7, 0x8A5292, 0xEA6BFB, 0x5FB11F, 0x8D5D08, 0x560330, 0x46FC7B,
            0x6BABF0, 0xCFBC20,
        };

        public static double Sin(double x)
        {
            double a = Math.Abs(x);
            if (a <= PiOver4) return a < TwoPowMinus27 ? x : SinKernel(x, 0.0); // tiny: keeps -0 and subnormals
            if (!(a <= double.MaxValue)) return double.NaN;
            int quadrant = Reduce(a, out double high, out double low);
            double value = (quadrant & 1) == 0 ? SinKernel(high, low) : CosKernel(high, low);
            if ((quadrant & 2) != 0) value = -value;
            return x < 0.0 ? -value : value;
        }

        public static double Cos(double x)
        {
            double a = Math.Abs(x);
            if (a <= PiOver4) return CosKernel(a, 0.0);
            if (!(a <= double.MaxValue)) return double.NaN;
            int quadrant = Reduce(a, out double high, out double low);
            double value = (quadrant & 1) == 0 ? CosKernel(high, low) : SinKernel(high, low);
            return quadrant == 1 || quadrant == 2 ? -value : value;
        }

        /// <summary>Angle of (x, y) in [-pi, pi]. Signed zeros choose the side of the branch cut, as in JavaScript and IEEE 754.</summary>
        public static double Atan2(double y, double x)
        {
            if (double.IsNaN(x) || double.IsNaN(y)) return double.NaN;
            bool left = x < 0.0 || (x == 0.0 && 1.0 / x < 0.0);
            if (y == 0.0)
            {
                if (!left) return y;
                return 1.0 / y < 0.0 ? -PiHigh : PiHigh;
            }
            double ratio = Math.Abs(y / x), magnitude;
            if (double.IsInfinity(y) && double.IsInfinity(x))
            {
                magnitude = left ? ThreePiOver4 : PiOver4;
            }
            else if (ratio > TwoPow60) // also x = 0 and y = infinity
            {
                magnitude = PiOver2;
            }
            else
            {
                magnitude = AtanPositive(ratio);
                if (left) magnitude = PiHigh - (magnitude - PiLow);
            }
            return y < 0.0 ? -magnitude : magnitude;
        }

        public static double Exp(double x)
        {
            if (double.IsNaN(x)) return double.NaN;
            if (x > ExpOverflow) return double.PositiveInfinity;
            if (x < ExpUnderflow) return 0.0;
            double n = Math.Floor(x * OneOverLn2 + 0.5);
            double high = x - n * Ln2High;
            double low = n * Ln2Low;
            double r = high - low;
            double t = r * r;
            double c = r - t * (E1 + t * (E2 + t * (E3 + t * (E4 + t * E5))));
            double y = 1.0 - ((low - (r * c) / (2.0 - c)) - high);
            int k = (int)n;
            if (k > 1023) return y * 2.0 * PowerOfTwo(k - 1);
            if (k >= -1021) return y * PowerOfTwo(k);
            return y * PowerOfTwo(k + 1000) * PowerOfTwo(-1000); // the last product rounds once into the subnormals
        }

        /// <summary>sqrt(x*x + z*z), rescaled only where the squares would overflow or underflow. An infinity beats a NaN.</summary>
        public static double Hypot(double x, double z)
        {
            double sum = x * x + z * z;
            if (sum >= 1e-270 && sum <= 1e300) return Math.Sqrt(sum);
            if (double.IsInfinity(x) || double.IsInfinity(z)) return double.PositiveInfinity;
            if (double.IsNaN(sum)) return double.NaN;
            double up = PowerOfTwo(600), down = PowerOfTwo(-600);
            if (sum > 1.0)
            {
                x *= down;
                z *= down;
                return Math.Sqrt(x * x + z * z) * up;
            }
            x *= up;
            z *= up;
            return Math.Sqrt(x * x + z * z) * down;
        }

        /// <summary>JavaScript Math.round: ties go toward +infinity, and [-0.5, -0] gives -0.</summary>
        public static double Round(double x)
        {
            if (!(Math.Abs(x) < 4503599627370496.0)) return double.IsNaN(x) ? double.NaN : x; // 2^52 and up are integers
            double floor = Math.Floor(x);
            double value = x - floor >= 0.5 ? floor + 1.0 : floor;
            return value == 0.0 ? x * 0.0 : value; // the zero takes the sign of x
        }

        /// <summary>The smaller value; -0 is below +0 and any NaN gives NaN.</summary>
        public static double Min(double a, double b)
        {
            if (a < b) return a;
            if (b < a) return b;
            if (a == b) return 1.0 / a < 0.0 ? a : b;
            return double.NaN;
        }

        public static double Min(double a, double b, double c) => Min(Min(a, b), c);

        public static double Min(double a, double b, double c, double d, double e) => Min(Min(Min(Min(a, b), c), d), e);

        /// <summary>Left fold; arrays convert implicitly. No values gives +infinity, like JavaScript.</summary>
        public static double Min(ReadOnlySpan<double> values)
        {
            double result = double.PositiveInfinity;
            for (int i = 0; i < values.Length; i++) result = Min(result, values[i]);
            return result;
        }

        /// <summary>The larger value; +0 is above -0 and any NaN gives NaN.</summary>
        public static double Max(double a, double b)
        {
            if (a > b) return a;
            if (b > a) return b;
            if (a == b) return 1.0 / a < 0.0 ? b : a;
            return double.NaN;
        }

        public static double Max(double a, double b, double c) => Max(Max(a, b), c);

        public static double Max(double a, double b, double c, double d, double e) => Max(Max(Max(Max(a, b), c), d), e);

        /// <summary>Left fold; arrays convert implicitly. No values gives -infinity, like JavaScript.</summary>
        public static double Max(ReadOnlySpan<double> values)
        {
            double result = double.NegativeInfinity;
            for (int i = 0; i < values.Length; i++) result = Max(result, values[i]);
            return result;
        }

        /// <summary>Sine of high + low for |high| up to about pi/4.</summary>
        private static double SinKernel(double high, double low)
        {
            double z = high * high;
            double w = z * z;
            double r = S2 + z * (S3 + z * S4) + z * w * (S5 + z * S6);
            double v = z * high;
            return high - ((z * (0.5 * low - v * r) - low) - v * S1);
        }

        /// <summary>Cosine of high + low for |high| up to about pi/4.</summary>
        private static double CosKernel(double high, double low)
        {
            double z = high * high;
            double w = z * z;
            double r = z * (C1 + z * (C2 + z * C3)) + w * w * (C4 + z * (C5 + z * C6));
            double half = 0.5 * z;
            double top = 1.0 - half;
            return top + (((1.0 - top) - half) + (z * r - high * low));
        }

        /// <summary>Takes a (positive, finite) minus the nearest multiple of pi/2 as high + low; returns the quadrant, 0 to 3.</summary>
        private static int Reduce(double a, out double high, out double low)
        {
            if (a >= MediumLimit) return ReduceLarge(a, out high, out low);
            double n = Math.Floor(a * TwoOverPi + 0.5);
            double first = a - n * Part1; // exact
            double second = TwoSum(first, -(n * Part2), out double error2);
            double third = TwoSum(second, -(n * Part3), out double error3);
            double tail = (error2 + error3) - n * Part3Tail;
            high = third + tail;
            low = (third - high) + tail;
            return (int)n & 3;
        }

        /// <summary>
        /// Payne-Hanek for large angles: multiplies by enough digits of 2/pi that only the quadrant and 192 fraction bits
        /// are formed. All digit work is exact in integers below 2^53.
        /// </summary>
        private static int ReduceLarge(double a, out double high, out double low)
        {
            long bits = BitConverter.DoubleToInt64Bits(a);
            long mantissa = (bits & 0xFFFFFFFFFFFFFL) | 0x10000000000000L;
            int exponent = (int)(bits >> 52) - 1075; // a = mantissa * 2^exponent, exponent from -32 to 971
            int block = exponent >= 0 ? exponent / 24 : -((23 - exponent) / 24);
            int shift = exponent - 24 * block;

            // mantissa * 2^shift in base 2^24.
            long part = (mantissa & 0xFFFFFF) << shift;
            long m0 = part & 0xFFFFFF;
            part = (((mantissa >> 24) & 0xFFFFFF) << shift) + (part >> 24);
            long m1 = part & 0xFFFFFF;
            part = ((mantissa >> 48) << shift) + (part >> 24);
            long m2 = part & 0xFFFFFF;
            long m3 = part >> 24;

            // Digit 0 is the integer part modulo 2^24, digits 1 to 8 the fraction; carry runs from the last digit up.
            double z = 0.0, zError = 0.0, scale = 1.0;
            var digits = new long[9];
            long carry = 0;
            for (int k = 8; k >= 0; k--)
            {
                int i = block - 1 + k;
                long sum = carry + m0 * Digit(i) + m1 * Digit(i + 1) + m2 * Digit(i + 2) + m3 * Digit(i + 3);
                digits[k] = sum & 0xFFFFFF;
                carry = sum >> 24;
            }
            int quadrant = (int)(digits[0] & 3);
            if (digits[1] >= 0x800000) // nearest multiple: the fraction becomes negative
            {
                digits[1] -= 0x1000000;
                quadrant = (quadrant + 1) & 3;
            }
            for (int k = 1; k <= 8; k++)
            {
                scale *= TwoPowMinus24;
                z = TwoSum(z, digits[k] * scale, out double error);
                zError += error;
            }

            // (z + zError) * pi/2.
            double product = z * PiOver2;
            double split = SplitFactor * z, zTop = split - (split - z), zRest = z - zTop;
            split = SplitFactor * PiOver2;
            double pTop = split - (split - PiOver2), pRest = PiOver2 - pTop;
            double productError = ((zTop * pTop - product) + zTop * pRest + zRest * pTop) + zRest * pRest;
            double tail = productError + (z * PiOver2Tail + zError * PiOver2);
            high = product + tail;
            low = (product - high) + tail;
            return quadrant;
        }

        private static long Digit(int index) => index < 0 ? 0 : TwoOverPiDigits[index];

        /// <summary>a + b rounded, with the exact rounding error (Knuth).</summary>
        private static double TwoSum(double a, double b, out double error)
        {
            double sum = a + b;
            double other = sum - a;
            error = (a - (sum - other)) + (b - other);
            return sum;
        }

        /// <summary>Arctangent of q, from 0 to 2^60.</summary>
        private static double AtanPositive(double q)
        {
            double high, low, t;
            if (q < 0.4375)
            {
                return q - q * AtanSeries(q);
            }
            if (q < 0.6875)
            {
                high = AtanHalf;
                low = AtanHalfTail;
                t = (2.0 * q - 1.0) / (2.0 + q);
            }
            else if (q < 1.1875)
            {
                high = PiOver4;
                low = AtanOneTail;
                t = (q - 1.0) / (q + 1.0);
            }
            else if (q < 2.4375)
            {
                high = AtanThreeHalves;
                low = AtanThreeHalvesTail;
                t = (q - 1.5) / (1.0 + 1.5 * q);
            }
            else
            {
                high = PiOver2;
                low = PiOver2Tail;
                t = -1.0 / q;
            }
            return high - ((t * AtanSeries(t) - low) - t);
        }

        /// <summary>1 - atan(t) / t for |t| below 7/16.</summary>
        private static double AtanSeries(double t)
        {
            double z = t * t;
            double w = z * z;
            double even = z * (A0 + w * (A2 + w * (A4 + w * (A6 + w * (A8 + w * A10)))));
            double odd = w * (A1 + w * (A3 + w * (A5 + w * (A7 + w * A9))));
            return even + odd;
        }

        /// <summary>2^k, exact, for k from -1022 to 1023.</summary>
        private static double PowerOfTwo(int k) => BitConverter.Int64BitsToDouble((long)(k + 1023) << 52);
    }
}
