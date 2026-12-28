using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Autodesk.Revit.DB;
using BimOpenToolkit.Core;

namespace BimOpenToolkit.Revit.Services
{
    public sealed class SheetExportOptions
    {
        public string Folder { get; set; } = "";
        public string Template { get; set; } = "{Number} - {Name}";
        public bool Pdf { get; set; } = true;
        public bool Dwg { get; set; }
        public bool CombinePdf { get; set; }
        public string CombinedName { get; set; } = "Sheets";
        public string DwgSetup { get; set; } = "";
        public bool Overwrite { get; set; }
    }

    public sealed class ExportResult
    {
        public ExportResult(string file, string outcome, bool ok) { File = file; Outcome = outcome; Ok = ok; }
        public string File { get; }
        public string Outcome { get; }
        public bool Ok { get; }
    }

    public static class SheetExporter
    {
        public static List<ViewSheet> Sheets(Document doc) =>
            new FilteredElementCollector(doc).OfClass(typeof(ViewSheet)).Cast<ViewSheet>()
                .Where(s => !s.IsPlaceholder && !s.IsTemplate).OrderBy(s => Common.Natural(s.SheetNumber), StringComparer.OrdinalIgnoreCase).ToList();

        public static string FileName(ViewSheet sheet, string template) => FileNames.Sanitize(NameTemplate.Render(template, t => Token(sheet, t)));

        private static string? Token(ViewSheet s, string token)
        {
            var info = s.Document.ProjectInformation;
            switch (token.Replace(" ", "").ToLowerInvariant())
            {
                case "number": return s.SheetNumber;
                case "name": return s.Name;
                case "revision": return s.get_Parameter(BuiltInParameter.SHEET_CURRENT_REVISION)?.AsString() ?? "";
                case "revisiondate": return s.get_Parameter(BuiltInParameter.SHEET_CURRENT_REVISION_DATE)?.AsString() ?? "";
                case "projectnumber": return info?.Number ?? "";
                case "projectname": return info?.Name ?? "";
                case "date": return DateTime.Now.ToString("yyyy-MM-dd");
            }
            var p = s.LookupParameter(token) ?? info?.LookupParameter(token);
            return p == null ? null : ParameterText.Read(p);
        }

        /// <summary>Exports each sheet on its own so one bad sheet does not stop the rest.</summary>
        public static List<ExportResult> Export(Document doc, IList<ViewSheet> sheets, SheetExportOptions o, Action<int, string>? progress = null)
        {
            Directory.CreateDirectory(o.Folder);
            var results = new List<ExportResult>();
            var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var names = sheets.Select(s => FileNames.MakeUnique(FileName(s, o.Template), used)).ToList();

            if (o.Pdf && o.CombinePdf)
            {
                progress?.Invoke(0, "Combined PDF");
                results.Add(One(o, FileNames.Sanitize(o.CombinedName) + ".pdf", name => ExportPdf(doc, o.Folder, name, sheets.Select(s => s.Id).ToList())));
            }
            for (var i = 0; i < sheets.Count; i++)
            {
                progress?.Invoke(i, names[i]);
                var ids = new List<ElementId> { sheets[i].Id };
                if (o.Pdf && !o.CombinePdf) results.Add(One(o, names[i] + ".pdf", name => ExportPdf(doc, o.Folder, name, ids)));
                if (o.Dwg) results.Add(One(o, names[i] + ".dwg", name => ExportDwg(doc, o, name, ids)));
            }
            return results;
        }

        private static ExportResult One(SheetExportOptions o, string file, Func<string, bool> export)
        {
            var path = Path.Combine(o.Folder, file);
            try
            {
                if (File.Exists(path))
                {
                    if (!o.Overwrite) return new ExportResult(file, "Skipped: file already exists", false);
                    File.Delete(path); // also proves the old file is not open elsewhere
                }
                var ok = export(Path.GetFileNameWithoutExtension(file)) && File.Exists(path);
                return new ExportResult(file, ok ? "Exported" : "Failed: Revit did not create the file", ok);
            }
            catch (Exception ex) { return new ExportResult(file, "Failed: " + ex.Message, false); }
        }

        // Combine=true is what makes Revit honour FileName, even for a single sheet.
        private static bool ExportPdf(Document doc, string folder, string name, IList<ElementId> ids)
        {
            using (var options = new PDFExportOptions { Combine = true, FileName = name, PaperFormat = ExportPaperFormat.Default })
                return doc.Export(folder, ids, options);
        }

        private static bool ExportDwg(Document doc, SheetExportOptions o, string name, ICollection<ElementId> ids)
        {
            var plotSettings = Path.Combine(o.Folder, name + ".pcp"); // Revit writes one beside each DWG; nobody asked for it
            var keep = File.Exists(plotSettings);
            var ok = doc.Export(o.Folder, name, ids, DwgOptions(doc, o.DwgSetup));
            if (!keep) File.Delete(plotSettings);
            return ok;
        }

        private static DWGExportOptions DwgOptions(Document doc, string setup)
        {
            var options = (setup.Length > 0 ? DWGExportOptions.GetPredefinedOptions(doc, setup) : null) ?? new DWGExportOptions();
            options.MergedViews = true; // one file per sheet instead of a sheet plus an xref per view
            return options;
        }
    }
}
