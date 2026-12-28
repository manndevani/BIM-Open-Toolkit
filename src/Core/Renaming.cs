using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace BimOpenToolkit.Core
{
    public enum TextCase { Unchanged, Upper, Lower, Title }

    public sealed class RenameRule
    {
        public string Find { get; set; } = "";
        public string Replace { get; set; } = "";
        public bool UseRegex { get; set; }
        public string Prefix { get; set; } = "";
        public string Suffix { get; set; } = "";
        public TextCase Case { get; set; }
        /// <summary>When set, the text becomes a running number, padded to the width typed ("001").</summary>
        public string NumberFrom { get; set; } = "";
        public int Step { get; set; } = 1;

        /// <summary>Returns a message when the rule cannot run, otherwise null.</summary>
        public string? Validate()
        {
            if (NumberFrom.Length > 0 && !NumberFrom.All(c => c >= '0' && c <= '9')) return "'Number from' must be digits, for example 101 or 001.";
            if (NumberFrom.Length > 9) return "'Number from' is too long.";
            if (!UseRegex || Find.Length == 0) return null;
            try { Regex.IsMatch("", Find); return null; }
            catch (ArgumentException ex) { return "The search pattern is not valid: " + ex.Message; }
        }

        public string Apply(string text, int index)
        {
            var s = text;
            if (NumberFrom.Length > 0)
                s = (long.Parse(NumberFrom, CultureInfo.InvariantCulture) + (long)index * Step)
                    .ToString("D" + NumberFrom.Length, CultureInfo.InvariantCulture);
            else if (Find.Length > 0)
                s = UseRegex
                    ? Regex.Replace(s, Find, Replace, RegexOptions.None, TimeSpan.FromSeconds(1))
                    : s.Replace(Find, Replace);
            switch (Case)
            {
                case TextCase.Upper: s = s.ToUpper(); break;
                case TextCase.Lower: s = s.ToLower(); break;
                case TextCase.Title: s = CultureInfo.CurrentCulture.TextInfo.ToTitleCase(s.ToLower()); break;
            }
            return Prefix + s + Suffix;
        }
    }

    public sealed class RenameItem
    {
        public RenameItem(long id, string current, string scope = "") { Id = id; Current = current; Scope = scope; }
        public long Id { get; }
        public string Current { get; }
        /// <summary>Names only have to be unique within a scope, e.g. floor plans versus ceiling plans.</summary>
        public string Scope { get; }
    }

    public sealed class RenameRow
    {
        public RenameRow(RenameItem item, string newName) { Item = item; NewName = newName; }
        public RenameItem Item { get; }
        public string Current => Item.Current;
        public string NewName { get; }
        public string Problem { get; internal set; } = "";
        public bool Changes => NewName != Current;
        public bool CanApply => Changes && Problem.Length == 0;
        public string Status => Problem.Length > 0 ? Problem : Changes ? "Will change" : "No change";
    }

    public static class RenamePlan
    {
        public const string RevitForbidden = "\\:{}[]|;<>?`~";

        /// <param name="selected">Items to rename, in numbering order.</param>
        /// <param name="all">Every item sharing the namespace, including the selected ones.</param>
        public static List<RenameRow> Build(IEnumerable<RenameItem> selected, IEnumerable<RenameItem> all,
            RenameRule rule, bool mustBeUnique, string forbidden)
        {
            var rows = selected.Select((item, i) => new RenameRow(item, rule.Apply(item.Current, i))).ToList();
            foreach (var row in rows.Where(r => r.Changes))
            {
                if (string.IsNullOrWhiteSpace(row.NewName)) row.Problem = "Name would be empty";
                else if (row.NewName.IndexOfAny(forbidden.ToCharArray()) >= 0) row.Problem = "Contains a character Revit does not allow";
            }
            if (!mustBeUnique) return rows;

            // A blocked row keeps its old name, which can block another row in turn, so repeat until stable.
            var everything = all.ToList();
            bool changed;
            do
            {
                changed = false;
                var moving = new HashSet<long>(rows.Where(r => r.CanApply).Select(r => r.Item.Id));
                var taken = new HashSet<(string, string)>(everything.Where(i => !moving.Contains(i.Id)).Select(i => Key(i.Scope, i.Current)));
                foreach (var row in rows.Where(r => r.CanApply))
                    if (!taken.Add(Key(row.Item.Scope, row.NewName))) { row.Problem = "Already in use"; changed = true; }
            } while (changed);
            return rows;
        }

        private static (string, string) Key(string scope, string name) => (scope, name.ToUpperInvariant());
    }
}
