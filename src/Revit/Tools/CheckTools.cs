using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Controls;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using BimOpenToolkit.Core;
using BimOpenToolkit.Revit.Services;
using BimOpenToolkit.Ui;

namespace BimOpenToolkit.Revit.Tools
{
    [Transaction(TransactionMode.Manual)]
    public class WarningsCommand : ToolCommand
    {
        private sealed class Kind
        {
            public Kind(string text, List<WarningRow> rows) { Text = text; Rows = rows; }
            public string Text { get; }
            public List<WarningRow> Rows { get; }
            public int Count => Rows.Count;
        }

        protected override void Run(UIDocument ui, IntPtr owner)
        {
            var rows = Warnings.Read(ui.Document);
            var win = new ToolWindow("Warnings Manager", "Pick a warning type, then select the elements behind it.", owner, 980, 660);
            var kinds = Kit.Table(("Count", "Count", 0), ("Warning", "Text", 1));
            var items = Kit.Table(("Elements", "Elements", 1));
            kinds.ItemsSource = rows.GroupBy(r => r.Description).OrderByDescending(g => g.Count()).Select(g => new Kind(g.Key, g.ToList())).ToList();
            kinds.SelectionChanged += (s, e) => items.ItemsSource = kinds.SelectedItems.Cast<Kind>().SelectMany(k => k.Rows).ToList();
            var body = new System.Windows.Controls.Grid();
            body.RowDefinitions.Add(new RowDefinition());
            body.RowDefinitions.Add(new RowDefinition { Height = new System.Windows.GridLength(10) });
            body.RowDefinitions.Add(new RowDefinition());
            System.Windows.Controls.Grid.SetRow(items, 2);
            body.Children.Add(kinds);
            body.Children.Add(items);
            win.Body = body;
            win.Status = rows.Count == 0 ? "This model has no warnings." : $"{rows.Count} warnings of {kinds.Items.Count} types.";

            List<ElementId>? select = null;
            win.AddButton("Export...", () =>
            {
                var path = Kit.SaveFile(ui.Document.Title + " - warnings");
                if (path == null) return;
                Warnings.Export(path, rows);
                Kit.Reveal(path);
            });
            win.AddButton("Select in model", () =>
            {
                var from = items.SelectedItems.Count > 0 ? items.SelectedItems.Cast<WarningRow>() : items.Items.Cast<WarningRow>();
                select = from.SelectMany(r => r.Ids).Distinct().Where(i => ui.Document.GetElement(i) != null).ToList();
                if (select.Count == 0) { select = null; win.Status = "Pick a warning first."; } else win.Close();
            }, true);
            win.ShowDialog();
            if (select != null) { ui.Selection.SetElementIds(select); ui.ShowElements(select); }
        }
    }

    [Transaction(TransactionMode.Manual)]
    public class HealthCommand : ToolCommand
    {
        protected override void Run(UIDocument ui, IntPtr owner)
        {
            var metrics = Services.Health.Measure(ui.Document);
            var win = new ToolWindow("Model Health", "A read-only check. Limits are rules of thumb; judge them against your project's size.", owner, 820, 560);
            var grid = Kit.Table(("Check", "Name", 2), ("Result", "Display", 0.8), ("Status", "Status", 1), ("Suggestion", "Advice", 3));
            grid.ItemsSource = metrics;
            win.Body = grid;
            win.Status = $"{metrics.Count(m => m.Status == "Needs attention")} need attention, {metrics.Count(m => m.Status == "Watch")} to watch.";
            win.AddButton("Close", win.Close);
            win.AddButton("Export...", () =>
            {
                var path = Kit.SaveFile(ui.Document.Title + " - health");
                if (path == null) return;
                Services.Health.Export(path, metrics);
                Kit.Reveal(path);
            }, true);
            win.ShowDialog();
        }
    }

    [Transaction(TransactionMode.Manual)]
    public class FindCommand : ToolCommand
    {
        protected override void Run(UIDocument ui, IntPtr owner)
        {
            var win = new ToolWindow("Find by ID", "Paste element ids or unique ids, separated by spaces, commas or new lines.", owner, 520, 360);
            var box = new System.Windows.Controls.TextBox { AcceptsReturn = true, TextWrapping = System.Windows.TextWrapping.Wrap, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new System.Windows.Thickness(6) };
            win.Body = box;
            List<ElementId>? select = null;
            win.AddButton("Find", () =>
            {
                var found = Finder.Find(ui.Document, IdParser.Parse(box.Text), out var missing);
                if (found.Count == 0) { win.Status = "None of these ids are in this model."; return; }
                if (missing.Count > 0 && !win.Confirm($"{found.Count} found. {missing.Count} not in this model:\n{string.Join("\n", missing.Take(15))}\n\nSelect the ones found?")) return;
                select = found;
                win.Close();
            }, true);
            win.Loaded += (s, e) => box.Focus();
            win.ShowDialog();
            if (select != null) { ui.Selection.SetElementIds(select); ui.ShowElements(select); }
        }
    }

    [Transaction(TransactionMode.Manual)]
    public class ExportDataCommand : ToolCommand
    {
        protected override void Run(UIDocument ui, IntPtr owner)
        {
            var doc = ui.Document;
            var selection = ui.Selection.GetElementIds();
            var win = new ToolWindow("Export Data", "Write element data to a CSV file you can open in Excel, Power BI or GIS software.", owner, 640, 340);
            var scope = Kit.Combo(new object[] { "Entire model", "Active view", $"Selection ({selection.Count})" }, 180);
            scope.SelectedIndex = selection.Count > 0 ? 2 : 0;
            var skip = Kit.Check("Look through fittings and accessories when listing connections");
            var body = new StackPanel();
            body.Children.Add(Kit.Row(Kit.Label("Elements"), scope));
            body.Children.Add(Kit.Row(skip));
            body.Children.Add(new TextBlock
            {
                TextWrapping = System.Windows.TextWrapping.Wrap, Foreground = Kit.Muted, Margin = new System.Windows.Thickness(0, 8, 0, 0),
                Text = "Coordinates include shared easting/northing in metres, and latitude/longitude worked out from the project's site location. " +
                       "They assume that location marks the model's internal origin, so check one known point before relying on them."
            });
            win.Body = body;
            void Save(string kind, Func<string, List<Element>, int> write)
            {
                var elements = Common.Elements(doc, (Scope)scope.SelectedIndex, selection).ToList();
                if (elements.Count == 0) { win.Status = "There are no elements in that scope."; return; }
                var path = Kit.SaveFile($"{doc.Title} - {kind}", "CSV file (*.csv)|*.csv");
                if (path == null) return;
                win.Status = $"{write(path, elements)} elements exported.";
                Kit.Reveal(path);
            }
            win.AddButton("Coordinates...", () => Save("coordinates", (p, e) => DataExporter.Coordinates(p, doc, e, skip.IsChecked == true)));
            win.AddButton("Properties...", () => Save("properties", DataExporter.Properties), true);
            win.ShowDialog();
        }
    }
}
