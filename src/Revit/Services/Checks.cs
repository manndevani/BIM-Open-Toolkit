using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Architecture;
using BimOpenToolkit.Core;

namespace BimOpenToolkit.Revit.Services
{
    public sealed class WarningRow
    {
        public WarningRow(string description, string severity, List<ElementId> ids, string elements)
        { Description = description; Severity = severity; Ids = ids; Elements = elements; }
        public string Description { get; }
        public string Severity { get; }
        public List<ElementId> Ids { get; }
        public string Elements { get; }
    }

    public static class Warnings
    {
        public static List<WarningRow> Read(Document doc) => doc.GetWarnings().Select(w =>
        {
            var ids = w.GetFailingElements().Concat(w.GetAdditionalElements()).Distinct().ToList();
            var names = ids.Select(doc.GetElement).Where(e => e != null).Select(e => $"{e.Category?.Name ?? "Element"}: {e.Name} [{Common.IdText(e)}]");
            return new WarningRow(w.GetDescriptionText(), w.GetSeverity().ToString(), ids, string.Join("; ", names));
        }).ToList();

        public static void Export(string path, IList<WarningRow> rows)
        {
            var summary = new SheetData("Summary");
            summary.Add("Count", "Warning");
            foreach (var g in rows.GroupBy(r => r.Description).OrderByDescending(g => g.Count()))
                summary.Add(g.Count().ToString(CultureInfo.InvariantCulture), g.Key);
            var all = new SheetData("Warnings");
            all.Add("Warning", "Severity", "Element IDs", "Elements");
            foreach (var r in rows) all.Add(r.Description, r.Severity, string.Join(", ", r.Ids.Select(i => i.Value)), r.Elements);
            Xlsx.Write(path, summary, all);
        }
    }

    public static class Health
    {
        /// <summary>Read-only. Thresholds are rules of thumb, not Autodesk limits.</summary>
        public static List<HealthMetric> Measure(Document doc)
        {
            FilteredElementCollector Of(Type t) => new FilteredElementCollector(doc).OfClass(t);
            var views = Of(typeof(View)).Cast<View>().Where(v => !v.IsTemplate && v.CanBePrinted && !(v is ViewSheet) && !(v is ViewSchedule)).ToList();
            var placed = new HashSet<ElementId>(Of(typeof(ViewSheet)).Cast<ViewSheet>().SelectMany(s => s.GetAllPlacedViews()));
            var cad = Of(typeof(ImportInstance)).Cast<ImportInstance>().ToList();
            var rooms = new FilteredElementCollector(doc).OfCategory(BuiltInCategory.OST_Rooms).WhereElementIsNotElementType().OfType<Room>().ToList();
            var groupTypes = Of(typeof(GroupType)).Cast<GroupType>().ToList();
            var m = new List<HealthMetric>();
            void Add(string name, double value, double? warn, double? bad, string advice, string unit = "") => m.Add(new HealthMetric(name, value, warn, bad, advice, unit));

            if (!string.IsNullOrEmpty(doc.PathName) && File.Exists(doc.PathName))
                Add("File size", new FileInfo(doc.PathName).Length / 1048576.0, 300, 600, "Purge unused content, split the model or remove imports.", "MB");
            Add("Warnings", doc.GetWarnings().Count, 100, 500, "Open Warnings Manager and start with the most frequent.");
            Add("Views not on a sheet", views.Count(v => !placed.Contains(v.Id)), 100, 300, "Delete working views nobody needs.");
            Add("Imported CAD files", cad.Count(i => !i.IsLinked), 1, 10, "Link CAD instead of importing it, or delete it.");
            Add("Linked CAD files", cad.Count(i => i.IsLinked), 25, 75, "Unload links that are no longer used.");
            Add("In-place families", Of(typeof(Family)).Cast<Family>().Count(f => f.IsInPlace), 10, 40, "Replace repeated ones with loadable families.");
            Add("Unplaced rooms", rooms.Count(r => r.Location == null), 1, 20, "Delete them from a room schedule.");
            Add("Not enclosed or redundant rooms", rooms.Count(r => r.Location != null && r.Area <= 0), 1, 20, "Fix the room boundaries.");
            Add("Unused group types", groupTypes.Count(g => g.Groups.IsEmpty), 10, 50, "Purge unused groups.");
            Add("Unused elements", doc.GetUnusedElements(new HashSet<ElementId>()).Count, 500, 2000, "Run Purge Unused.");
            Add("Design options", Of(typeof(DesignOption)).GetElementCount(), 5, 20, "Accept or delete options that are decided.");
            Add("Loaded families", Of(typeof(Family)).GetElementCount(), null, null, "");
            Add("Sheets", Of(typeof(ViewSheet)).GetElementCount(), null, null, "");
            Add("Linked Revit models", Of(typeof(RevitLinkType)).GetElementCount(), null, null, "");
            Add("Elements", new FilteredElementCollector(doc).WhereElementIsNotElementType().GetElementCount(), null, null, "");
            return m;
        }

        public static void Export(string path, IEnumerable<HealthMetric> metrics)
        {
            var s = new SheetData("Model health");
            s.Add("Check", "Result", "Status", "Suggestion");
            foreach (var m in metrics) s.Add(m.Name, m.Display, m.Status, m.Status == "Good" ? "" : m.Advice);
            Xlsx.Write(path, s);
        }
    }

    public static class Finder
    {
        public static List<ElementId> Find(Document doc, IEnumerable<string> ids, out List<string> missing)
        {
            missing = new List<string>();
            var found = new List<ElementId>();
            foreach (var id in ids)
            {
                var e = long.TryParse(id, NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) ? doc.GetElement(new ElementId(n)) : doc.GetElement(id);
                if (e == null) missing.Add(id); else found.Add(e.Id);
            }
            return found.Distinct().ToList();
        }
    }
}
