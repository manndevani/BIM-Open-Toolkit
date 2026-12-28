using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using BimOpenToolkit.Revit.Services;
using BimOpenToolkit.Ui;

namespace BimOpenToolkit.Revit.Tools
{
    [Transaction(TransactionMode.Manual)]
    public class ParametersCommand : ToolCommand
    {
        private sealed class Row : PickRow<ParameterColumn>
        {
            public Row(ParameterColumn c) : base(c) { }
            public string Name => Item.Name;
            public string Access => Item.Access;
        }

        protected override void Run(UIDocument ui, IntPtr owner)
        {
            var doc = ui.Document;
            var categories = ParameterWorkbook.Categories(doc);
            var win = new ToolWindow("Parameters in Excel",
                "1. Export a category.  2. Edit the cells in Excel and save.  3. Import to preview and apply the changes.", owner, 760, 620);
            var grid = Kit.Table(("Parameter", "Name", 3), ("Access", "Access", 1)).WithTicks();
            var rows = new List<Row>();
            var search = Kit.Text("", 160);
            var category = Kit.Combo(categories.Select(c => (object)$"{c.Key} ({c.Value.Count})"), 260);
            void Filter() => grid.ItemsSource = rows.Where(r => r.Name.IndexOf(search.Text, StringComparison.CurrentCultureIgnoreCase) >= 0).ToList();
            void Load()
            {
                rows = category.SelectedIndex < 0 ? new List<Row>()
                    : ParameterWorkbook.Columns(categories[category.SelectedIndex].Value).Select(c => new Row(c)).ToList();
                Filter();
            }
            category.SelectionChanged += (s, e) => win.Guard(Load);
            search.TextChanged += (s, e) => Filter();
            void Tick(bool on) { foreach (Row r in grid.Items) r.Selected = on; }

            win.Body = Kit.Fill(grid,
                Kit.Row(Kit.Label("Category"), category, Kit.Label("Search"), search),
                Kit.Row(Kit.Button("Tick shown", () => Tick(true)), Kit.Button("Untick shown", () => Tick(false))));
            win.AddButton("Import...", () =>
            {
                var path = Kit.OpenFile();
                if (path != null) Import(doc, path, new System.Windows.Interop.WindowInteropHelper(win).Handle);
            });
            win.AddButton("Export...", () =>
            {
                var picked = rows.Where(r => r.Selected).Select(r => r.Item).ToList();
                if (picked.Count == 0) { win.Status = "Tick at least one parameter."; return; }
                var chosen = categories[category.SelectedIndex];
                var path = Kit.SaveFile($"{doc.Title} - {chosen.Key}");
                if (path == null) return;
                ParameterWorkbook.Export(path, chosen.Key, chosen.Value, picked);
                win.Status = $"Exported {chosen.Value.Count} elements.";
                Kit.Reveal(path);
            }, true);
            Load();
            win.ShowDialog();
        }

        private static void Import(Document doc, string path, IntPtr owner)
        {
            var rows = ParameterWorkbook.Preview(doc, path);
            var ready = rows.Count(r => r.CanApply);
            var win = new ToolWindow("Review changes", "Only cells that differ from the model are listed. Nothing changes until you apply.", owner, 960, 600);
            var grid = Kit.Table(("Element", "Element", 2), ("Parameter", "Parameter", 1.5), ("Now", "OldValue", 1.5), ("New", "NewValue", 1.5), ("Status", "Status", 1.6));
            grid.ItemsSource = rows;
            win.Body = grid;
            win.Status = rows.Count == 0 ? "The workbook matches the model. Nothing to change." : $"{ready} change(s) ready, {rows.Count - ready} will be skipped.";
            win.AddButton("Close", win.Close);
            System.Windows.Controls.Button? apply = null;
            apply = win.AddButton("Apply changes", () =>
            {
                var done = ParameterWorkbook.Apply(doc, rows);
                grid.Items.Refresh();
                apply!.IsEnabled = false;
                win.Status = $"{done} value(s) changed, {rows.Count - done} skipped. Undo once to revert.";
            }, true);
            apply.IsEnabled = ready > 0;
            win.ShowDialog();
        }
    }
}
