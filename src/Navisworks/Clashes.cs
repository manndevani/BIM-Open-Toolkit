using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Autodesk.Navisworks.Api;
using Autodesk.Navisworks.Api.Clash;
using BimOpenToolkit.Core;

namespace BimOpenToolkit.Navisworks
{
    public enum GroupBy { Level, GridIntersection, LevelAndGrid, ElementInSelectionA, ElementInSelectionB }

    public static class Clashes
    {
        public static List<ClashTest> Tests(Document doc) => ClashStore.Tests(doc.GetClash().TestsData);

        public static IEnumerable<ClashResult> Results(ClashTest test, bool includeGrouped = true)
        {
            foreach (var child in test.Children)
            {
                if (child is ClashResult r) yield return r;
                else if (includeGrouped && child is ClashResultGroup g)
                    foreach (var inner in g.Children.OfType<ClashResult>()) yield return inner;
            }
        }

        public static List<NamedGroup<ClashResult>> Plan(Document doc, ClashTest test, GroupBy mode, bool regroup)
        {
            var results = Results(test, regroup);
            switch (mode)
            {
                case GroupBy.ElementInSelectionA: return Grouping.By(results, r => Element(r.CompositeItem1 ?? r.Item1), r => Label(r.CompositeItem1 ?? r.Item1));
                case GroupBy.ElementInSelectionB: return Grouping.By(results, r => Element(r.CompositeItem2 ?? r.Item2), r => Label(r.CompositeItem2 ?? r.Item2));
                default:
                    string Text(ClashResult r)
                    {
                        var (level, grid) = Location(doc, r.Center);
                        return mode == GroupBy.Level ? level : mode == GroupBy.GridIntersection ? grid : level + " / " + grid;
                    }
                    return Grouping.By(results, Text, Text);
            }
        }

        /// <summary>Rebuilds the test with the planned groups. One undo step; status, comments and assignments of each clash are kept.</summary>
        public static void Apply(Document doc, ClashTest test, List<NamedGroup<ClashResult>> plan, bool regroup)
        {
            // Copy everything first: replacing the test disposes the originals.
            var children = new List<SavedItem>();
            foreach (var group in plan)
            {
                if (group.Items.Count == 1) { children.Add(group.Items[0].CreateCopy()); continue; } // a group of one only adds clicks
                var g = new ClashResultGroup { DisplayName = group.Name };
                foreach (var r in group.Items) g.Children.Add(r.CreateCopy());
                children.Add(g);
            }
            if (!regroup) children.AddRange(test.Children.OfType<ClashResultGroup>().Select(g => g.CreateCopy()));
            var before = Results(test).Count();
            var after = children.Sum(c => c is ClashResultGroup g ? g.Children.Count : 1);
            if (before != after) throw new InvalidOperationException($"Grouping would lose clashes ({before} before, {after} after), so nothing was changed.");

            ClashStore.ReplaceChildren(doc, test, children, "Group clashes");
        }

        public static void Report(Document doc, string path, IEnumerable<ClashTest> tests)
        {
            var toMetres = UnitConversion.ScaleFactor(doc.Units, Units.Meters);
            string N(double v) => Math.Round(v * toMetres, 4).ToString(CultureInfo.CurrentCulture);
            var statuses = (ClashResultStatus[])Enum.GetValues(typeof(ClashResultStatus));
            var summary = new SheetData("Summary");
            summary.Add(new[] { "Test", "Total" }.Concat(statuses.Select(s => s.ToString())).ToArray());
            var all = new SheetData("Clashes");
            all.Add("Test", "Group", "Clash", "Status", "Level", "Grid", "Distance (m)", "X (m)", "Y (m)", "Z (m)",
                "Item A", "Item A file", "Item B", "Item B file", "Assigned to", "Approved by", "Found", "Description", "Comments");
            foreach (var test in tests)
            {
                var rows = Results(test).ToList();
                summary.Add(new[] { test.DisplayName, rows.Count.ToString(CultureInfo.InvariantCulture) }
                    .Concat(statuses.Select(s => rows.Count(r => r.Status == s).ToString(CultureInfo.InvariantCulture))).ToArray());
                foreach (var r in rows)
                {
                    var (level, grid) = Location(doc, r.Center);
                    ModelItem? a = r.CompositeItem1 ?? r.Item1, b = r.CompositeItem2 ?? r.Item2;
                    all.Add(test.DisplayName, (r.Parent as ClashResultGroup)?.DisplayName, r.DisplayName, r.Status.ToString(), level, grid,
                        N(r.Distance), N(r.Center.X), N(r.Center.Y), N(r.Center.Z), Label(a), SourceFile(a), Label(b), SourceFile(b),
                        ClashStore.Person(r.AssignedTo), ClashStore.Person(r.ApprovedBy), r.CreatedTime?.ToString("yyyy-MM-dd HH:mm"), r.Description,
                        string.Join("\n", r.Comments.Select(c => c.Author + ": " + c.Body)));
                }
            }
            Xlsx.Write(path, summary, all);
        }

        private static (string Level, string Grid) Location(Document doc, Point3D point)
        {
            var hit = doc.Grids.ActiveSystem?.ClosestIntersection(point);
            if (hit == null) return ("No level", "No grid");
            return (hit.Level?.DisplayName ?? "No level", $"{hit.Line1?.DisplayName}-{hit.Line2?.DisplayName}");
        }

        // The clash is reported on geometry; people think in whole objects (a wall, a pipe).
        private static ModelItem? Element(ModelItem? item) => item == null ? null : item.FindFirstObjectAncestor() ?? item;

        private static string Label(ModelItem? item)
        {
            for (var i = Element(item); i != null; i = i.Parent)
                if (!string.IsNullOrWhiteSpace(i.DisplayName)) return i.DisplayName;
            return item?.ClassDisplayName ?? "Unknown item";
        }

        private static string SourceFile(ModelItem? item) =>
            item?.AncestorsAndSelf.Where(i => i.HasModel).Select(i => System.IO.Path.GetFileName(i.Model.SourceFileName)).FirstOrDefault() ?? "";
    }
}
