using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace BimOpenToolkit.Core
{
    public static class NameTemplate
    {
        private static readonly Regex Token = new Regex(@"\{([^{}]+)\}");

        public static IEnumerable<string> Tokens(string template) =>
            Token.Matches(template).Cast<Match>().Select(m => m.Groups[1].Value.Trim());

        /// <summary>Replaces {Token} using lookup. A lookup returning null leaves the token visible.</summary>
        public static string Render(string template, Func<string, string?> lookup) =>
            Token.Replace(template, m => lookup(m.Groups[1].Value.Trim()) ?? m.Value);
    }

    public static class FileNames
    {
        private static readonly HashSet<string> Reserved = new HashSet<string>(
            new[] { "CON", "PRN", "AUX", "NUL" }
                .Concat(Enumerable.Range(1, 9).SelectMany(i => new[] { "COM" + i, "LPT" + i })), StringComparer.OrdinalIgnoreCase);

        public static string Sanitize(string name)
        {
            var bad = Path.GetInvalidFileNameChars();
            var clean = new string(name.Select(c => bad.Contains(c) ? '-' : c).ToArray()).Trim().TrimEnd('.', ' ');
            if (clean.Length > 150) clean = clean.Substring(0, 150).TrimEnd('.', ' ');
            if (clean.Length == 0) return "Unnamed";
            return Reserved.Contains(clean.Split('.')[0]) ? "_" + clean : clean;
        }

        public static string MakeUnique(string name, ISet<string> used)
        {
            var candidate = name;
            for (var i = 2; !used.Add(candidate); i++) candidate = $"{name} ({i})";
            return candidate;
        }
    }

    public static class IdParser
    {
        /// <summary>Splits pasted text into ids. Revit UniqueIds contain dashes but never spaces, commas or semicolons.</summary>
        public static List<string> Parse(string? text) =>
            (text ?? "").Split(new[] { ' ', ',', ';', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(s => s.Trim('"', '\'')).Where(s => s.Length > 0).Distinct().ToList();
    }
}
