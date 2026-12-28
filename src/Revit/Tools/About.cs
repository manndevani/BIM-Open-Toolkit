using System;
using System.Diagnostics;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;

namespace BimOpenToolkit.Revit.Tools
{
    [Transaction(TransactionMode.Manual)]
    public class AboutCommand : IExternalCommand
    {
        public const string Home = "https://github.com/manndevani/BIM-Open-Toolkit";
        public const string Help = Home + "/blob/main/docs/HELP.md";
        public const string Privacy = Home + "/blob/main/docs/PRIVACY.md";

        public Result Execute(ExternalCommandData data, ref string message, ElementSet elements)
        {
            var version = typeof(AboutCommand).Assembly.GetName().Version;
            var dialog = new TaskDialog("BIM Open Toolkit")
            {
                MainInstruction = $"BIM Open Toolkit {version?.ToString(3)}",
                MainContent = "Free and open source (MIT licence). The tools work offline and send nothing. The links below open your web browser.\n\nNot affiliated with or endorsed by Autodesk.",
                CommonButtons = TaskDialogCommonButtons.Close
            };
            dialog.AddCommandLink(TaskDialogCommandLinkId.CommandLink1, "Help");
            dialog.AddCommandLink(TaskDialogCommandLinkId.CommandLink2, "Privacy policy");
            dialog.AddCommandLink(TaskDialogCommandLinkId.CommandLink3, "Report a problem");
            switch (dialog.Show())
            {
                case TaskDialogResult.CommandLink1: Open(Help); break;
                case TaskDialogResult.CommandLink2: Open(Privacy); break;
                case TaskDialogResult.CommandLink3: Open(Home + "/issues"); break;
            }
            return Result.Succeeded;
        }

        private static void Open(string url) => Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
    }

    /// <summary>Lets About work before a project is open.</summary>
    public class AlwaysAvailable : IExternalCommandAvailability
    {
        public bool IsCommandAvailable(UIApplication app, CategorySet selected) => true;
    }
}
