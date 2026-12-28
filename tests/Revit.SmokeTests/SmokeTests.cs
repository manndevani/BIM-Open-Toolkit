using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Autodesk.Revit.ApplicationServices;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Architecture;
using Autodesk.Revit.UI;
using BimOpenToolkit.Core;
using BimOpenToolkit.Revit.Services;

namespace BimOpenToolkit.SmokeTests
{
    /// <summary>Runs every Revit service against a model it builds itself, then writes results.txt.
    /// Does nothing unless the BOTK_SMOKE environment variable names an output folder.</summary>
    public class SmokeApp : IExternalApplication
    {
        private string _out = "";
        private WindowTests? _windows;
        private readonly List<string> _log = new List<string>();

        public Result OnStartup(UIControlledApplication app)
        {
            _out = Environment.GetEnvironmentVariable("BOTK_SMOKE") ?? "";
            if (_out.Length > 0) {
                app.ControlledApplication.ApplicationInitialized += (s, e) => RunAll((Application)s!);
                app.Idling += OpenModel;
            }
            return Result.Succeeded;
        }

        private void OpenModel(object? sender, Autodesk.Revit.UI.Events.IdlingEventArgs e)
        {
            var ui = (UIApplication)sender!;
            if (_windows != null) { _windows.Next(); return; } // Revit forbids subscribing to Idling from inside Idling
            ui.OpenAndActivateDocument(Path.Combine(_out, "test.rvt"));
            _windows = new WindowTests(ui, _out);
        }

        public Result OnShutdown(UIControlledApplication app) => Result.Succeeded;

        private void Test(string name, Action body)
        {
            try { body(); _log.Add("PASS " + name); }
            catch (Exception ex) { _log.Add($"FAIL {name}: {ex.GetType().Name}: {ex.Message} {ex.StackTrace?.Split('\n').FirstOrDefault(l => l.Contains("SmokeTests"))?.Trim()}"); }
        }

        private static void Check(bool ok, string what) { if (!ok) throw new Exception(what); }
        private static void Equal<T>(T expected, T actual, string what) => Check(Equals(expected, actual), $"{what}: expected '{expected}', got '{actual}'");

        private void RunAll(Application app)
        {
            Directory.CreateDirectory(_out);
            Document? doc = null;
            // Nobody is there to click OK, so accept warnings. Errors still fail the test.
            app.FailuresProcessing += (s, e) => e.GetFailuresAccessor().DeleteAllWarnings();
            try
            {
                doc = app.NewProjectDocument(UnitSystem.Metric);
                Build(doc);
                Tests(doc);
                Present(doc);
                doc.SaveAs(Path.Combine(_out, "test.rvt")); // opened afterwards for checking the windows by hand
            }
            catch (Exception ex) { _log.Add("FAIL setup: " + ex); }
            finally
            {
                try { doc?.Close(false); } catch (Exception ex) { _log.Add("NOTE close: " + ex.Message); }
                _log.Add("DONE");
                File.WriteAllLines(Path.Combine(_out, "results.txt"), _log);
            }
        }

        private readonly List<ViewSheet> _sheets = new List<ViewSheet>();
        private readonly List<Wall> _walls = new List<Wall>();
        private readonly List<Room> _rooms = new List<Room>();

        private void Build(Document doc)
        {
            Common.Transact(doc, "Build test model", () =>
            {
                var level = new FilteredElementCollector(doc).OfClass(typeof(Level)).Cast<Level>().FirstOrDefault() ?? Level.Create(doc, 0);
                var type = new FilteredElementCollector(doc).OfClass(typeof(WallType)).Cast<WallType>().First(t => t.Kind == WallKind.Basic);
                var p = new[] { new XYZ(0, 0, 0), new XYZ(40, 0, 0), new XYZ(40, 20, 0), new XYZ(0, 20, 0) };
                for (var i = 0; i < 4; i++) _walls.Add(Wall.Create(doc, Line.CreateBound(p[i], p[(i + 1) % 4]), type.Id, level.Id, 10, 0, false, false));
                _walls.Add(Wall.Create(doc, Line.CreateBound(new XYZ(20, 0, 0), new XYZ(20, 20, 0)), type.Id, level.Id, 10, 0, false, false));
                doc.Regenerate();
                _rooms.Add(doc.Create.NewRoom(level, new UV(10, 10)));
                _rooms.Add(doc.Create.NewRoom(level, new UV(30, 10)));
                var plan = new FilteredElementCollector(doc).OfClass(typeof(ViewPlan)).Cast<ViewPlan>().FirstOrDefault(v => !v.IsTemplate && v.ViewType == ViewType.FloorPlan)
                    ?? ViewPlan.Create(doc, new FilteredElementCollector(doc).OfClass(typeof(ViewFamilyType)).Cast<ViewFamilyType>().First(t => t.ViewFamily == ViewFamily.FloorPlan).Id, level.Id);
                foreach (var n in new[] { "A101", "A102", "A103" })
                {
                    var s = ViewSheet.Create(doc, ElementId.InvalidElementId);
                    s.SheetNumber = n;
                    s.Name = "Plan L1/East"; // same name on purpose, with a character Windows forbids in file names
                    _sheets.Add(s);
                }
                Viewport.Create(doc, _sheets[0].Id, plan.Id, new XYZ(1, 1, 0));
            });
        }

