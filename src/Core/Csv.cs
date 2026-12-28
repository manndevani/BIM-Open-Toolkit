using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace BimOpenToolkit.Core
{
    public static class Csv
    {
        public static string Escape(string? value)
        {
            if (string.IsNullOrEmpty(value)) return "";
            return value!.IndexOfAny(new[] { ',', '"', '\r', '\n' }) < 0
                ? value
                : "\"" + value.Replace("\"", "\"\"") + "\"";
        }

        public static void WriteRow(TextWriter writer, IEnumerable<string?> cells) =>
            writer.WriteLine(string.Join(",", cells.Select(Escape)));
    }
}
