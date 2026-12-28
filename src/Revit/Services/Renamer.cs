using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Architecture;
using BimOpenToolkit.Core;

namespace BimOpenToolkit.Revit.Services
{
    public sealed class RenameTarget
    {
        private RenameTarget(string label, bool unique, string forbidden, Func<Document, IEnumerable<Element>> find,
            Func<Element, string> get, Action<Element, string> set, Func<Element, string> scope)
        { Label = label; Unique = unique; Forbidden = forbidden; Find = find; Get = get; Set = set; ScopeOf = scope; }

        public string Label { get; }
        public bool Unique { get; }
        public string Forbidden { get; }
        internal Func<Document, IEnumerable<Element>> Find { get; }
        internal Func<Element, string> Get { get; }
        internal Action<Element, string> Set { get; }
        internal Func<Element, string> ScopeOf { get; }
        public override string ToString() => Label;

        private static IEnumerable<Element> AllSheets(Document d) => new FilteredElementCollector(d).OfClass(typeof(ViewSheet));
        private static IEnumerable<Element> AllViews(Document d) => new FilteredElementCollector(d).OfClass(typeof(View)).Cast<View>()
            .Where(v => !v.IsTemplate && !(v is ViewSheet) && !(v is ViewSchedule s && s.IsTitleblockRevisionSchedule) &&
                        v.ViewType != ViewType.Internal && v.ViewType != ViewType.Undefined &&
                        v.ViewType != ViewType.ProjectBrowser && v.ViewType != ViewType.SystemBrowser);
        private static IEnumerable<Element> AllRooms(Document d) => new FilteredElementCollector(d).OfCategory(BuiltInCategory.OST_Rooms).OfClass(typeof(SpatialElement)).Where(r => r is Room);
        private static string Read(Element e, BuiltInParameter p) => e.get_Parameter(p)?.AsString() ?? "";
        private static void Write(Element e, BuiltInParameter p, string v)
        { if (!e.get_Parameter(p).Set(v)) throw new InvalidOperationException("Revit refused the new value."); }

        public static readonly RenameTarget SheetNumbers = new RenameTarget("Sheet numbers", true, RenamePlan.RevitForbidden, AllSheets,
            e => ((ViewSheet)e).SheetNumber, (e, v) => ((ViewSheet)e).SheetNumber = v, e => "");
        public static readonly RenameTarget SheetNames = new RenameTarget("Sheet names", false, RenamePlan.RevitForbidden, AllSheets,
            e => Read(e, BuiltInParameter.SHEET_NAME), (e, v) => Write(e, BuiltInParameter.SHEET_NAME, v), e => "");
        public static readonly RenameTarget ViewNames = new RenameTarget("View names", true, RenamePlan.RevitForbidden, AllViews,
            e => e.Name, (e, v) => e.Name = v, e => ((View)e).ViewType.ToString());
        public static readonly RenameTarget RoomNumbers = new RenameTarget("Room numbers", true, "", AllRooms,
            e => Read(e, BuiltInParameter.ROOM_NUMBER), (e, v) => Write(e, BuiltInParameter.ROOM_NUMBER, v), e => "");
        public static readonly RenameTarget RoomNames = new RenameTarget("Room names", false, "", AllRooms,
            e => Read(e, BuiltInParameter.ROOM_NAME), (e, v) => Write(e, BuiltInParameter.ROOM_NAME, v), e => "");
        public static readonly RenameTarget[] All = { SheetNumbers, SheetNames, ViewNames, RoomNumbers, RoomNames };
    }

    public static class Renamer
    {
        public static List<RenameItem> Items(Document doc, RenameTarget target) =>
            target.Find(doc).Select(e => new RenameItem(e.Id.Value, target.Get(e), target.ScopeOf(e)))
                .OrderBy(i => i.Scope).ThenBy(i => Common.Natural(i.Current), StringComparer.OrdinalIgnoreCase).ToList();

        /// <summary>All or nothing: if one element cannot be renamed, everything is rolled back.</summary>
        public static int Apply(Document doc, RenameTarget target, IEnumerable<RenameRow> rows)
        {
            var todo = rows.Where(r => r.CanApply).ToList();
            Common.Transact(doc, "Bulk rename " + target.Label.ToLowerInvariant(), () =>
            {
                // Park every item on a temporary name first, so 101->102 and 102->103 can happen together.
                if (target.Unique) foreach (var r in todo) Set(doc, target, r, Guid.NewGuid().ToString("N"));
                foreach (var r in todo) Set(doc, target, r, r.NewName);
            });
            return todo.Count;
        }

        private static void Set(Document doc, RenameTarget target, RenameRow row, string value)
        {
            try { target.Set(doc.GetElement(new ElementId(row.Item.Id)), value); }
            catch (Exception ex) { throw new InvalidOperationException($"'{row.Current}' could not be renamed, so nothing was changed.\n\n{ex.Message}", ex); }
        }
    }
}
