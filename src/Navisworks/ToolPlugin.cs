using System;
using Autodesk.Navisworks.Api;
using Autodesk.Navisworks.Api.Plugins;
using NavisApp = Autodesk.Navisworks.Api.Application;

namespace BimOpenToolkit.Navisworks
{
    public abstract class ToolPlugin : AddInPlugin
    {
        public override int Execute(params string[] parameters)
        {
            var doc = NavisApp.ActiveDocument;
            if (doc == null || doc.IsClear || doc.Models.Count == 0) { Tell("Open a model first."); return 0; }
            try { Run(doc, NavisApp.Gui.MainWindow.Handle); }
            catch (Exception ex) { Tell(ex.Message); }
            return 0;
        }

        protected abstract void Run(Document doc, IntPtr owner);

        private static void Tell(string text) => System.Windows.Forms.MessageBox.Show(NavisApp.Gui.MainWindow, text, "BIM Open Toolkit");
    }
}
