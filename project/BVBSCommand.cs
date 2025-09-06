using Autodesk.Revit.Attributes;
using Autodesk.Revit.UI;
using Autodesk.Revit.DB;
using System.Windows;

namespace RevitProjectDataAddin
{
    [Transaction(TransactionMode.Manual)]
    public class BVBSCommand : IExternalCommand
    {
        public Result Execute(ExternalCommandData commandData, ref string message, Autodesk.Revit.DB.ElementSet elements)
        {
            // Kiểm tra xem người dùng đã chọn project chưa
            if (!ProjectManager.HasSelectedProject)
            {
                TaskDialog.Show("Thông báo", "Vui lòng chọn project trước.");
                return Result.Cancelled;
            }

            // Lấy đối tượng Document từ commandData
            UIDocument uidoc = commandData.Application.ActiveUIDocument;
            Document doc = uidoc.Document;

            // Khởi tạo cửa sổ BVBSWindow và truyền đối tượng Document vào
            var window = new BVBSWindow(uidoc,doc);

            // Hiển thị cửa sổ dưới dạng modal
            window.Show();

            return Result.Succeeded;
        }
    }
}
