using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;

namespace RevitProjectDataAddin
{
    [Transaction(TransactionMode.Manual)]
    public class SelectProjectCommand : IExternalCommand
    {
        public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
        {
            var uiApp = commandData.Application;
            var uiDoc = uiApp.ActiveUIDocument;
            var doc = uiDoc.Document;

            var window = new ProjectSelectionWindow(doc);
            if (window.ShowDialog() == true)
            {
                string selectedProject = window.SelectedProjectName;
                ProjectManager.SetProject(selectedProject);
            }

            return Result.Succeeded;
        }
    }
}
