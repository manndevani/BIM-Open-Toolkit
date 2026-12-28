using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Controls;
using System.Windows.Threading;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using BimOpenToolkit.Revit.Services;
using BimOpenToolkit.Ui;

namespace BimOpenToolkit.Revit.Tools
{
    [Transaction(TransactionMode.Manual)]
    public class ExportSheetsCommand : ToolCommand
    {
        private sealed class Row : PickRow<ViewSheet>
        {
            public Row(ViewSheet s) : base(s) { Number = s.SheetNumber; Name = s.Name; }
            public string Number { get; }
            public string Name { get; }
            private string _file = "", _outcome = "";
            public string File { get => _file; set { _file = value; Notify(nameof(File)); } }
            public string Outcome { get => _outcome; set { _outcome = value; Notify(nameof(Outcome)); } }
        }

        protected override void Run(UIDocument ui, IntPtr owner)
        {
            var doc = ui.Document;
            var rows = SheetExporter.Sheets(doc).Select(s => new Row(s)).ToList();
            var win = new ToolWindow("Export Sheets", "Tick sheets, choose formats and how files are named.", owner, 980, 660);
            var grid = Kit.Table(("Number", "Number", 1), ("Name", "Name", 2.2), ("File name", "File", 2.6), ("Result", "Outcome", 1.8)).WithTicks();

            var search = Kit.Text("", 200);
            void Filter() => grid.ItemsSource = rows.Where(r => (r.Number + " " + r.Name).IndexOf(search.Text, StringComparison.CurrentCultureIgnoreCase) >= 0).ToList();
            search.TextChanged += (s, e) => Filter();
            var template = Kit.Text(new SheetExportOptions().Template, 260);
            void Names() { foreach (var r in rows) r.File = SheetExporter.FileName(r.Item, template.Text); }
            template.TextChanged += (s, e) => Names();

            var folder = Kit.Text(string.IsNullOrEmpty(doc.PathName) || doc.IsModelInCloud
                ? Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)
                : Path.Combine(Path.GetDirectoryName(doc.PathName)!, "Export"), 420);
            var browse = Kit.Button("Browse", () => folder.Text = Kit.PickFolder(folder.Text) ?? folder.Text);
            var pdf = Kit.Check("PDF", true);
            var combine = Kit.Check("One combined PDF");
            var dwg = Kit.Check("DWG");
            var setups = Kit.Combo(new object[] { "Default DWG settings" }.Concat(BaseExportOptions.GetPredefinedSetupNames(doc)), 190);
            var overwrite = Kit.Check("Replace existing files");
            void Tick(bool on) { foreach (Row r in grid.Items) r.Selected = on; }

            win.Body = Kit.Fill(grid,
                Kit.Row(Kit.Label("Folder"), folder, browse),
                Kit.Row(Kit.Label("File name"), template, Kit.Label("{Number} {Name} {Revision} {RevisionDate} {ProjectNumber} {ProjectName} {Date} or any sheet parameter")),
                Kit.Row(pdf, combine, dwg, setups, overwrite),
                Kit.Row(Kit.Label("Search"), search, Kit.Button("Tick shown", () => Tick(true)), Kit.Button("Untick shown", () => Tick(false))));

            win.AddButton("Open folder", () => { if (Directory.Exists(folder.Text)) Kit.Reveal(folder.Text); });
            win.AddButton("Export", () =>
            {
                var chosen = rows.Where(r => r.Selected).ToList();
                if (chosen.Count == 0) { win.Status = "Tick at least one sheet."; return; }
                if (pdf.IsChecked != true && dwg.IsChecked != true) { win.Status = "Choose PDF, DWG or both."; return; }
                if (!Path.IsPathRooted(folder.Text)) { win.Status = "Choose a folder."; return; }
                var options = new SheetExportOptions
                {
                    Folder = folder.Text, Template = template.Text, Pdf = pdf.IsChecked == true, Dwg = dwg.IsChecked == true,
                    CombinePdf = combine.IsChecked == true, Overwrite = overwrite.IsChecked == true,
                    CombinedName = string.IsNullOrEmpty(doc.Title) ? "Sheets" : doc.Title,
                    DwgSetup = setups.SelectedIndex > 0 ? (string)setups.SelectedItem : ""
                };
                foreach (var r in rows) r.Outcome = "";
                win.IsEnabled = false;
                List<ExportResult> results;
                try
                {
                    results = SheetExporter.Export(doc, chosen.Select(r => r.Item).ToList(), options, (i, name) =>
                    {
                        win.Status = $"{i + 1} of {chosen.Count}: {name}";
                        win.Dispatcher.Invoke(() => { }, DispatcherPriority.Render); // repaint between sheets
                    });
                }
                finally { win.IsEnabled = true; }
                // Results come back in sheet order: an optional combined PDF, then the files for each sheet.
                var perSheet = (options.Pdf && !options.CombinePdf ? 1 : 0) + (options.Dwg ? 1 : 0);
                var combined = options.Pdf && options.CombinePdf ? 1 : 0;
                for (var i = 0; i < chosen.Count; i++)
                {
                    var mine = results.Skip(combined + i * perSheet).Take(perSheet).ToList();
                    if (mine.Count == 0) mine = results.Take(1).ToList();
                    chosen[i].Outcome = string.Join("; ", mine.Select(m => m.Outcome).Distinct());
                }
                var failed = results.Count(r => !r.Ok);
                win.Status = $"{results.Count - failed} file(s) exported" + (failed > 0 ? $", {failed} not exported. See the Result column." : ".");
            }, true);
            Names(); Filter();
            win.Status = $"{rows.Count} sheets in this model.";
            win.ShowDialog();
        }
    }
}
