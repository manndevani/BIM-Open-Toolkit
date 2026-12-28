using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using BimOpenToolkit.Core;
using BimOpenToolkit.Revit.Services;
using Button = System.Windows.Controls.Button;
using TextBox = System.Windows.Controls.TextBox;

namespace BimOpenToolkit.SmokeTests
{
    /// <summary>Starts each installed ribbon command, presses its real buttons, and saves pictures of the windows.</summary>
    internal sealed class WindowTests
    {
        private sealed class Case
        {
            public Case(string panel, string command, params Action<Window>[] steps) { Panel = panel; Command = command; Steps = steps; }
            public string Panel { get; }
            public string Command { get; }
            public Action<Window>[] Steps { get; }
        }

        private readonly UIApplication _ui;
        private readonly string _out;
        private readonly Queue<Case> _cases;
        private readonly List<string> _log = new List<string>();
        private readonly DispatcherTimer _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
        private Case? _current;
        private int _step, _waited;
        private bool _importDone, _done;

        public WindowTests(UIApplication ui, string output)
        {
            _ui = ui; _out = output;
            _cases = new Queue<Case>(new[]
            {
                new Case("Export", "ExportSheetsCommand", w => Press(w, "Tick shown"), w => Tick(w, "DWG"), w => Press(w, "Export"), w => Expect(w, "16 file(s) exported.")),
                new Case("Export", "ExportDataCommand"),
                new Case("Edit", "ParametersCommand", w => Choose(w, "Walls"), w => Press(w, "Tick shown")),
                new Case("Edit", "RenameCommand", w => Press(w, "Tick shown"), w => Text(w, 3, "ARC-"), w => Expect(w, "8 of 8 ticked item(s) will be renamed."), w => Picture(w, "RenamePreview"), w => Press(w, "Rename"), w => Expect(w, "8 item(s) renamed.")),
                new Case("Check", "WarningsCommand", w => Find<DataGrid>(w).First().SelectedIndex = 0),
                new Case("Check", "HealthCommand"),
                new Case("Check", "FindCommand", w => Text(w, 0, "999999999"), w => Press(w, "Find"), w => Expect(w, "None of these ids are in this model.")),
                new Case("Help", "AboutCommand")
            });
            _timer.Tick += (s, e) => Tick();
            _timer.Start();
            _ui.DialogBoxShowing += (s, e) =>
            {
                if (_current?.Command != "AboutCommand" || !(e is Autodesk.Revit.UI.Events.TaskDialogShowingEventArgs about)) return;
                _log.Add((about.Message.StartsWith("BIM Open Toolkit ") ? "PASS" : "FAIL") + " dialog AboutCommand: " + about.Message);
                e.OverrideResult((int)TaskDialogResult.Close);
                _current = null;
            };
        }

        public void Next()
        {
            if (_done || _current != null) return;
            if (_cases.Count > 0)
            {
                _current = _cases.Dequeue(); _step = _waited = 0;
                var id = RevitCommandId.LookupCommandId($"CustomCtrl_%CustomCtrl_%BIM Open Toolkit%{_current.Panel}%{_current.Command}");
                if (id == null) { _log.Add("FAIL " + _current.Command + ": not on the ribbon"); _current = null; }
                else _ui.PostCommand(id);
                return;
            }
            if (!_importDone) { _importDone = true; Import(); return; }
            _done = true;
            _timer.Stop();
            _log.Add("DONE");
            File.WriteAllLines(Path.Combine(_out, "windows.txt"), _log);
        }

