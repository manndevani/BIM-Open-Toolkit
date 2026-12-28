using System;
using System.Reflection;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Autodesk.Revit.UI;
using BimOpenToolkit.Revit.Tools;

namespace BimOpenToolkit.Revit
{
    public class App : IExternalApplication
    {
        private const string Tab = "BIM Open Toolkit";
        // Readable on both the light and the dark Revit theme.
        private static readonly Brush IconColour = new SolidColorBrush(Color.FromRgb(0x2B, 0x9F, 0xD4));

        public Result OnStartup(UIControlledApplication app)
        {
            app.CreateRibbonTab(Tab);
            var output = app.CreateRibbonPanel(Tab, "Export");
            Add<ExportSheetsCommand>(output, "Export\nSheets", "\uE749", "Export many sheets to PDF and DWG with your own file names.");
            Add<ExportDataCommand>(output, "Export\nData", "\uE9D9", "Export properties or shared and geographic coordinates to CSV.");
            var edit = app.CreateRibbonPanel(Tab, "Edit");
            Add<ParametersCommand>(edit, "Parameters\nin Excel", "\uE8A9", "Export parameters to Excel, edit them, and import the changes with a preview.");
            Add<RenameCommand>(edit, "Bulk\nRename", "\uE8AC", "Rename or renumber sheets, views and rooms with a live preview.");
            var check = app.CreateRibbonPanel(Tab, "Check");
            Add<WarningsCommand>(check, "Warnings\nManager", "\uE7BA", "Group, find and export the warnings in this model.");
            Add<HealthCommand>(check, "Model\nHealth", "\uE95E", "Measure what makes a model slow or untidy. Changes nothing.");
            Add<FindCommand>(check, "Find\nby ID", "\uE721", "Select elements from a list of element ids or unique ids.");
            Add<AboutCommand>(app.CreateRibbonPanel(Tab, "Help"), "Help &\nAbout", "\uE897", "Help, privacy policy and version.", typeof(AlwaysAvailable).FullName);
            return Result.Succeeded;
        }

        public Result OnShutdown(UIControlledApplication app) => Result.Succeeded;

        private static void Add<T>(RibbonPanel panel, string text, string glyph, string tip, string? availability = null) where T : IExternalCommand
        {
            var button = new PushButtonData(typeof(T).Name, text, Assembly.GetExecutingAssembly().Location, typeof(T).FullName)
            { ToolTip = tip, LargeImage = Icon(glyph, 32), Image = Icon(glyph, 16) };
            if (availability != null) button.AvailabilityClassName = availability;
            button.SetContextualHelp(new ContextualHelp(ContextualHelpType.Url, AboutCommand.Help)); // F1
            panel.AddItem(button);
        }

        private static ImageSource Icon(string glyph, int size)
        {
            var text = new FormattedText(glyph, System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                new Typeface("Segoe MDL2 Assets"), size * 0.8, IconColour, 1.0);
            var visual = new DrawingVisual();
            using (var dc = visual.RenderOpen())
                dc.DrawText(text, new Point((size - text.Width) / 2, (size - text.Height) / 2));
            var bitmap = new RenderTargetBitmap(size, size, 96, 96, PixelFormats.Pbgra32);
            bitmap.Render(visual);
            bitmap.Freeze();
            return bitmap;
        }
    }
}
