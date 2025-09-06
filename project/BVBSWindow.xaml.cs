using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using RevitProjectDataAddin;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Interop;
using Binding = System.Windows.Data.Binding;
using Application = Autodesk.Revit.ApplicationServices.Application;
using System.Reflection;
using System.IO;

namespace RevitProjectDataAddin
{
    public partial class BVBSWindow : Window
    {
        private readonly Document _doc;
        private readonly UIDocument _uidoc;
        public ProjectData CurrentProjectData { get; set; }


        public BVBSWindow(UIDocument uidoc,Document doc)
        {
            InitializeComponent();
            _doc = doc;
            _uidoc = uidoc;
            Loaded += BVBSWindow_Loaded;
        }

        private void BVBSWindow_Loaded(object sender, RoutedEventArgs e)
        {
            string selectedProjectName = ProjectManager.SelectedProjectName;
            CurrentProjectData = StorageUtils.LoadProject(_doc, selectedProjectName);

            var bvbs = CurrentProjectData.Bvbs;          // ViewModel cho TopLeftPanel và TopRightPanel
            var bvbs1 = CurrentProjectData.Bvbs1;        // ViewModel cho DataGrid

            // Gán DataContext riêng biệt
            TopLeftPanel.DataContext = bvbs;
            TopRightPanel.DataContext = bvbs;

            // DataGrid hiển thị danh sách Kakoucho_Eifu (trong đó mỗi item có RebarDataList)
            DataGridPreview.ItemsSource = bvbs1.ListKakoucho_Eifu;

            // Save
            if (AppContext.SaveHandler == null)
            {
                AppContext.SaveHandler = new SaveKakouchoHandler();
                AppContext.SaveEvent = ExternalEvent.Create(AppContext.SaveHandler);
            }

            // Duplicate 3D views
            if (AppContext.ThreeDViewHandler == null)
            {
                AppContext.ThreeDViewHandler = new DuplicateThreeDViewHandler();
                AppContext.ThreeDViewEvent = ExternalEvent.Create(AppContext.ThreeDViewHandler);
            }

            // PDF export
            if (AppContext.PDFHandler == null)
            {
                AppContext.PDFHandler = new PDFexportHandler();
                AppContext.PDFEvent = ExternalEvent.Create(AppContext.PDFHandler);
            }

            // >>> NEW: Apply Comments
            if (AppContext.ApplyCommentsHandler == null)
            {
                AppContext.ApplyCommentsHandler = new ApplyCommentsHandler();
                AppContext.ApplyCommentsEvent = ExternalEvent.Create(AppContext.ApplyCommentsHandler);
            }
            // <<< NEW

            // (tuỳ dự án) chọn các Shared Parameters từ Titleblock để bind
            List<string> selectedNames = new List<string>
            {
                "KakouchoEifuName",
                "RebarData_番号",
                "RebarData_数量",
                "RebarData_TypeName",
            };
            BindSelectedSharedParametersFromTitleblock(_doc, selectedNames);
        }


        private void LoadButtonData_Click(object sender, RoutedEventArgs e)
        {
            var manualinput = CurrentProjectData.Bvbs.ManualInput;
            var filter = CurrentProjectData.Bvbs.Revitfilter;
            var _selectedKakoucho_Eifu = new Kakoucho_Eifu(_doc, manualinput,filter);
            MainWindow mainWindow = new MainWindow(_uidoc, _doc, CurrentProjectData, SaveSource.FromLoad, _selectedKakoucho_Eifu);
            // Gọi phương thức LoadData_Click của MainWindow
            mainWindow.LoadData();
            mainWindow.OnSavedCallback = () =>
            {
                RefreshDataGrid();
            };
            mainWindow.Show();
        }

