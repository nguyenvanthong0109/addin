using System.Windows;
using System.Windows.Controls;
using System.Linq;
using System;
using RevitProjectDataAddin;
using System.Net.Mime;
using Autodesk.Revit.DB;
using System.Collections.Generic;

namespace RevitProjectDataAddin
{
    public partial class AddRebarControl : UserControl
    {
        public string Diameter => DiameterComboBox.SelectedItem != null ? (DiameterComboBox.SelectedItem as ComboBoxItem)?.Content.ToString() : "";
        public string SteelType => SteelTypeComboBox.SelectedItem != null ? (SteelTypeComboBox.SelectedItem as ComboBoxItem)?.Content.ToString() : "";
        public string Quantity => QuantityTextBox.Text;
        public string Pin => PinTextBox.Text;
        public string Level => LevelTextBox.Text;
        public string TypeName => TypeNameTextBox.Text;
        public List<ElementId> RebarIds { get;} = new List<ElementId>();


        private MainWindow _mainWindow;
        private RebarData _data;

        // Thêm thuộc tính LevelBendControl để lưu trữ đối tượng LevelBendForm
        public LevelBendForm LevelBendControl { get; private set; }

        public AddRebarControl(MainWindow mainWindow)
        {
            InitializeComponent();
            _mainWindow = mainWindow;
            _data = new RebarData(); // Khởi tạo _data để tránh lỗi NullReferenceException
            DiameterComboBox.SelectedIndex = 0;
            SteelTypeComboBox.SelectedIndex = 0;
        }

        public AddRebarControl(MainWindow mainWindow, RebarData data)
        {
            InitializeComponent();
            _mainWindow = mainWindow;
            _data = data;

            // Điền dữ liệu hiện tại vào các ComboBox và TextBox
            foreach (ComboBoxItem item in DiameterComboBox.Items)
            {
                if (item.Content.ToString() == data.Diameter)
                {
                    DiameterComboBox.SelectedItem = item;
                    break;
                }
            }

            foreach (ComboBoxItem item in SteelTypeComboBox.Items)
            {
                if (item.Content.ToString() == data.SteelType)
                {
                    SteelTypeComboBox.SelectedItem = item;
                    break;
                }
            }

            QuantityTextBox.Text = data.Quantity;
            PinTextBox.Text = data.Pin;
            LevelTextBox.Text = data.Level;
            TypeNameTextBox.Text = data.TypeName;
        }

        private void OkButton_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrEmpty(Diameter) || string.IsNullOrEmpty(SteelType))
            {
                MessageBox.Show("Vui lòng chọn '直径' và '鋼種'.", "Lỗi", MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }

            if (!int.TryParse(LevelTextBox.Text, out int levelCount) || levelCount <= 0)
            {
                MessageBox.Show("Vui lòng nhập số hợp lệ cho '何段' (phải lớn hơn 0).", "Lỗi", MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }

            int bendCount = levelCount - 1;
            if (bendCount < 0)
            {
                MessageBox.Show("Số đoạn phải lớn hơn 0 để tính số góc uốn.", "Lỗi", MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }

            int rowCount = Math.Max(levelCount, bendCount);
            double rowHeight = 35;
            double buttonAreaHeight = 50;
            double windowPadding = 60;
            double calculatedHeight = (rowCount * rowHeight) + buttonAreaHeight + windowPadding;

            Window levelBendWindow = new Window
            {
                Title = "Level and Bend Input",
                Width = 420,
                Height = calculatedHeight,
                WindowStartupLocation = WindowStartupLocation.CenterScreen,
                Content = new LevelBendForm(levelCount, bendCount, _data?.LevelValues, _data?.BendValues, _data?.X_Values, _data?.Y_Values),
                ResizeMode = ResizeMode.NoResize
            };

            bool? result = levelBendWindow.ShowDialog();
            if (result == true)
            {
                LevelBendControl = levelBendWindow.Content as LevelBendForm; // Lưu trữ LevelBendForm vào thuộc tính
                // Kiểm tra dữ liệu từ LevelBendControl
                if (LevelBendControl.LevelValues.Any(string.IsNullOrEmpty) || LevelBendControl.BendValues.Any(string.IsNullOrEmpty))
                {
                    MessageBox.Show("Vui lòng nhập đầy đủ giá trị cho các đoạn và góc uốn.", "Lỗi", MessageBoxButton.OK, MessageBoxImage.Error);
                    return;
                }

                // Đảm bảo _data không null
                if (_data == null)
                {
                    _data = new RebarData();
                }

                // Cập nhật _data
                _data.Diameter = Diameter;
                _data.SteelType = SteelType;
                _data.Quantity = Quantity;
                _data.Pin = Pin;
                _data.Level = levelCount.ToString();
                _data.TypeName = TypeName;
                _data.RebarIds = RebarIds;
                _data.LevelValues = LevelBendControl.LevelValues;
                _data.BendValues = LevelBendControl.BendValues;
                _data.X_Values = LevelBendControl.XOffsets;
                _data.Y_Values = LevelBendControl.YOffsets;

                // Gọi phương thức UpdateCanvasBasedOnMode thay vì ShowEditButtonAndData
                _mainWindow.UpdateCanvasBasedOnMode(this, LevelBendControl);

                Window parentWindow = Window.GetWindow(this);
                if (parentWindow != null)
                {
                    parentWindow.Close();
                }
            }
        }
    }
}