using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Controls;
using Autodesk.Navisworks.Api;
using Autodesk.Navisworks.Api.Clash;
using Autodesk.Navisworks.Api.Plugins;
using BimOpenToolkit.Core;
using BimOpenToolkit.Ui;
using NavisApp = Autodesk.Navisworks.Api.Application;

namespace BimOpenToolkit.Navisworks
{
    internal static class Vendor { public const string Id = "BOTK"; }

    [Plugin("BimOpenToolkit.GroupClashes", Vendor.Id, DisplayName = "Group Clashes", ToolTip = "Group clash results by level, grid or element")]
    [AddInPlugin(AddInLocation.AddIn)]
    public class GroupClashesPlugin : ToolPlugin
    {
        private sealed class Row { public string Name { get; set; } = ""; public int Count { get; set; } }

        protected override void Run(Document doc, IntPtr owner)
        {
            var tests = Clashes.Tests(doc);
            if (tests.Count == 0) throw new InvalidOperationException("There are no clash tests yet. Create and run one in Clash Detective first.");
            var win = new ToolWindow("Group Clashes", "Turn long clash lists into groups you can assign. The preview shows the result first.", owner, 700, 560);
            var test = Kit.Combo(tests.Select(t => (object)$"{t.DisplayName} ({Clashes.Results(t).Count()})"), 260);
            var modes = new[] { "Level", "Grid intersection", "Level and grid", "Element in selection A", "Element in selection B" };
            var mode = Kit.Combo(modes, 180);
            var regroup = Kit.Check("Also regroup clashes already in groups (notes written on those groups are lost)");
            var grid = Kit.Table(("Group", "Name", 4), ("Clashes", "Count", 1));
            var plan = new List<NamedGroup<ClashResult>>();
            Button? apply = null;
            void Preview() => win.Guard(() =>
            {
                plan = test.SelectedIndex < 0 ? new List<NamedGroup<ClashResult>>()
                    : Clashes.Plan(doc, tests[test.SelectedIndex], (GroupBy)mode.SelectedIndex, regroup.IsChecked == true);
                grid.ItemsSource = plan.Select(g => new Row { Name = g.Name, Count = g.Items.Count }).ToList();
                var groups = plan.Count(g => g.Items.Count > 1);
                win.Status = $"{plan.Sum(g => g.Items.Count)} clashes: {groups} group(s), {plan.Count - groups} left single.";
                apply!.IsEnabled = groups > 0;
            });
            apply = win.AddButton("Group", () =>
            {
                var index = test.SelectedIndex;
                Clashes.Apply(doc, tests[index], plan, regroup.IsChecked == true);
                tests = Clashes.Tests(doc); // the old objects were replaced
                var groups = plan.Count(g => g.Items.Count > 1);
                plan.Clear();
                grid.ItemsSource = null;
                apply!.IsEnabled = false;
                win.Status = $"Created {groups} group(s). Undo once to revert.";
            }, true);
            test.SelectionChanged += (s, e) => Preview();
            mode.SelectionChanged += (s, e) => Preview();
            regroup.Checked += (s, e) => Preview();
            regroup.Unchecked += (s, e) => Preview();
            win.Body = Kit.Fill(grid, Kit.Row(Kit.Label("Clash test"), test, Kit.Label("Group by"), mode), Kit.Row(regroup));
            Preview();
            win.ShowDialog();
        }
    }

    [Plugin("BimOpenToolkit.ClashReport", Vendor.Id, DisplayName = "Clash Report", ToolTip = "Export every clash test to one Excel workbook")]
    [AddInPlugin(AddInLocation.AddIn)]
    public class ClashReportPlugin : ToolPlugin
    {
        protected override void Run(Document doc, IntPtr owner)
        {
            var tests = Clashes.Tests(doc);
            if (tests.Count == 0) throw new InvalidOperationException("There are no clash tests to report.");
            var path = Kit.SaveFile($"Clash report {DateTime.Now:yyyy-MM-dd}");
            if (path == null) return;
            Clashes.Report(doc, path, tests);
            Kit.Reveal(path);
        }
    }