        /// <summary>Gives the model realistic names, so the window pictures can be used as documentation.</summary>
        private void Present(Document doc)
        {
            Common.Transact(doc, "Present", () =>
            {
                var names = new[] { "A101|Ground Floor Plan", "A102|First Floor Plan", "A103|Roof Plan", "A201|North Elevation", "A202|South Elevation", "A301|Building Sections", "A401|Stair Details", "A501|Door Schedule" };
                while (_sheets.Count < names.Length) _sheets.Add(ViewSheet.Create(doc, ElementId.InvalidElementId));
                foreach (var s in _sheets) s.SheetNumber = Guid.NewGuid().ToString("N");
                for (var i = 0; i < names.Length; i++) { _sheets[i].SheetNumber = names[i].Split('|')[0]; _sheets[i].Name = names[i].Split('|')[1]; }
                foreach (var w in new FilteredElementCollector(doc).OfClass(typeof(Wall))) w.get_Parameter(BuiltInParameter.ALL_MODEL_INSTANCE_COMMENTS).Set("");
            });
        }

        private void Tests(Document doc)
        {
            string Out(string f) => Path.Combine(_out, f);

            Test("sheet export: PDF and DWG, colliding and unsafe names", () =>
            {
                var o = new SheetExportOptions { Folder = Out("sheets"), Template = "{Name}", Pdf = true, Dwg = true };
                var r = SheetExporter.Export(doc, _sheets, o);
                Check(r.All(x => x.Ok), string.Join(" | ", r.Select(x => x.File + "=" + x.Outcome)));
                Equal(6, Directory.GetFiles(o.Folder).Length, "files, with no strays");
                Check(SheetExporter.Export(doc, _sheets, o).All(x => x.Outcome.StartsWith("Skipped")), "existing files must be kept");
            });
            Test("sheet export: combined PDF and tokens", () =>
            {
                var o = new SheetExportOptions { Folder = Out("combined"), CombinePdf = true, CombinedName = "All" };
                var r = SheetExporter.Export(doc, _sheets, o);
                Check(r.Count == 1 && r[0].Ok, r[0].Outcome);
                Equal("A101-" + DateTime.Now.ToString("yyyy-MM-dd") + "-{Nope}", SheetExporter.FileName(_sheets[0], "{Number}-{Date}-{Nope}"), "tokens");
            });
            Test("parameters: round trip without edits finds no changes, for every category", () =>
            {
                foreach (var c in ParameterWorkbook.Categories(doc))
                {
                    var path = Out("roundtrip.xlsx");
                    ParameterWorkbook.Export(path, c.Key, c.Value, ParameterWorkbook.Columns(c.Value));
                    var diff = ParameterWorkbook.Preview(doc, path);
                    Check(diff.Count == 0, $"{c.Key}: {diff.Count} false changes, first {diff.FirstOrDefault()?.Parameter} '{diff.FirstOrDefault()?.OldValue}' -> '{diff.FirstOrDefault()?.NewValue}'");
                }
            });
            Test("parameters: edits are previewed, validated and applied", () =>
            {
                var path = Out("edit.xlsx");
                var walls = _walls.Cast<Element>().ToList();
                var comments = LabelUtils.GetLabelFor(BuiltInParameter.ALL_MODEL_INSTANCE_COMMENTS);
                var height = LabelUtils.GetLabelFor(BuiltInParameter.WALL_USER_HEIGHT_PARAM);
                var bounding = LabelUtils.GetLabelFor(BuiltInParameter.WALL_ATTR_ROOM_BOUNDING);
                var wanted = new HashSet<long> { (long)BuiltInParameter.ALL_MODEL_INSTANCE_COMMENTS, (long)BuiltInParameter.WALL_USER_HEIGHT_PARAM, (long)BuiltInParameter.WALL_ATTR_ROOM_BOUNDING };
                ParameterWorkbook.Export(path, "Walls", walls, ParameterWorkbook.Columns(walls).Where(c => wanted.Contains(c.Id)).ToList());
                var book = Xlsx.Read(path);
                var head = book[0].Rows[0];
                void Set(int row, string name, string value) => book[0].Rows[row][Array.IndexOf(head, name)] = value;
                Set(1, comments, "007, \"quoted\"\nline 2");
                Set(2, height, "4000");
                Set(3, height, "tall");
                Set(4, bounding, "No");
                Xlsx.Write(path, book.ToArray());
                var rows = ParameterWorkbook.Preview(doc, path);
                Equal(4, rows.Count, "changes");
                Equal(3, rows.Count(r => r.CanApply), "valid changes");
                Equal(3, ParameterWorkbook.Apply(doc, rows), "applied");
                Equal("007, \"quoted\"\nline 2", _walls[0].get_Parameter(BuiltInParameter.ALL_MODEL_INSTANCE_COMMENTS).AsString().Replace("\r\n", "\n").Replace('\r', '\n'), "comment");
                Check(Math.Abs(_walls[1].get_Parameter(BuiltInParameter.WALL_USER_HEIGHT_PARAM).AsDouble() * 304.8 - 4000) < 0.01, "height");
                Equal(0, _walls[3].get_Parameter(BuiltInParameter.WALL_ATTR_ROOM_BOUNDING).AsInteger(), "bounding");
                Check(ParameterWorkbook.Preview(doc, path).All(r => !r.CanApply), "a second import must have nothing left to apply");
            });
            Test("rename: shifting sheet numbers", () =>
            {
                var items = Renamer.Items(doc, RenameTarget.SheetNumbers);
                var plan = RenamePlan.Build(items, items, new RenameRule { NumberFrom = "102", Prefix = "A" }, true, RenamePlan.RevitForbidden);
                Equal(items.Count, Renamer.Apply(doc, RenameTarget.SheetNumbers, plan), "renamed");
                Equal("A102,A103,A104", string.Join(",", _sheets.Select(s => s.SheetNumber)), "numbers");
            });
            foreach (var target in RenameTarget.All)
                Test("rename: " + target.Label, () =>
                {
                    var items = Renamer.Items(doc, target);
                    Check(items.Count > 0, "no items");
                    var plan = RenamePlan.Build(items, items, new RenameRule { Suffix = "-x" }, target.Unique, target.Forbidden);
                    Check(plan.All(r => r.CanApply), string.Join(" | ", plan.Where(r => !r.CanApply).Select(r => r.Current + ": " + r.Problem)));
                    Renamer.Apply(doc, target, plan);
                    Check(Renamer.Items(doc, target).All(i => i.Current.EndsWith("-x")), "not all renamed");
                });
            Test("warnings: found and exported", () =>
            {
                Common.Transact(doc, "Duplicate wall", () => ElementTransformUtils.CopyElement(doc, _walls[0].Id, XYZ.Zero));
                var rows = Warnings.Read(doc);
                Check(rows.Any(r => r.Ids.Count > 0), "expected an overlap warning");
                Warnings.Export(Out("warnings.xlsx"), rows);
                Equal(rows.Count + 1, Xlsx.Read(Out("warnings.xlsx"))[1].Rows.Count, "rows");
            });
            Test("health check", () =>
            {
                var m = Health.Measure(doc);
                Equal(3.0, m.First(x => x.Name == "Sheets").Value, "sheets");
                Check(m.First(x => x.Name == "Warnings").Value > 0, "warnings");
                Health.Export(Out("health.xlsx"), m);
            });
            Test("find by id", () =>
            {
                var ids = Finder.Find(doc, IdParser.Parse($"{_walls[0].Id.Value}, {_walls[1].UniqueId}; 999999999 nonsense"), out var missing);
                Equal(2, ids.Count, "found");
                Equal(2, missing.Count, "missing");
            });
            Test("property export", () =>
            {
                var n = DataExporter.Properties(Out("properties.csv"), Common.Elements(doc, Scope.EntireModel, new List<ElementId>()));
                Check(n >= 8, "elements " + n);
            });
            Test("coordinates follow True North", () =>
            {
                // Turn the project 90 degrees: a wall running along project X must now run along true north or south.
                Common.Transact(doc, "Rotate", () =>
                {
                    doc.ActiveProjectLocation.SetProjectPosition(XYZ.Zero, new ProjectPosition(100, 200, 0, Math.PI / 2));
                    doc.SiteLocation.Latitude = 45 * Math.PI / 180;
                    doc.SiteLocation.Longitude = 10 * Math.PI / 180;
                });
                DataExporter.Coordinates(Out("coordinates.csv"), doc, new Element[] { _walls[0] }, false);
                var rows = File.ReadAllLines(Out("coordinates.csv")).Skip(1).Select(l => l.Split(',')).ToList();
                double N(int row, int col) => double.Parse(rows[row][col], System.Globalization.CultureInfo.InvariantCulture);
                Check(Math.Abs(N(0, 5) - 30.48) < 0.001 && Math.Abs(N(0, 6) - 60.96) < 0.001, $"origin at {rows[0][5]}, {rows[0][6]}");
                Check(Math.Abs(N(1, 5) - N(0, 5)) < 0.001 && Math.Abs(Math.Abs(N(1, 6) - N(0, 6)) - 12.192) < 0.001, $"end at {rows[1][5]}, {rows[1][6]}");
                Check(Math.Abs(N(0, 8) - 45) < 1e-7 && Math.Abs(N(1, 9) - 10) < 1e-7 && Math.Abs(Math.Abs(N(1, 8) - 45) * 111131.8 - 12.192) < 0.01, $"lat/long {rows[1][8]}, {rows[1][9]}");
            });
        }
    }
}
