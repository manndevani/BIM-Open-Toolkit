using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using Autodesk.Revit.DB;

namespace BimOpenToolkit.Revit.Services
{
    public enum Scope { EntireModel, ActiveView, Selection }

    public static class Common
    {
        /// <summary>One undoable step. Anything thrown rolls the whole step back.</summary>
        public static void Transact(Document doc, string name, Action action)
        {
            using (var t = new Transaction(doc, name))
            {
                t.Start();
                action();
                if (t.Commit() != TransactionStatus.Committed)
                    throw new InvalidOperationException("Revit cancelled the change, so nothing was modified.");
            }
        }

        /// <summary>Sort key that puts A2 before A10.</summary>
        public static string Natural(string s) => Regex.Replace(s ?? "", @"\d+", m => m.Value.PadLeft(12, '0'));

        public static string IdText(Element e) => e.Id.Value.ToString(CultureInfo.InvariantCulture);

        public static IEnumerable<Element> Elements(Document doc, Scope scope, ICollection<ElementId> selection)
        {
            if (scope == Scope.Selection) return selection.Select(doc.GetElement).Where(e => e != null);
            var c = scope == Scope.ActiveView ? new FilteredElementCollector(doc, doc.ActiveView.Id) : new FilteredElementCollector(doc);
            return c.WhereElementIsNotElementType().Where(e => e.Category != null && e.Category.CategoryType == CategoryType.Model);
        }
    }
}