        private void Tick()
        {
            if (_current == null) return;
            // A message box blocks the tool; accept it the way a user would.
            var box = FindWindow("#32770", "Bulk Rename");
            if (box != IntPtr.Zero) { SendMessage(box, 0x0111, (IntPtr)1, IntPtr.Zero); return; }
            var window = HwndSource.CurrentSources.Cast<PresentationSource>().Select(s => s.RootVisual).OfType<Window>().LastOrDefault(w => w.GetType().Name == "ToolWindow" && w.IsVisible);
            if (window == null)
            {
                if (++_waited > 50) { _log.Add($"FAIL {_current.Command}: no window appeared"); _current = null; }
                return;
            }
            if (!window.IsEnabled) return;
            try
            {
                if (_step < _current.Steps.Length)
                {
                    // A step can open a message box, which re-enters this timer.
                    var step = _current.Steps[_step++];
                    step(window);
                    return;
                }
                Picture(window, _current.Command);
                _log.Add("PASS window " + _current.Command + ": " + Status(window));
            }
            catch (Exception ex) { Picture(window, _current.Command); _log.Add($"FAIL window {_current.Command}: {ex.Message}"); }
            _current = null;
            window.Close();
        }

        private void Import()
        {
            var doc = _ui.ActiveUIDocument.Document;
            var walls = new FilteredElementCollector(doc).OfClass(typeof(Wall)).ToElements().ToList();
            var comments = new ParameterColumn((long)BuiltInParameter.ALL_MODEL_INSTANCE_COMMENTS, LabelUtils.GetLabelFor(BuiltInParameter.ALL_MODEL_INSTANCE_COMMENTS), false);
            var path = Path.Combine(_out, "import.xlsx");
            ParameterWorkbook.Export(path, "Walls", walls, new[] { comments });
            var book = Xlsx.Read(path);
            for (var i = 1; i < book[0].Rows.Count; i++) book[0].Rows[i][2] = i % 2 == 0 ? "Fire rating 60 min" : "Fire rating 90 min";
            Xlsx.Write(path, book.ToArray());
            var type = AppDomain.CurrentDomain.GetAssemblies().First(a => a.GetName().Name == "BimOpenToolkit.Revit").GetType("BimOpenToolkit.Revit.Tools.ParametersCommand")!;
            _current = new Case("", "ImportReview", w => Picture(w, "ImportPreview"), w => Press(w, "Apply changes"), w => Expect(w, $"{walls.Count} value(s) changed, 0 skipped. Undo once to revert."));
            _step = _waited = 0;
            type.GetMethod("Import", BindingFlags.NonPublic | BindingFlags.Static)!.Invoke(null, new object[] { doc, path, _ui.MainWindowHandle });
        }

        private static string Status(Window w) => (string)w.GetType().GetProperty("Status")!.GetValue(w)!;
        private static void Expect(Window w, string status) { if (Status(w) != status) throw new Exception($"expected '{status}', got '{Status(w)}'"); }
        private static void Press(Window w, string text) => Find<Button>(w).First(b => (string)b.Content == text && b.IsEnabled).RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
        private static void Tick(Window w, string text) => Find<CheckBox>(w).First(c => c.Content as string == text).IsChecked = true;
        private static void Choose(Window w, string start) { var c = Find<System.Windows.Controls.ComboBox>(w).First(); c.SelectedItem = c.Items.Cast<object>().First(i => i.ToString()!.StartsWith(start)); }
        private static void Text(Window w, int index, string text) => Find<TextBox>(w).ElementAt(index).Text = text;

        private static IEnumerable<T> Find<T>(DependencyObject root) where T : DependencyObject
        {
            for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
            {
                var child = VisualTreeHelper.GetChild(root, i);
                if (child is T hit) yield return hit;
                foreach (var inner in Find<T>(child)) yield return inner;
            }
        }

        private void Picture(Window w, string name)
        {
            var bitmap = new RenderTargetBitmap((int)(w.ActualWidth * 1.5), (int)(w.ActualHeight * 1.5), 144, 144, PixelFormats.Pbgra32);
            bitmap.Render(w);
            var png = new PngBitmapEncoder();
            png.Frames.Add(BitmapFrame.Create(bitmap));
            using (var file = File.Create(Path.Combine(_out, name + ".png"))) png.Save(file);
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr FindWindow(string type, string title);
        [DllImport("user32.dll")] private static extern IntPtr SendMessage(IntPtr window, int message, IntPtr w, IntPtr l);
    }
}