    [Plugin("BimOpenToolkit.SearchSets", Vendor.Id, DisplayName = "Search Sets from Property", ToolTip = "Create one search set for each value of a property")]
    [AddInPlugin(AddInLocation.AddIn)]
    public class SearchSetsPlugin : ToolPlugin
    {
        private const int ScanLimit = 50000;

        private sealed class Row : PickRow<PropertyValue>
        {
            public Row(PropertyValue v) : base(v) { Selected = true; }
            public string Text => Item.Text;
            public int Count => Item.Count;
        }

        protected override void Run(Document doc, IntPtr owner)
        {
            var names = ModelData.PropertyNames(doc, ScanLimit);
            if (names.Count == 0) throw new InvalidOperationException("No properties were found in this model.");
            var win = new ToolWindow("Search Sets from Property", "Pick a property. Each ticked value becomes a search set that stays up to date.", owner, 760, 600);
            var category = Kit.Combo(names.Keys, 200);
            var property = Kit.Combo(names.First().Value, 240);
            var grid = Kit.Table(("Value", "Text", 4), ("Items", "Count", 1)).WithTicks();
            var rows = new List<Row>();
            void Tick(bool on) { foreach (var r in rows) r.Selected = on; }
            category.SelectionChanged += (s, e) => { property.ItemsSource = names[(string)category.SelectedItem].ToList(); property.SelectedIndex = 0; };
            property.SelectionChanged += (s, e) => { rows.Clear(); grid.ItemsSource = null; };
            win.AddButton("List values", () =>
            {
                if (property.SelectedItem == null) return;
                rows = ModelData.Values(doc, (string)category.SelectedItem, (string)property.SelectedItem).Select(v => new Row(v)).ToList();
                grid.ItemsSource = rows;
                win.Status = $"{rows.Count} different value(s).";
            });
            win.AddButton("Create sets", () =>
            {
                var chosen = rows.Where(r => r.Selected).Select(r => r.Item).ToList();
                if (chosen.Count == 0) { win.Status = "List the values and tick at least one."; return; }
                if (chosen.Count > 200 && !win.Confirm($"Create {chosen.Count} search sets?")) return;
                ModelData.CreateSearchSets(doc, (string)category.SelectedItem, (string)property.SelectedItem, chosen);
                win.Status = $"Created {chosen.Count} search set(s) in the Sets window.";
            }, true);
            win.Body = Kit.Fill(grid, Kit.Row(Kit.Label("Category"), category, Kit.Label("Property"), property),
                Kit.Row(Kit.Button("Tick all", () => Tick(true)), Kit.Button("Untick all", () => Tick(false))));
            win.ShowDialog();
        }
    }

    [Plugin("BimOpenToolkit.ExportProperties", Vendor.Id, DisplayName = "Export Properties", ToolTip = "Export the properties of all models, or the selection, to CSV")]
    [AddInPlugin(AddInLocation.AddIn)]
    public class ExportPropertiesPlugin : ToolPlugin
    {
        protected override void Run(Document doc, IntPtr owner)
        {
            var selected = false;
            if (!doc.CurrentSelection.IsEmpty)
            {
                var answer = System.Windows.Forms.MessageBox.Show(NavisApp.Gui.MainWindow, "Export only the selected items?\n\nYes: selection. No: all models.",
                    "Export Properties", System.Windows.Forms.MessageBoxButtons.YesNoCancel, System.Windows.Forms.MessageBoxIcon.Question);
                if (answer == System.Windows.Forms.DialogResult.Cancel) return;
                selected = answer == System.Windows.Forms.DialogResult.Yes;
            }
            var path = Kit.SaveFile("Navisworks properties", "CSV file (*.csv)|*.csv");
            if (path == null) return;
            var cancelled = false;
            var progress = NavisApp.BeginProgress("Exporting properties");
            try
            {
                // The total is unknown until the end, so the bar moves towards full without reaching it.
                ModelData.ExportProperties(doc, path, selected, n => { cancelled = !progress.Update(1 - 1 / (1 + n / 20000.0)); return !cancelled; });
            }
            finally { NavisApp.EndProgress(); }
            if (cancelled) System.Windows.Forms.MessageBox.Show(NavisApp.Gui.MainWindow, "Cancelled. The file holds only the items exported so far.", "Export Properties");
            else Kit.Reveal(path);
        }
    }
}
