using Autodesk.Revit.UI;
using System;
using System.Reflection;
namespace RevitProjectDataAddin
{
    public class App : IExternalApplication
    {
        public Result OnStartup(UIControlledApplication application)
        {
            string tabName = "DBS0";
            try { application.CreateRibbonTab(tabName); } catch { }

            RibbonPanel panel1 = application.CreateRibbonPanel(tabName, "Main");
            PushButton homepageButton = panel1.AddItem(new PushButtonData(
                "Homepage",
                "Homepage",
                Assembly.GetExecutingAssembly().Location,
                "RevitProjectDataAddin.SelectProjectCommand")) as PushButton;

            RibbonPanel panel2 = application.CreateRibbonPanel(tabName, "BVBS");
            PushButtonData bvbsButtonData = new PushButtonData(
                "BVBSButton",
                "BVBS",
                Assembly.GetExecutingAssembly().Location,
                "RevitProjectDataAddin.BVBSCommand");

            PushButton bvbsButton = panel2.AddItem(bvbsButtonData) as PushButton;
            bvbsButton.Enabled = false;
            BVBSButtonManager.SetButton(bvbsButton);

            return Result.Succeeded;
        }

        public Result OnShutdown(UIControlledApplication application)
        {
            return Result.Succeeded;
        }
    }
}
