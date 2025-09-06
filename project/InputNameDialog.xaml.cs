using System.Collections.Generic;
using System.Windows;

namespace RevitProjectDataAddin
{
    public partial class InputNameDialog : Window
    {
        private readonly List<string> _existingNames;
        public string InputName { get; private set; }

        public InputNameDialog(List<string> existingNames, string currentName = "")
        {
            InitializeComponent();
            _existingNames = existingNames;
            InputTextBox.Text = currentName; // Hiển thị tên cũ để sửa
            // Bôi xanh toàn bộ tên để người dùng chỉnh sửa ngay
            InputTextBox.SelectAll();
            // Đặt focus vào TextBox
            InputTextBox.Focus();
        }

        private void OkButton_Click(object sender, RoutedEventArgs e)
        {
            var name = InputTextBox.Text.Trim();
            if (string.IsNullOrEmpty(name))
            {
                MessageBox.Show("名前を入力してください。", "エラー", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (_existingNames.Contains(name))
            {
                MessageBox.Show("同じ名前が既に存在しています。", "エラー", MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }

            InputName = name;
            DialogResult = true;
            Close();
        }

        private void CancelButton_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }
    }
}
