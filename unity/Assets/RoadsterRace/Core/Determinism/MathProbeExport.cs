using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace RoadsterRace.Core.Determinism
{
    /// <summary>Writes a <see cref="ProbeResult"/> as JSON. Bits are lowercase hex, 16 digits a value, joined without separators.</summary>
    public static class MathProbeExport
    {
        public const int Schema = 1;
        public const string Source = "u1.6-math-probe";

        /// <param name="runtime">Where it ran, as ordered name and value pairs; a null value is written as null.</param>
        public static string ToJson(ProbeResult result, IEnumerable<KeyValuePair<string, string>> runtime)
        {
            var b = new StringBuilder(1024 * 1024);
            b.Append("{\n  \"schema\": ").Append(Number(Schema)).Append(",\n  \"source\": ");
            Text(b, Source);
            b.Append(",\n  \"probeVersion\": ").Append(Number(MathProbe.Version));
            b.Append(",\n  \"runtime\": {");
            bool first = true;
            foreach (KeyValuePair<string, string> item in runtime)
            {
                b.Append(first ? "\n    " : ",\n    ");
                first = false;
                Text(b, item.Key);
                b.Append(": ");
                Text(b, item.Value);
            }
            b.Append("\n  },\n  \"blockSize\": ").Append(Number(MathProbe.BlockSize));
            b.Append(",\n  \"constants\": ");
            Hex(b, result.Constants);
            b.Append(",\n  \"witnesses\": {");
            for (int i = 0; i < MathProbe.WitnessNames.Length; i++)
            {
                b.Append(i == 0 ? "\n    " : ",\n    ");
                Text(b, MathProbe.WitnessNames[i]);
                b.Append(": ");
                Hex(b, new[] { result.Witnesses[i] });
            }
            b.Append("\n  },\n  \"operations\": [");
            for (int i = 0; i < result.Operations.Length; i++)
            {
                OperationResult operation = result.Operations[i];
                b.Append(i == 0 ? "\n    { \"id\": " : ",\n    { \"id\": ");
                Text(b, operation.Id);
                b.Append(", \"arity\": ").Append(Number(operation.Arity)).Append(", \"inputHash\": ");
                Text(b, operation.InputHash);
                b.Append(",\n      \"blocks\": ");
                Text(b, string.Concat(operation.BlockHashes));
                b.Append(",\n      \"sample\": ");
                Hex(b, operation.Sample);
                b.Append(" }");
            }
            b.Append("\n  ],\n  \"drift\": { \"runs\": ").Append(Number(DriftProbe.Runs));
            b.Append(", \"seconds\": ").Append(Number(DriftProbe.Seconds));
            b.Append(", \"fields\": ").Append(Number(DriftProbe.Fields)).Append(",\n    \"states\": ");
            Hex(b, result.Drift);
            b.Append(" }\n}\n");
            return b.ToString();
        }

        private static string Number(int value)
        {
            return value.ToString(CultureInfo.InvariantCulture);
        }

        private static void Hex(StringBuilder b, long[] values)
        {
            b.Append('"');
            foreach (long value in values)
            {
                b.Append(value.ToString("x16", CultureInfo.InvariantCulture));
            }
            b.Append('"');
        }

        private static void Text(StringBuilder b, string value)
        {
            if (value == null)
            {
                b.Append("null");
                return;
            }
            b.Append('"');
            foreach (char c in value)
            {
                if (c == '"' || c == '\\') b.Append('\\').Append(c);
                else if (c < 0x20) b.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                else b.Append(c);
            }
            b.Append('"');
        }
    }
}
