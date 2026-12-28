using System;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;

namespace BimOpenToolkit.Revit.Tools
{
    public abstract class ToolCommand : IExternalCommand
    {
        public Result Execute(ExternalCommandData data, ref string message, ElementSet elements)
        {
            var ui = data.Application.ActiveUIDocument;
            if (ui == null || ui.Document.IsFamilyDocument)
            {
                TaskDialog.Show("BIM Open Toolkit", "Open a project first. These tools do not work in the family editor.");
                return Result.Cancelled;
            }
            try { Run(ui, data.Application.MainWindowHandle); return Result.Succeeded; }
            catch (Exception ex) { message = ex.Message; return Result.Failed; }
        }

        protected abstract void Run(UIDocument ui, IntPtr owner);
    }
}