        private void ManualInputButton_Click(object sender, RoutedEventArgs e)
        {
            var manualinput = CurrentProjectData.Bvbs.ManualInput;
            var filter = CurrentProjectData.Bvbs.Revitfilter;
            var _selectedKakoucho_Eifu = new Kakoucho_Eifu(_doc, manualinput,filter);
            MainWindow mainWindow = new MainWindow(_uidoc,_doc, CurrentProjectData, SaveSource.FromManual, _selectedKakoucho_Eifu);
            mainWindow.OnSavedCallback = () =>
            {
                RefreshDataGrid();
            };
            mainWindow.Show();
        }
        private void OpenSelectedData_Click(object sender, RoutedEventArgs e)
        {
            // Lấy item được chọn từ DataGrid
            var selected = (Kakoucho_Eifu)DataGridPreview.SelectedItem;
            if (selected == null)
            {
                MessageBox.Show("データを選択してください。", "注意", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            // Dựa trên selected.Id, tìm BVBS1 tương ứng trong CurrentProjectData.Bvbs1
            var bvbs1 = CurrentProjectData.Bvbs1;
            if (bvbs1 == null || bvbs1.ListKakoucho_Eifu == null)
            {
                MessageBox.Show("加工帳データが見つかりません。", "エラー", MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }

            // Tìm đúng đối tượng Kakoucho_Eifu dựa theo selected.Id
            var _selectedKakoucho_Eifu = bvbs1.ListKakoucho_Eifu.FirstOrDefault(k => k.Id == selected.Id);
            if (_selectedKakoucho_Eifu == null)
            {
                MessageBox.Show("選択されたIDに一致する加工帳が見つかりません。", "エラー", MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }

            // Kiểm tra nếu cửa sổ chưa mở, thì mở cửa sổ mới.
            MainWindow mainWindow = new MainWindow(_uidoc,_doc, CurrentProjectData, SaveSource.FromOpen, _selectedKakoucho_Eifu);
            mainWindow.OnSavedCallback = () =>
            {
                RefreshDataGrid();
            };
            mainWindow.Show();
        }

        private void RenameSelectedData_Click(object sender, RoutedEventArgs e)
        {
            var selected = (Kakoucho_Eifu)DataGridPreview.SelectedItem;
            if (selected == null)
            {
                MessageBox.Show("データを選択してください。", "注意", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var inputDialog = new InputNameDialog(
                CurrentProjectData.Bvbs1.ListKakoucho_Eifu
                    .Where(k => k != selected)
                    .Select(k => k.Kakoucho_EifuName)
                    .ToList(),
                selected.Kakoucho_EifuName
            );

            if (inputDialog.ShowDialog() == true)
            {
                string newName = inputDialog.InputName;

                // Cập nhật tên mới cho đối tượng được chọn
                selected.Kakoucho_EifuName = newName;
                selected.UpdatedAt = DateTime.Now;
                selected.LastUpdatedBy = _doc.Application.Username;

                // Lưu lại thay đổi vào project
                //StorageUtils.SaveProject(_doc, CurrentProjectData);
                AppContext.SaveHandler.Document = _doc;
                AppContext.SaveHandler.ProjectData = CurrentProjectData;
                AppContext.SaveEvent.Raise();
                // ⚠️ Cập nhật lại ItemsSource để DataGrid load dữ liệu mới
                DataGridPreview.ItemsSource = null;
                DataGridPreview.ItemsSource = CurrentProjectData.Bvbs1.ListKakoucho_Eifu;

                //MessageBox.Show("名前が変更されました。", "成功", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }

        private void DeleteSelectedData_Click(object sender, RoutedEventArgs e)
        {
            var selected = (Kakoucho_Eifu)DataGridPreview.SelectedItem;
            if (selected == null)
            {
                MessageBox.Show("データを選択してください。", "注意", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            // Xác nhận xóa
            var result = MessageBox.Show(
                "選択したデータを削除してもよろしいですか？",
                "確認",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question
            );

            if (result == MessageBoxResult.Yes)
            {
                // Xóa mục đã chọn khỏi danh sách
                CurrentProjectData.Bvbs1.ListKakoucho_Eifu.Remove(selected);

                // Cập nhật lại ProjectData
                //StorageUtils.SaveProject(_doc, CurrentProjectData);
                AppContext.SaveHandler.Document = _doc;
                AppContext.SaveHandler.ProjectData = CurrentProjectData;
                AppContext.SaveEvent.Raise();
                // ⚠️ Cập nhật lại ItemsSource để DataGrid load dữ liệu mới
                RefreshDataGrid();

                // Thông báo thành công
                //MessageBox.Show("データが削除されました。", "成功", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }
        private void DataGridPreview_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            var selected = (Kakoucho_Eifu)DataGridPreview.SelectedItem;
            if (selected == null)
                return;
            // Cap nhat ManualInput tong theo du lieu UsedInputType luu trong Kakoucho_Eifu da tao
            CurrentProjectData.Bvbs.ManualInput = selected.UsedInputType;
            // Cap nhat RevitFilter tong theo du lieu UsedFilter luu trong Kakoucho_Eifu da tao
            CurrentProjectData.Bvbs.Revitfilter = selected.UsedFilter;
        }
        private void RefreshDataGrid()
        {
            var bvbs1 = CurrentProjectData.Bvbs1;
            if (bvbs1?.ListKakoucho_Eifu != null)
            {
                DataGridPreview.ItemsSource = null; // Reset binding
                DataGridPreview.ItemsSource = bvbs1.ListKakoucho_Eifu;
            }
        }
        private static void BindSelectedSharedParametersFromTitleblock(Document doc, List<string> selectedParamNames)
        {
            Application app = doc.Application;
            BindingMap bindingMap = doc.ParameterBindings;
            string dllFolder = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
            string sharedParamPath = Path.Combine(dllFolder, "MySharedParameter.txt");

            doc.Application.SharedParametersFilename = sharedParamPath;
            DefinitionFile sharedParameterFile = app.OpenSharedParameterFile();

            if (sharedParameterFile == null)
            {
                TaskDialog.Show("Error", "Chưa cấu hình SharedParameter file.");
                return;
            }

            // Lấy các ExternalDefinition từ SharedParameter file
            Dictionary<string, ExternalDefinition> selectedDefinitions = new Dictionary<string, ExternalDefinition>();

            foreach (DefinitionGroup group in sharedParameterFile.Groups)
            {
                foreach (Definition def in group.Definitions)
                {
                    if (def is ExternalDefinition extDef && selectedParamNames.Contains(extDef.Name))
                    {
                        selectedDefinitions[extDef.Name] = extDef;
                    }
                }
            }

            if (selectedDefinitions.Count == 0)
            {
                TaskDialog.Show("Thông báo", "Không tìm thấy SharedParameter nào phù hợp trong file.");
                return;
            }

            // Gán vào project
            using (Transaction tx = new Transaction(doc, "Bind Selected Shared Parameters"))
            {
                tx.Start();

                CategorySet catSet = app.Create.NewCategorySet();
                catSet.Insert(doc.Settings.Categories.get_Item(BuiltInCategory.OST_Sheets)); // Titleblock đặt trên Sheet

                int count = 0;

                foreach (var extDef in selectedDefinitions.Values)
                {
                    if (!bindingMap.Contains(extDef))
                    {
                        InstanceBinding binding = app.Create.NewInstanceBinding(catSet);
                        bindingMap.Insert(extDef, binding, BuiltInParameterGroup.PG_TITLE);
                        count++;
                    }
                }

                tx.Commit();
                //TaskDialog.Show("完了", $"Đã bind {count} Shared Parameter vào Project.");
            }
        }

    }

}
