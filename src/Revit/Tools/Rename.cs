using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.UI;
using BimOpenToolkit.Core;
using BimOpenToolkit.Revit.Services;
using BimOpenToolkit.Ui;

namespace BimOpenToolkit.Revit.Tools
{
    [Transaction(TransactionMode.Manual)]
    public class RenameCommand : ToolCommand
    {
        private sealed class Row : PickRow<RenameItem>
        {
            public Row(RenameItem i) : base(i) { }
            public string Current => Item.Current;
            public string Group => Item.Scope;
            private string _new = "", _status = "";
            public string NewName { get => _new; set { _new = value; Notify(nameof(NewName)); } }
            public string Status { get => _status; set { _status = value; Notify(nameof(Status)); } }
        }

        protected override void Run(UIDocument ui, IntPtr owner)
        {
            var doc = ui.Document;
            var win = new ToolWindow("Bulk Rename", "Tick items and set a rule. The preview updates as you type.", owner, 960, 660);
            var grid = Kit.Table(("Type", "Group", 1), ("Current", "Current", 2), ("New", "NewName", 2), ("Status", "Status", 1.4)).WithTicks();
            var rows = new List<Row>();
            var plan = new List<RenameRow>();
            var bulk = false;
            Action preview = () => { };
            void Changed() { if (!bulk) preview(); }

            var target = Kit.Combo(RenameTarget.All, 150);
            var search = Kit.Text("", 160);
            var find = Kit.Text("", 140, Changed);
            var replace = Kit.Text("", 140, Changed);
            var regex = Kit.Check("Pattern (regex)", false, Changed);
            var prefix = Kit.Text("", 90, Changed);
            var suffix = Kit.Text("", 90, Changed);
            var textCase = Kit.Combo(new object[] { TextCase.Unchanged, TextCase.Upper, TextCase.Lower, TextCase.Title }, 110, Changed);
            var number = Kit.Text("", 70, Changed);
            var step = Kit.Text("1", 45, Changed);
            var apply = win.AddButton("Rename", () =>
            {
                var kind = (RenameTarget)target.SelectedItem;
                var count = plan.Count(p => p.CanApply);
                if (count == 0 || !win.Confirm($"Rename {count} item(s)? You can undo this in one step.")) return;
                Renamer.Apply(doc, kind, plan);
                Load();
                win.Status = $"{count} item(s) renamed.";
            }, true);

            preview = () =>
            {
                plan = new List<RenameRow>();
                foreach (var r in rows) { r.NewName = ""; r.Status = ""; }
                apply.IsEnabled = false;
                if (!int.TryParse(step.Text, out var by) || by < 1) { win.Status = "Step must be 1 or more."; return; }
                var rule = new RenameRule
                {
                    Find = find.Text, Replace = replace.Text, UseRegex = regex.IsChecked == true, Prefix = prefix.Text, Suffix = suffix.Text,
                    Case = (TextCase)textCase.SelectedItem, NumberFrom = number.Text.Trim(), Step = by
                };
                var error = rule.Validate();
                if (error != null) { win.Status = error; return; }
                var kind = (RenameTarget)target.SelectedItem;
                var ticked = rows.Where(r => r.Selected).ToList();
                try { plan = RenamePlan.Build(ticked.Select(r => r.Item), rows.Select(r => r.Item), rule, kind.Unique, kind.Forbidden); }
                catch (System.Text.RegularExpressions.RegexMatchTimeoutException) { win.Status = "That pattern takes too long to run."; return; }
                for (var i = 0; i < ticked.Count; i++) { ticked[i].NewName = plan[i].NewName; ticked[i].Status = plan[i].Status; }
                var ready = plan.Count(p => p.CanApply);
                apply.IsEnabled = ready > 0;
                win.Status = $"{ready} of {ticked.Count} ticked item(s) will be renamed.";
            };

            void Filter() => grid.ItemsSource = rows.Where(r => (r.Group + " " + r.Current).IndexOf(search.Text, StringComparison.CurrentCultureIgnoreCase) >= 0).ToList();
            void Load()
            {
                rows = Renamer.Items(doc, (RenameTarget)target.SelectedItem).Select(i => new Row(i)).ToList();
                foreach (var r in rows) r.PropertyChanged += (s, e) => { if (e.PropertyName == nameof(Row.Selected)) Changed(); };
                Filter(); preview();
            }
            void Tick(bool on)
            {
                bulk = true;
                foreach (Row r in grid.Items) r.Selected = on;
                bulk = false;
                preview();
            }
            target.SelectionChanged += (s, e) => win.Guard(Load);
            search.TextChanged += (s, e) => Filter();

            win.Body = Kit.Fill(grid,
                Kit.Row(Kit.Label("Rename"), target, Kit.Label("Search"), search, Kit.Button("Tick shown", () => Tick(true)), Kit.Button("Untick shown", () => Tick(false))),
                Kit.Row(Kit.Label("Find"), find, Kit.Label("Replace with"), replace, regex),
                Kit.Row(Kit.Label("Prefix"), prefix, Kit.Label("Suffix"), suffix, Kit.Label("Case"), textCase, Kit.Label("Number from"), number, Kit.Label("Step"), step));
            Load();
            win.ShowDialog();
        }
    }
}
