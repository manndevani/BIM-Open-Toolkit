using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Autodesk.Revit.DB;
using BimOpenToolkit.Core;

namespace BimOpenToolkit.Revit.Services
{
    public sealed class ParameterColumn
    {
        public ParameterColumn(long id, string name, bool readOnly) { Id = id; Name = name; ReadOnly = readOnly; }
        public long Id { get; }
        public string Name { get; }
        public bool ReadOnly { get; internal set; }
        public string Access => ReadOnly ? "Read-only" : "Editable";
    }

    public sealed class ImportRow
    {
        public string Element { get; set; } = "";
        public string Parameter { get; set; } = "";
        public string OldValue { get; set; } = "";
        public string NewValue { get; set; } = "";
        public string Problem { get; set; } = "";
        public string Status => Problem.Length > 0 ? Problem : "Will change";
        internal Func<bool>? Set { get; set; }
        public bool CanApply => Set != null && Problem.Length == 0;
    }

    /// <summary>Writes instance parameters of one category to Excel and reads edits back.</summary>
    public static class ParameterWorkbook
    {
        private const string SchemaSheet = "_toolkit", Signature = "BIM-Open-Toolkit parameters";
        private static readonly HashSet<long> ExtraCategories = new HashSet<long>
        { (long)BuiltInCategory.OST_Sheets, (long)BuiltInCategory.OST_Views, (long)BuiltInCategory.OST_Levels, (long)BuiltInCategory.OST_Grids };

        public static List<KeyValuePair<string, List<Element>>> Categories(Document doc) =>
            new FilteredElementCollector(doc).WhereElementIsNotElementType()
                .Where(e => e.Category != null && !(e is View v && v.IsTemplate) &&
                            (e.Category.CategoryType == CategoryType.Model || ExtraCategories.Contains(e.Category.Id.Value)))
                .GroupBy(e => e.Category.Id.Value)
                .Select(g => new KeyValuePair<string, List<Element>>(g.First().Category.Name, g.ToList()))
                .OrderBy(g => g.Key, StringComparer.CurrentCulture).ToList();

        public static List<ParameterColumn> Columns(IEnumerable<Element> elements)
        {
            var found = new Dictionary<long, ParameterColumn>();
            foreach (var e in elements)
                foreach (Parameter p in e.Parameters)
                {
                    if (p.Definition == null || p.StorageType == StorageType.None) continue;
                    var readOnly = p.IsReadOnly || p.StorageType == StorageType.ElementId;
                    if (!found.TryGetValue(p.Id.Value, out var c)) found[p.Id.Value] = new ParameterColumn(p.Id.Value, p.Definition.Name, readOnly);
                    else if (!readOnly) c.ReadOnly = false; // editable on at least one element
                }
            return found.Values.OrderBy(c => c.ReadOnly).ThenBy(c => c.Name, StringComparer.CurrentCulture).ToList();
        }

        public static void Export(string path, string category, IEnumerable<Element> elements, IList<ParameterColumn> columns)
        {
            var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "Element ID", "Unique ID" };
            var headers = columns.Select(c => FileNames.MakeUnique(Xlsx.Normalize(c.ReadOnly ? c.Name + " [read-only]" : c.Name), used)).ToList();
            var data = new SheetData(category);
            data.Add(new[] { "Element ID", "Unique ID" }.Concat(headers).ToArray());
            foreach (var e in elements)
            {
                var values = ById(e);
                data.Add(new[] { Common.IdText(e), e.UniqueId }
                    .Concat(columns.Select(c => values.TryGetValue(c.Id, out var p) ? ParameterText.Read(p) : "")).ToArray());
            }
            // Maps headers back to parameters, so columns can be moved or removed in Excel.
            var schema = new SheetData(SchemaSheet, hidden: true);
            schema.Add(Signature, "1");
            for (var i = 0; i < columns.Count; i++)
                schema.Add(headers[i], columns[i].Id.ToString(CultureInfo.InvariantCulture), columns[i].Name);
            Xlsx.Write(path, data, schema);
        }

        /// <summary>Compares the workbook with the model. Only differences are returned.</summary>
        public static List<ImportRow> Preview(Document doc, string path)
        {
            var sheets = Xlsx.Read(path);
            var schema = sheets.FirstOrDefault(s => s.Name == SchemaSheet);
            if (schema == null || schema.Rows.Count == 0 || schema.Rows[0].FirstOrDefault() != Signature)
                throw new InvalidDataException("This workbook was not exported by Parameters in Excel. Export first, then edit that file.");
            var ids = schema.Rows.Skip(1).Where(r => r.Length >= 3).ToDictionary(r => r[0], r => (Id: long.Parse(r[1], CultureInfo.InvariantCulture), Name: r[2]));
            var data = sheets.First(s => s.Name != SchemaSheet);
            if (data.Rows.Count == 0) throw new InvalidDataException("The workbook has no rows.");
            var header = data.Rows[0];
            var uniqueId = Array.IndexOf(header, "Unique ID");
            if (uniqueId < 0) throw new InvalidDataException("The 'Unique ID' column is missing. It is needed to match rows to elements.");

            var result = new List<ImportRow>();
            var seen = new HashSet<string>();
            foreach (var row in data.Rows.Skip(1))
            {
                var uid = uniqueId < row.Length ? row[uniqueId].Trim() : "";
                if (uid.Length == 0)
                {
                    if (row.Any(c => c.Trim().Length > 0)) result.Add(new ImportRow { Problem = "Row has no Unique ID" });
                    continue;
                }
                var e = doc.GetElement(uid);
                if (e == null) { result.Add(new ImportRow { Element = uid, Problem = "Element is not in this model" }); continue; }
                var label = $"{e.Name} [{Common.IdText(e)}]";
                if (!seen.Add(uid)) { result.Add(new ImportRow { Element = label, Problem = "Element appears twice in the workbook; first row used" }); continue; }

                var values = ById(e);
                for (var c = 0; c < header.Length; c++)
                {
                    if (!ids.TryGetValue(header[c], out var column) || !values.TryGetValue(column.Id, out var p) || p.Definition.Name != column.Name) continue;
                    var before = ParameterText.Read(p);
                    var after = c < row.Length ? row[c] : "";
                    if (Xlsx.Normalize(before) == Xlsx.Normalize(after)) continue;
                    var change = new ImportRow { Element = label, Parameter = column.Name, OldValue = before, NewValue = after };
                    if (p.IsReadOnly) change.Problem = "Read-only on this element";
                    else
                    {
                        change.Problem = ParameterText.Parse(p, after, out var set) ?? "";
                        change.Set = set;
                    }
                    result.Add(change);
                }
            }
            return result;
        }

        /// <summary>Applies the valid rows in one undo step. Rows Revit refuses are marked, the rest go through.</summary>
        public static int Apply(Document doc, IEnumerable<ImportRow> rows)
        {
            var done = 0;
            Common.Transact(doc, "Import parameters from Excel", () =>
            {
                foreach (var row in rows.Where(r => r.CanApply))
                    try { if (row.Set!()) done++; else row.Problem = "Revit refused the value"; }
                    catch (Autodesk.Revit.Exceptions.ApplicationException ex) { row.Problem = ex.Message; }
            });
            return done;
        }

        private static Dictionary<long, Parameter> ById(Element e)
        {
            var d = new Dictionary<long, Parameter>();
            foreach (Parameter p in e.Parameters) if (p.Definition != null) d[p.Id.Value] = p;
            return d;
        }
    }
}
