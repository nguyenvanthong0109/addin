
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Structure;
using Autodesk.Revit.UI;
using Microsoft.Win32;
using Microsoft.WindowsAPICodePack.Dialogs;
using QRCoder;
using SharpVectors.Converters; // Để chuyển SVG thành hình ảnh WPF
using SharpVectors.Renderers.Wpf; // Renderer cho SharpVectors
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Forms;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Media3D;
using System.Windows.Shapes;
using System.Windows.Threading;
using System.Windows.Xps;
using System.Windows.Xps.Packaging;
using static Autodesk.Revit.DB.SpecTypeId;
using Brushes = System.Windows.Media.Brushes;
using Button = System.Windows.Controls.Button;
using Color = System.Windows.Media.Color;
using Control = System.Windows.Controls.Control;
using Cursors = System.Windows.Input.Cursors;
using DragDropEffects = System.Windows.DragDropEffects;
using FontFamily = System.Windows.Media.FontFamily;
using Grid = System.Windows.Controls.Grid;
using Image = System.Windows.Controls.Image; // Thêm namespace cho QRCoder
using Line = System.Windows.Shapes.Line; // Cho SaveFileDialog
using ListBox = System.Windows.Controls.ListBox;
using MessageBox = System.Windows.MessageBox;
using Orientation = System.Windows.Controls.Orientation;
using Panel = System.Windows.Controls.Panel;
using Path = System.IO.Path;
using Point = System.Windows.Point;
using Rectangle = System.Windows.Shapes.Rectangle;
using SaveFileDialog = Microsoft.Win32.SaveFileDialog;
using SelectionMode = System.Windows.Controls.SelectionMode;
using TextBox = System.Windows.Controls.TextBox;
using View = Autodesk.Revit.DB.View;
using WinForms = System.Windows.Forms;

namespace RevitProjectDataAddin
{
    public partial class MainWindow : Window
    {
        // sự kiện giữ chuột trái để thay đổi vị trí hàng buttonC
        private Point _dragStartPoint;
        private bool _isDragging = false;
        private int _draggedIndex = -1;
        // khóa chọn hàng 2025 05 14
        private bool is複製して編集 = false;  // true: 複製して編集, false: 複製なしで編集
        // viền xanh cho buttonC 2025 05 14
        private bool isGreenSelectMode = false;  // Khi bật ButtonC
        // biến cho 編集１
        private double drawingOffsetX = 0; // Điều chỉnh vị trí X của hình vẽ trong ô vuông
        private double drawingOffsetY = 50; // Điều chỉnh vị trí Y của hình vẽ trong ô vuông
        private double drawingScaleFactor = 1.0; // Điều chỉnh tỷ lệ kích thước của hình vẽ
        // hiệu ứng cho エフ
        private Border selectedEfBorder = null; // Lưu trữ ô được chọn trong bảng エフ
        private string currentMode = "Add"; // Biến theo dõi trạng thái: "Add" hoặc "Edit"
        //hàng được chọn 
        private int selectedRowIndex = -1; // -1 nghĩa là không có hàng nào được chọn
        // BIẾN HIỆU ỨNG KHUNG VIỀN 加工帳
        private Border selectedRowBorder = null; // Lưu trữ hàng được chọn
        // BẢNG ĐIỀU KHIỂN 
        private Button lastClickedButton;
        private RebarData currentData; // Lưu trữ dữ liệu hiện tại
        private const double OriginalWidth = 160; // Chiều rộng ban đầu của nút
        private double ExtendedWidth; // Chiều rộng khi nút "dài ra"
        private readonly Color ConnectedColor = Colors.RoyalBlue; // Màu khi kết nối
        private readonly Color OriginalButtonBorderColor = Colors.Gray; // Màu viền ban đầu của nút
        private readonly Color OriginalRectangleBorderColor = Colors.Purple; // Màu viền ban đầu của hình chữ nhật
        private readonly Thickness OriginalBorderThickness = new Thickness(1); // Viền ban đầu của nút
        private readonly Thickness ConnectedBorderThickness = new Thickness(1, 1, 0, 1); // Viền khi kết nối (bỏ viền bên phải)

        private int currentEfPage = 1; // Trang hiện tại của エフ
        private const int efItemsPerPage = 8; // Số hình tối đa trong mỗi khung lớn
        private double efOffsetX = 0; // Dịch chuyển theo trục X (âm: trái, dương: phải)
        private double efOffsetY = 0; // Dịch chuyển theo trục Y (âm: lên, dương: xuống)
        private double scaleFactor = 1; // Hệ số tỷ lệ cố định (1.2 = lớn hơn 20%, có thể thay đổi)

        private Document _doc;
        private UIDocument _uidoc;
        private ObservableCollection<RebarData> rebarDataList = new ObservableCollection<RebarData>();
        private KakouMetadata kakoumetadata = new KakouMetadata();
        private ManualType manualinput;
        private FilterType revitfilter;
        private int currentPage = 1;
        private const int itemsPerPage = 13;
        // scale
        private double zoomFactor = 0.5;
        private const double ZoomStep = 0.1;
        private const double MinZoom = 0.5;
        private const double MaxZoom = 2.0;
        //加工図
        private double shapeOffsetX = 10; // Dịch chuyển theo trục X (âm: trái, dương: phải)
        private double shapeOffsetY = 0; // Dịch chuyển theo trục Y (âm: lên, dương: xuống)
        private double shapeScaleFactor = 1; // Tỷ lệ phóng to/thu nhỏ (1.0: kích thước gốc, >1: to hơn, <1: nhỏ hơn)

        private SaveSource source;
        private ProjectData currentProjectData;
        private Kakoucho_Eifu _currentKakoucho_Eifu;
        private bool _hasEverSaved = false; // Cờ đánh dấu đã bấm nút lưu ít nhất một lần

        public TrackedObject<Kakoucho_Eifu> _trackedKakoucho;
        public Action OnSavedCallback { get; set; }

        // Mặc định: KHÔNG tự renumber khi bấm OK
        private bool renumberOnOk = false;
        private List<string> loadedBvbsLines = new List<string>();

        public MainWindow(UIDocument uidoc, Document doc, ProjectData _currentProjectData, SaveSource _source, Kakoucho_Eifu _selectedKakoucho_Eifu)
        {
            InitializeComponent();
            _doc = doc;
            _uidoc = uidoc;

            // Cố định giá trị điều chỉnh vị trí và độ lớn
            shapeOffsetX = 0;  // Dịch sang phải 20 pixel
            shapeOffsetY = -2; // Dịch lên trên 10 pixel
            shapeScaleFactor = Math.Max(0.5, 0.75); // Đảm bảo shapeScaleFactor không quá nhỏ (ví dụ: tối thiểu 0.1)

            a4Border.PreviewMouseWheel += A4Border_MouseWheel;
            this.Loaded += MainWindow_Loaded;
            currentData = new RebarData();
            currentProjectData = _currentProjectData;
            _currentKakoucho_Eifu = _selectedKakoucho_Eifu;
            rebarDataList = _currentKakoucho_Eifu.StorageRebarDataList;
            kakoumetadata = _currentKakoucho_Eifu.KakouMetadata;
            manualinput = currentProjectData.Bvbs.ManualInput;
            revitfilter = currentProjectData.Bvbs.Revitfilter;
            source = _source;

            // Đoạn mã này sẽ được thực thi khi MainWindow được tạo hoặc khi bạn khởi tạo đối tượng TrackedObject
            _trackedKakoucho = new TrackedObject<Kakoucho_Eifu>(_currentKakoucho_Eifu);

            // Hiển thị thông báo để xác nhận đã tạo TrackedObject
            //MessageBox.Show("TrackedObject đã được khởi tạo");

            // Đăng ký sự kiện OnTrackedKakouchoChanged
            _trackedKakoucho.Changed += OnTrackedKakouchoChanged; // Lắng nghe sự kiện thay đổi

            // Hiển thị thông báo để xác nhận sự kiện đã được đăng ký
            //MessageBox.Show("Đã đăng ký sự kiện Changed thành công!");


            this.Closing += MainWindow_Closing;
        }

        public void DuplicateThreeDView()
        {
            // Danh sách tất cả rebarId từ mọi nhóm
            List<ElementId> allRebarIds = rebarDataList
                .SelectMany(data => data.RebarIds)
                .Distinct()
                .ToList();

            // Tạo override setting
            Autodesk.Revit.DB.Color red = new Autodesk.Revit.DB.Color(255, 0, 0); // ✅ Đúng kiểu
            FillPatternElement solidPattern = new FilteredElementCollector(_doc)
                .OfClass(typeof(FillPatternElement))
                .Cast<FillPatternElement>()
                .First(p => p.GetFillPattern().IsSolidFill);

            OverrideGraphicSettings highlightSettings = new OverrideGraphicSettings();
            highlightSettings.SetHalftone(false);
            highlightSettings.SetSurfaceForegroundPatternId(solidPattern.Id);
            highlightSettings.SetSurfaceBackgroundPatternId(solidPattern.Id);
            highlightSettings.SetSurfaceForegroundPatternColor(red);
            highlightSettings.SetSurfaceBackgroundPatternColor(red);

            OverrideGraphicSettings halftoneSettings = new OverrideGraphicSettings();
            halftoneSettings.SetHalftone(true);

            for (int i = 0; i < rebarDataList.Count; i++)
            {
                List<ElementId> highlightIds = rebarDataList[i].RebarIds;

                using (Transaction t = new Transaction(_doc, $"Duplicate View {i + 1}"))
                {
                    try
                    {
                        t.Start();

                        // Tạo View mới từ View hiện tại
                        ElementId newViewId = _doc.ActiveView.Duplicate(ViewDuplicateOption.WithDetailing);
                        View newView = _doc.GetElement(newViewId) as View;

                        // Kiểm tra xem newView có phải là View3D không
                        View3D newView3D = newView as View3D;
                        if (newView3D != null)
                        {
                            // Highlight các Rebar trong nhóm
                            foreach (ElementId rebarId in highlightIds)
                            {
                                Rebar rebar = _doc.GetElement(rebarId) as Rebar;
                                if (rebar != null)
                                {
                                    rebar.SetUnobscuredInView(newView3D, true);
                                    newView3D.SetElementOverrides(rebar.Id, highlightSettings);
                                }
                            }

                            // Rebar còn lại thì làm mờ
                            foreach (ElementId rebarId in allRebarIds)
                            {
                                if (!highlightIds.Contains(rebarId))
                                {
                                    Rebar rebar = _doc.GetElement(rebarId) as Rebar;
                                    if (rebar != null)
                                    {
                                        rebar.SetUnobscuredInView(newView3D, true);
                                        newView3D.SetElementOverrides(rebar.Id, halftoneSettings);
                                    }
                                }
                            }
                        }
                        else
                        {
                            MessageBox.Show("View tạo ra không phải là View3D.", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
                        }


                        t.Commit();
                    }
                    catch (Exception ex)
                    {
                        t.RollBack();
                        MessageBox.Show($"Lỗi khi duplicate View {i + 1}: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
                        return;
                    }
                }
            }

            MessageBox.Show("Tạo các View thành công", "Revit", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        private double TryParseDouble(string input)
        {
            return double.TryParse(input, NumberStyles.Any, CultureInfo.InvariantCulture, out double result) ? result : 0;
        }

        //hiệu ứng động khung viền bảng 加工帳
        private void StopBorderAnimation()
        {
            if (selectedRowBorder != null)
            {
                selectedRowBorder.BorderBrush = Brushes.Black;
                selectedRowBorder.BorderThickness = new Thickness(0);
                selectedRowBorder = null;
            }

        }
        private void ClearEfBorderHighlight()
        {
            if (selectedEfBorder != null)
            {
                // Chỉ xóa nếu đang là màu cam hoặc đỏ
                var currentBrush = selectedEfBorder.BorderBrush as SolidColorBrush;
                if (currentBrush != null && currentBrush.Color == Colors.Red || currentBrush.Color == Colors.Red)
                {
                    selectedEfBorder.BorderBrush = Brushes.Black;
                    selectedEfBorder.BorderThickness = new Thickness(1);
                }

                selectedEfBorder = null;
            }
        }
        // 
        private Image GenerateQrCodeSvg(string data, double width, double height)
        {
            QRCodeGenerator qrGenerator = new QRCodeGenerator();
            QRCodeData qrCodeData = qrGenerator.CreateQrCode(data, QRCodeGenerator.ECCLevel.Q);

            // Tạo QR code dưới dạng SVG
            SvgQRCode svgQRCode = new SvgQRCode(qrCodeData);
            string svgString = svgQRCode.GetGraphic(2); // 2 là kích thước module, có thể điều chỉnh

            // Cấu hình cài đặt render SVG
            WpfDrawingSettings settings = new WpfDrawingSettings
            {
                IncludeRuntime = true,
                TextAsGeometry = false
            };

            // Chuyển chuỗi SVG thành Drawing
            using (FileSvgReader reader = new FileSvgReader(settings))
            {
                using (MemoryStream ms = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(svgString)))
                {
                    Drawing drawing = reader.Read(ms);
                    Image qrImage = new Image
                    {
                        Source = new DrawingImage(drawing),
                        Width = width,
                        Height = height
                    };
                    return qrImage;
                }
            }
        }
        private void MainWindow_Loaded(object sender, RoutedEventArgs e)
        {
            DateTime today = DateTime.Now;
            var metadata = _trackedKakoucho.Value.KakouMetadata;

            lblProjectName.Text = metadata.ProjectName;
            lblLocation.Text = metadata.Location;
            lblCompany.Text = metadata.Company;
            lblRebarManufacturer.Text = metadata.RebarManufacturer;
            lblRebarMEMO.Text = metadata.RebarMemo;
            lblCreationDate.Text = metadata.CreationDate;
            lblTransportDate.Text = metadata.TransportDate;


            ExtendedWidth = CalculateExtendedWidth();

            // Đăng ký sự kiện MouseLeftButtonDown cho các TextBlock trong tiêu đề
            lblProjectName.MouseLeftButtonDown += TextBlock_MouseLeftButtonDown;
            lblRebarManufacturer.MouseLeftButtonDown += TextBlock_MouseLeftButtonDown;
            lblCompany.MouseLeftButtonDown += TextBlock_MouseLeftButtonDown;
            lblLocation.MouseLeftButtonDown += TextBlock_MouseLeftButtonDown;
            lblCreationDate.MouseLeftButtonDown += TextBlock_MouseLeftButtonDown;
            lblTransportDate.MouseLeftButtonDown += TextBlock_MouseLeftButtonDown;

            DisplayData(); // Lúc này đã an toàn để bind dữ liệu vào giao diện
            HighlightRowsBasedOnButtonC(); //Thong
            // Đặt nút Save ở trạng thái Disabled ngay khi cửa sổ mở
            saveButton.IsEnabled = true;
        }
        // bảng điều khiển 
        private double CalculateExtendedWidth()
        {
            // Lấy vị trí của nút và hình chữ nhật
            double buttonLeft = ButtonA.TransformToAncestor(this).Transform(new Point(0, 0)).X;
            double rectangleLeft = MyRectangle.TransformToAncestor(this).Transform(new Point(0, 0)).X;

            // Khoảng cách từ mép phải của nút đến mép trái của hình chữ nhật
            double distanceToRectangle = rectangleLeft - (buttonLeft + OriginalWidth);

            // Thêm một giá trị bù nhỏ để đảm bảo chạm vào hình chữ nhật
            double offset = MyRectangle.StrokeThickness / 2; // Bù cho độ dày viền của hình chữ nhật
            return OriginalWidth + distanceToRectangle + offset;
        }

        private void Button_Click(object sender, RoutedEventArgs e)
        {
            Button clickedButton = sender as Button;

            if (lastClickedButton != null && lastClickedButton != clickedButton)
            {
                AnimateButtonWidth(lastClickedButton, OriginalWidth);
                AnimateBorderColor(lastClickedButton, OriginalButtonBorderColor);
                AnimateBorderThickness(lastClickedButton, OriginalBorderThickness);
                AnimateRectangleBorderColor(OriginalRectangleBorderColor);
            }

            AnimateButtonWidth(clickedButton, ExtendedWidth);
            AnimateBorderColor(clickedButton, ConnectedColor);
            AnimateBorderThickness(clickedButton, ConnectedBorderThickness);
            AnimateRectangleBorderColor(ConnectedColor);

            RectangleCanvas.Children.Clear();

            if (clickedButton == ButtonA)
            {
                ArrowCanvas.Children.Clear();

                isGreenSelectMode = false;
                is複製して編集 = false;
                buttonCSquareRows.Clear();
                DisplayData(); // gọi lại để cập nhật hiển thị không còn viền hồng
                StopBorderAnimation();
                ClearEfBorderHighlight();

                currentMode = "Add"; // Đặt trạng thái thành "Add"

                Button addButton = new Button
                {
                    Content = "追加",
                    Width = 100,
                    Height = 40,
                    Background = Brushes.White,
                    BorderBrush = Brushes.Gray,
                    BorderThickness = new Thickness(1)
                };

                Canvas.SetLeft(addButton, (RectangleCanvas.Width - addButton.Width) / 2);
                Canvas.SetTop(addButton, 50);

                addButton.Click += (s, ev) =>
                {
                    Window addWindow = new Window
                    {
                        Title = "Add Rebar",
                        Width = 400,
                        Height = 230,
                        WindowStartupLocation = WindowStartupLocation.CenterScreen,
                        Content = new AddRebarControl(this),
                        ResizeMode = ResizeMode.NoResize
                    };
                    addWindow.ShowDialog();
                };

                RectangleCanvas.Children.Add(addButton);
            }
            else if (clickedButton == ButtonB)
            {
                ArrowCanvas.Children.Clear();
                is複製して編集 = false;
                //MessageBox.Show($"{is複製して編集}", "Thông báo", MessageBoxButton.OK, MessageBoxImage.Information);

                isGreenSelectMode = false;
                buttonCSquareRows.Clear();
                if (rebarDataList.Count > 0)
                {
                    // Tính toán trang cuối cùng
                    int totalPages = (int)Math.Ceiling((double)rebarDataList.Count / itemsPerPage);
                    currentPage = totalPages; // Di chuyển đến trang cuối cùng

                    // Đặt selectedRowIndex thành chỉ số của hàng cuối cùng
                    selectedRowIndex = rebarDataList.Count - 1;

                    // Sử dụng Dispatcher để tránh chặn UI thread
                    Dispatcher.BeginInvoke(new Action(() =>
                    {

                        DisplayData(); // Hiển thị dữ liệu của trang cuối cùng
                        HighlightRowsBasedOnButtonC();
                        // Tìm Border của hàng cuối cùng trong trang hiện tại
                        int rowIndexInCurrentPage = selectedRowIndex - ((currentPage - 1) * itemsPerPage) + 1;
                        var lastRowBorder = dataTableGrid.Children
                            .OfType<Border>()
                            .FirstOrDefault(b => Grid.GetRow(b) == rowIndexInCurrentPage && Grid.GetColumnSpan(b) == 9);

                        if (lastRowBorder != null)
                        {
                            lastRowBorder.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left)
                            {
                                RoutedEvent = UIElement.PreviewMouseLeftButtonDownEvent,
                                Source = lastRowBorder
                            });
                        }
                    }));
                }
                else
                {
                    MessageBox.Show("Bảng 加工帳 không có dữ liệu.", "Thông báo", MessageBoxButton.OK, MessageBoxImage.Information);
                }
            }


            else if (clickedButton == ButtonC)
            {
                MessageBox.Show("TONTONâcscascasc");
                ArrowCanvas.Children.Clear();
                isGreenSelectMode = true;
                is複製して編集 = false;
                // 🔄 Reset dữ liệu tạm để làm mới ô vuông
                if (rowNumberCounter != 0)
                {
                    buttonCSquareRows.Clear();
                    rowNumberCounter = 0;
                }
                buttonCSquareRows.Clear();
                buttonCSquareRowsWithOrder.Clear();
                rowNumberCounter = 0;
                DisplayData(); // gọi lại để cập nhật hiển thị không còn viền hồng
                StopBorderAnimation();
                ClearEfBorderHighlight();
                //Cập nhật giao diện
                UpdateRectangleCanvas();
            }
            else if (clickedButton == ButtonD)
            {
                // 1. Tạo ListBox
                ListBox viewListBox = new ListBox
                {
                    Width = 200,
                    Height = 200,
                    SelectionMode = SelectionMode.Extended
                };
                Canvas.SetLeft(viewListBox, (RectangleCanvas.Width - viewListBox.Width) / 2);
                Canvas.SetTop(viewListBox, 50);
                RectangleCanvas.Children.Add(viewListBox);

                // 2. Load danh sách View3D
                List<View3D> view3DList = new FilteredElementCollector(_doc)
                    .OfClass(typeof(View3D))
                    .Cast<View3D>()
                    .Where(v => !v.IsTemplate)
                    .OrderBy(v => ParseViewName(v.Name))
                    .ToList();

                viewListBox.ItemsSource = view3DList;
                viewListBox.DisplayMemberPath = "Name";

                // 3+. Nút Apply Comments (đặt phía trên 2 nút kia)
                Button ApplyCommentsButton = new Button
                {
                    Content = "Apply Comments",
                    Width = 130,
                    Height = 40,
                    Background = Brushes.White,
                    BorderBrush = Brushes.Gray,
                    BorderThickness = new Thickness(1),
                    ToolTip = "Ghi 番号 vào Comments cho các rebar theo từng nhóm"
                };


                // Đặt cao hơn 2 nút còn lại
                Canvas.SetLeft(ApplyCommentsButton, (RectangleCanvas.Width - ApplyCommentsButton.Width) / 2);
                Canvas.SetTop(ApplyCommentsButton, 225);

                // 3. Nút xử lý
                Button ThreeDButton = new Button
                {
                    Content = "ビュー複製",
                    Width = 100,
                    Height = 40,
                    Background = Brushes.White,
                    BorderBrush = Brushes.Gray,
                    BorderThickness = new Thickness(1)
                };

                Canvas.SetLeft(ThreeDButton, (RectangleCanvas.Width - ThreeDButton.Width) / 2);
                Canvas.SetTop(ThreeDButton, 275);

                // 4. Nút export PDF 
                Button PDFButton = new Button
                {
                    Content = "鉄筋色分け図をエクスポート",
                    Width = 150,
                    Height = 40,
                    Background = Brushes.White,
                    BorderBrush = Brushes.Gray,
                    BorderThickness = new Thickness(1)
                };

                Canvas.SetLeft(PDFButton, (RectangleCanvas.Width - PDFButton.Width) / 2);
                Canvas.SetTop(PDFButton, 350);


                // Thêm cả 3 nút vào Canvas
                RectangleCanvas.Children.Add(ApplyCommentsButton);
                RectangleCanvas.Children.Add(ThreeDButton);
                RectangleCanvas.Children.Add(PDFButton);

                // Sự kiện click cho Apply Comments
                ApplyCommentsButton.Click += (s2, ev2) =>
                {
                    if (rebarDataList == null || rebarDataList.Count == 0)
                    {
                        MessageBox.Show("Danh sách rebarDataList đang trống.");
                        return;
                    }

                    AppContext.ApplyCommentsHandler._doc = _doc;
                    AppContext.ApplyCommentsHandler.rebarDataList = rebarDataList;

                    AppContext.ApplyCommentsEvent.Raise();
                };

                ThreeDButton.Click += (s, ev) =>
                {
                    var selectedViewsFromUI = viewListBox.SelectedItems.Cast<View3D>().ToList();

                    if (selectedViewsFromUI.Count == 0)
                    {
                        MessageBox.Show("Vui lòng chọn ít nhất một View3D.");
                        return;
                    }

                    AppContext.ThreeDViewHandler._doc = _doc;
                    AppContext.ThreeDViewHandler.rebarDataList = rebarDataList;
                    AppContext.ThreeDViewHandler.selectedViews = selectedViewsFromUI;

                    AppContext.ThreeDViewEvent.Raise();
                };

                PDFButton.Click += (s, ev) =>
                {
                    // Lấy danh sách View được chọn từ ListBox
                    var selectedViewsFromUI = viewListBox.SelectedItems.Cast<View3D>().ToList();
                    if (selectedViewsFromUI.Count == 0)
                    {
                        MessageBox.Show("Vui lòng chọn ít nhất một View3D để xuất PDF.");
                        return;
                    }

                    AppContext.PDFHandler._doc = _doc;
                    AppContext.PDFHandler.selectedViews = selectedViewsFromUI;
                    AppContext.PDFHandler._currentKakoucho_Eifu = _currentKakoucho_Eifu;
                    AppContext.PDFHandler.rebarDataList = rebarDataList;

                    AppContext.PDFEvent.Raise();

                };

                buttonCSquareRows.Clear();
                ArrowCanvas.Children.Clear();
                isGreenSelectMode = false;
                DisplayData(); // gọi lại để cập nhật hiển thị không còn viền hồng
                StopBorderAnimation();
                ClearEfBorderHighlight();

            }
            else if (clickedButton == ButtonE)
            {
                // Reset giống ButtonA
                ArrowCanvas.Children.Clear();

                isGreenSelectMode = false;
                is複製して編集 = false;
                buttonCSquareRows.Clear();

                DisplayData();           // cập nhật hiển thị (xoá viền hồng)
                StopBorderAnimation();
                ClearEfBorderHighlight();

                currentMode = "E";       // trạng thái cho ButtonE (tuỳ bạn đặt tên)

                // Xoá nội dung khung chữ nhật trước khi vẽ
                RectangleCanvas.Children.Clear();

                // Kích thước & vị trí
                double btnW = 80;
                double btnH = 40;
                double topLabel = 30;
                double top1 = 50;                  // nút "1" nằm dưới label
                double statusHeight = 24;          // ước lượng chiều cao dòng trạng thái
                double topStatus = top1 + btnH + 8;
                double topRowButtons = topStatus + statusHeight + 10;  // hàng chứa [2] または [3]

                // Dùng ActualWidth nếu Width đang là Auto
                double canvasW = RectangleCanvas.ActualWidth > 0 ? RectangleCanvas.ActualWidth : RectangleCanvas.Width;
                if (canvasW <= 0) canvasW = 400; // fallback an toàn

                // ===== Label hướng dẫn (phía trên nút 1) =====
                var guide = new TextBlock
                {
                    Text = "BVBSデータ(.absファイル)を選択してください。",
                    FontSize = 11,
                    TextAlignment = TextAlignment.Center,
                    Foreground = Brushes.Black,
                    Width = canvasW
                };
                Canvas.SetLeft(guide, 0);
                Canvas.SetTop(guide, topLabel);
                RectangleCanvas.Children.Add(guide);

                // ===== Nút "1" (Load file) =====
                Button btn1 = new Button
                {
                    Content = "ABSを選択",
                    Width = btnW,
                    Height = btnH,
                    Background = Brushes.White,
                    BorderBrush = Brushes.Gray,
                    BorderThickness = new Thickness(1)
                };
                double leftCenterBtn = (canvasW - btnW) / 2.0;
                Canvas.SetLeft(btn1, leftCenterBtn);
                Canvas.SetTop(btn1, top1);
                RectangleCanvas.Children.Add(btn1);

                // ===== Dòng trạng thái dưới nút 1 (ẩn/để trống ban đầu) =====
                var statusText = new TextBlock
                {
                    Text = "",                       // sẽ gán sau khi load xong
                    Width = canvasW,
                    TextAlignment = TextAlignment.Center,
                    Foreground = Brushes.Green,
                    FontSize = 13,
                    Visibility = System.Windows.Visibility.Collapsed
                };
                Canvas.SetLeft(statusText, 0);
                Canvas.SetTop(statusText, topStatus);
                RectangleCanvas.Children.Add(statusText);

                // ===== Hàng ngang chứa: [Nút 2] [または] [Nút 3] =====
                var rowHost = new Grid { Width = canvasW, Height = btnH };
                Canvas.SetLeft(rowHost, 0);
                Canvas.SetTop(rowHost, topRowButtons);
                RectangleCanvas.Children.Add(rowHost);

                var rowPanel = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                };
                rowHost.Children.Add(rowPanel);

                // Nút "2" (Apply) — mặc định disable cho tới khi đã load file
                Button btn2 = new Button
                {
                    Content = "鉄筋",
                    Width = btnW,
                    Height = btnH,
                    Background = Brushes.White,
                    BorderBrush = Brushes.Gray,
                    BorderThickness = new Thickness(1),
                    IsEnabled = (loadedBvbsLines != null && loadedBvbsLines.Count > 0)
                };

                var orLabel = new TextBlock
                {
                    Text = "　または　",          // khoảng trắng fullwidth để giãn cách đẹp
                    VerticalAlignment = VerticalAlignment.Center,
                    FontWeight = FontWeights.Bold,
                    FontSize = 14
                };

                // Nút "3" (Replace) — mặc định disable cho tới khi đã load file
                Button btn3 = new Button
                {
                    Content = "鉄筋作成",
                    Width = btnW,
                    Height = btnH,
                    Background = Brushes.White,
                    BorderBrush = Brushes.Gray,
                    BorderThickness = new Thickness(1),
                    IsEnabled = (loadedBvbsLines != null && loadedBvbsLines.Count > 0)
                };

                rowPanel.Children.Add(btn2);
                rowPanel.Children.Add(orLabel);
                rowPanel.Children.Add(btn3);
                btn2.IsEnabled = false;
                btn3.IsEnabled = false;
                // ===== Handler nút 1: chỉ LOAD file vào loadedBvbsLines =====
                btn1.Click += (s, ev) =>
                {
                    var ofd = new Microsoft.Win32.OpenFileDialog
                    {
                        Title = "BVBSファイルを選択してください",
                        Filter = "ABS files (*.abs)|*.abs|All files (*.*)|*.*",
                        Multiselect = false
                    };

                    if (ofd.ShowDialog() != true) return;

                    try
                    {
                        var lines = System.IO.File.ReadAllLines(ofd.FileName, Encoding.UTF8)
                                                  .Where(l => !string.IsNullOrWhiteSpace(l))
                                                  .Select(l => l.Trim())
                                                  .ToList();

                        if (lines.Count == 0)
                        {
                            MessageBox.Show("ファイルに有効なBVBS行が見つかりません。", "情報", MessageBoxButton.OK, MessageBoxImage.Information);
                            return;
                        }

                        loadedBvbsLines = lines;          // ✅ chỉ lưu vào biến tạm
                        btn2.IsEnabled = true;            // ✅ bật nút "2"
                        btn3.IsEnabled = true;            // ✅ bật nút "3"

                        // ✅ Hiển thị trạng thái dưới nút 1
                        statusText.Text = $"BVBSファイルを読み込みました。";
                        // Fix for CS0176: Replace instance reference with type name for Visibility.Visible
                        statusText.Visibility = System.Windows.Visibility.Visible;

                        MessageBox.Show($"{lines.Count} 件のBVBSを読み込みました。",
                                        "完了", MessageBoxButton.OK, MessageBoxImage.Information);
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show($"読み込み中にエラーが発生しました: {ex.Message}",
                                        "エラー", MessageBoxButton.OK, MessageBoxImage.Error);
                    }
                };

                // ===== Handler nút 2: ÁP DỤNG thứ tự theo file & XOÁ các BVBS không có trong file (có Yes/No) =====
                btn2.Click += (s, ev) =>
                {
                    if (loadedBvbsLines == null || loadedBvbsLines.Count == 0)
                    {
                        MessageBox.Show("まず『1』でBVBSファイルを選択してください。", "注意",
                                        MessageBoxButton.OK, MessageBoxImage.Warning);
                        return;
                    }

                    var confirm = MessageBox.Show(
                        "BVBSファイルの順序を現在のデータに適用しますか？\r\n\n" +
                        "Yes：実行します。\r\nNo：キャンセルします。",
                        "確認",
                        MessageBoxButton.YesNo,
                        MessageBoxImage.Question,
                        MessageBoxResult.No);

                    if (confirm != MessageBoxResult.Yes) return;

                    try
                    {
                        // 1) Map core → existing item (giữ item gốc)
                        var coreToItem = new Dictionary<string, RebarData>();
                        foreach (var it in rebarDataList)
                        {
                            var core = MakeBvbsCoreKey(it.BvbsString);
                            if (!coreToItem.ContainsKey(core))
                                coreToItem[core] = it;
                        }

                        // 2) Duyệt file theo THỨ TỰ DÒNG → tạo danh sách mới theo thứ tự file
                        var newList = new ObservableCollection<RebarData>();
                        var matchedCores = new HashSet<string>();
                        int added = 0;

                        foreach (var line in loadedBvbsLines)
                        {
                            if (string.IsNullOrWhiteSpace(line)) continue;

                            string coreFromFile = MakeBvbsCoreKey(line);
                            int pFromFile = ExtractP(line) ?? (newList.Count + 1); // có @p thì dùng, thiếu thì lấy tuần tự

                            if (coreToItem.TryGetValue(coreFromFile, out var original))
                            {
                                // deep copy item hiện có để KHÔNG đánh mất @i,… của item gốc
                                var copy = JsonSerializer.Deserialize<RebarData>(
                                               JsonSerializer.Serialize(original));

                                // cập nhật 番号 & @p + checksum; GIỮ nguyên các tag còn lại
                                copy.番号 = $"No.{pFromFile}";
                                FixBvbsOrderAndChecksum(copy, pFromFile);

                                newList.Add(copy);
                                matchedCores.Add(coreFromFile);
                                added++;
                            }
                            // Nếu file có dòng không khớp core → bỏ qua (không sinh mới)
                        }

                        // 3) Báo những item bị xóa (không còn trong file)
                        int removed = rebarDataList.Count(it => !matchedCores.Contains(MakeBvbsCoreKey(it.BvbsString)));

                        // 4) Ghi đè danh sách chính theo thứ tự file
                        rebarDataList.Clear();
                        foreach (var it in newList) rebarDataList.Add(it);

                        // 5) Refresh UI
                        currentPage = 1;
                        currentEfPage = 1;
                        buttonCSquareRows.Clear();
                        buttonCSquareRowsWithOrder.Clear();
                        ArrowCanvas.Children.Clear();
                        btn2.IsEnabled = false;
                        btn3.IsEnabled = false;
                        DisplayData();
                        DisplayEfColumn();
                        StopBorderAnimation();
                        ClearEfBorderHighlight();
                        if (removed != 0)
                        {
                            MessageBox.Show(
                                $"{removed}件を削除しました。",
                                "削除完了", MessageBoxButton.OK, MessageBoxImage.Information);
                        }
                        else
                        {
                            MessageBox.Show(
                                $"削除された件はありません",
                                "削除完了", MessageBoxButton.OK, MessageBoxImage.Information);
                        }


                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show($"適用中にエラーが発生しました: {ex.Message}",
                                        "エラー", MessageBoxButton.OK, MessageBoxImage.Error);
                    }
                };

                // ===== Handler nút 3: 置き換え — thay thế toàn bộ danh sách bằng NỘI DUNG FILE =====
                btn3.Click += (s, ev) =>
                {
                    if (loadedBvbsLines == null || loadedBvbsLines.Count == 0)
                    {
                        MessageBox.Show("まず '1' ボタンでBVBSファイルを読み込んでください。", "注意",
                                        MessageBoxButton.OK, MessageBoxImage.Warning);

                        return;
                    }

                    var confirm = MessageBox.Show(
                        "現在の加工帳・エフを削除して、読み込んだBVBSファイルの内容で作り直しますか？",
                        "確認", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No);
                    if (confirm != MessageBoxResult.Yes) return;

                    // 1) Xoá sạch hiện trạng
                    rebarDataList.Clear();
                    buttonCSquareRows.Clear();
                    buttonCSquareRowsWithOrder.Clear();

                    // 2) Gọi method mới — dựng lại theo pipeline Load
                    BuildFromBVBSLines(loadedBvbsLines, replace: false);

                    MessageBox.Show("ファイル内容で加工帳とエフを作り直しました。", "完了",
                                    MessageBoxButton.OK, MessageBoxImage.Information);
                    btn2.IsEnabled = false;
                    btn3.IsEnabled = false;
                };
            }

            lastClickedButton = clickedButton;
        }
        // 2025 08/ 21

        // Xây lại rebarDataList từ các dòng BVBS .abs, dùng chung pipeline như LoadData()
        public void BuildFromBVBSLines(List<string> lines, bool replace)
        {
            if (lines == null || lines.Count == 0) return;

            if (replace)
            {
                rebarDataList.Clear();
            }

            var ManualInputType = this.manualinput;

            for (int i = 0; i < lines.Count; i++)
            {
                var bvbsString = lines[i]?.Trim();
                if (string.IsNullOrWhiteSpace(bvbsString)) continue;

                // --- Lấy l&w ---
                string lAndW = StringUtils.ExtractValue(bvbsString, "@G", "@w0");
                var levelVals = new List<double>();
                var bendVals = new List<double>();
                foreach (var part in (lAndW ?? "").Split('@').Where(s => !string.IsNullOrEmpty(s)))
                {
                    if (part.StartsWith("l") && double.TryParse(part.Substring(1), out double L)) levelVals.Add(L);
                    else if (part.StartsWith("w") && double.TryParse(part.Substring(1), out double W)) bendVals.Add(W);
                }

                // --- d, n, s ---
                double diameter = 16;
                double pin = 0;
                int quantity = 1;

                var diameterStr = StringUtils.ExtractValue(bvbsString, "@d", "@g");
                if (double.TryParse(diameterStr, out var parsedD)) diameter = parsedD;

                var pinStr = StringUtils.ExtractValue(bvbsString, "@s", "@v");
                if (double.TryParse(pinStr, out var parsedS)) pin = parsedS;

                var quantityStr = StringUtils.ExtractValue(bvbsString, "@n", "@e");
                if (int.TryParse(quantityStr, out var parsedN)) quantity = parsedN;

                // --- manualExtractor ---
                var (pointsStrList, totalRebarLength) = RevitUtils.manualExtractor(levelVals, bendVals, diameter, pin, ManualInputType);
                string pointsStr = pointsStrList.FirstOrDefault() ?? "";

                // --- L/W mới ---
                var newLAndWParts = new List<string>();
                for (int j = 0; j < levelVals.Count; j++)
                {
                    newLAndWParts.Add($"l{(int)Math.Round(levelVals[j])}");
                    if (j < bendVals.Count) newLAndWParts.Add($"w{(int)bendVals[j]}");
                }
                string newLAndW = string.Join("@", newLAndWParts);

                string material = RevitUtils.GetMaterial(diameter);
                double weight = RevitUtils.CalculateWeight(quantity, totalRebarLength, diameter);

                string typeName = ExtractIText(bvbsString) ?? "";
                // !!! ĐỔI TÊN p → pos !!!
                int pos = ExtractP(bvbsString) ?? (i + 1);

                // ✅ Dùng i{typeName} thay vì i (trống)
                string group = $"BF2D@Hj@r@i{typeName}@p{pos}@l{(int)totalRebarLength}@n{quantity}@e{weight:F2}";
                string tail = $"@d{(int)diameter}@g{material}@s{(pin == 0 ? "" : pin.ToString())}@v@a@G{newLAndW}@w0@C";
                string check = group + tail;
                int ip = RevitUtils.CalculateIP(check);
                string newBvbsString = check + $"{ip}@";

                // --- điểm & label (ĐỔI tên lambda param p → pt/ln/ang) ---
                var pts = PointProcessor.TransformedPointsWithMargin(pointsStr);
                var shiftedPoints = pts.Select(pt => new Point2D(45 + pt.X, 22.5 + pt.Y)).ToList();

                var (insideLines, outsideLines) = RebarProcessor.ExtractLinesFromPoints(pts);
                var (listText, listL, listW) = RebarProcessor.ProcessText(insideLines, outsideLines, newLAndW);
                var (newAngleArcs, listAngle, newListW) = AngleProcessor.ExtractAngleLines(insideLines, outsideLines, listW);

                var shiftedText = listText.Select(ln => new Point2D(45 + ln.X, 22.5 + ln.Y)).ToList();
                var shiftedAngle = listAngle.Select(ang => new Point2D(45 + ang.X, 22.5 + ang.Y)).ToList();

                var shiftedArcs = new List<PointCollection>();
                foreach (var arc in newAngleArcs)
                    shiftedArcs.Add(new PointCollection(arc.Select(pt => new System.Windows.Point(45 + pt.X, 22.5 + pt.Y))));

                var shiftedTextPoints = new List<shiftedTextPoint>();
                for (int idx = 0; idx < listL.Count; idx++)
                    shiftedTextPoints.Add(new shiftedTextPoint { X = shiftedText[idx].X, Y = shiftedText[idx].Y, Text = listL[idx].ToString() });

                var shiftedAnglePoints = new List<shiftedAnglePoint>();
                for (int wIdx = 0; wIdx < newListW.Count; wIdx++)
                    shiftedAnglePoints.Add(new shiftedAnglePoint
                    {
                        X = shiftedAngle[wIdx].X,
                        Y = shiftedAngle[wIdx].Y,
                        w = newListW[wIdx].ToString(),
                        Text = (180 - Math.Abs(newListW[wIdx])).ToString(),
                        X_ = "0",
                        Y_ = "0"
                    });

                var item = new RebarData(newBvbsString,
                                         shiftedPoints,
                                         shiftedTextPoints,
                                         shiftedArcs,
                                         shiftedAnglePoints,
                                         newBvbsString,
                                         rebardatapoint: "",
                                         typeName: typeName,   // ✅ gán TypeName vào model
                                         rebarids: new List<Autodesk.Revit.DB.ElementId>());

                item.番号 = $"No.{pos}";
                rebarDataList.Add(item);
            }

            currentPage = 1;
            currentEfPage = 1;
            DisplayData();
            DisplayEfColumn();
            ClearEfBorderHighlight();
        }
        // Lấy text ngay sau @i cho tới trước ký tự @ tiếp theo
        private string ExtractIText(string bvbs)
        {
            if (string.IsNullOrWhiteSpace(bvbs)) return "";
            var m = Regex.Match(bvbs, @"@i([^@]*)", RegexOptions.IgnoreCase);
            return m.Success ? m.Groups[1].Value : "";
        }
        // Xóa 1 hàng và cập nhật UI; renumber = true thì đánh số lại No.1..N + fix BVBS
        private void RemoveRowAndUpdateUI(int globalIndex, bool renumber)
        {
            if (globalIndex < 0 || globalIndex >= rebarDataList.Count) return;

            // 1) Xóa phần tử
            rebarDataList.RemoveAt(globalIndex);

            // 2) Nếu renumber → cập nhật 番号 & BVBS @p + checksum
            if (renumber)
            {
                for (int i = 0; i < rebarDataList.Count; i++)
                {
                    rebarDataList[i].番号 = $"No.{i + 1}";
                    // Nếu bạn muốn @p và checksum luôn đồng bộ với 番号 mới:
                    FixBvbsOrderAndChecksum(rebarDataList[i], i + 1);
                }
            }

            // 3) Reset selection borders (加工帳 & エフ)
            if (selectedRowBorder != null)
            {
                selectedRowBorder.BorderBrush = Brushes.Transparent;
                selectedRowBorder.BorderThickness = new Thickness(0);
                selectedRowBorder.ClearValue(Border.BorderBrushProperty);
                selectedRowBorder = null;
            }
            if (selectedEfBorder != null)
            {
                selectedEfBorder.BorderBrush = Brushes.Black;
                selectedEfBorder.BorderThickness = new Thickness(1);
                selectedEfBorder = null;
            }
            selectedRowIndex = -1;

            // 4) Điều chỉnh trang nếu cần (tránh vượt trang sau khi xóa cuối trang)
            int totalPages = (int)Math.Ceiling(Math.Max(1, rebarDataList.Count) / (double)itemsPerPage);
            if (currentPage > totalPages) currentPage = Math.Max(1, totalPages);

            int totalEfPages = (int)Math.Ceiling(Math.Max(1, rebarDataList.Count) / (double)efItemsPerPage);
            if (currentEfPage > totalEfPages) currentEfPage = Math.Max(1, totalEfPages);

            // 5) Làm mới UI
            dataTableGrid.Children.Clear();
            dataTableGrid.RowDefinitions.Clear();
            DisplayData();           // vẽ lại bảng 加工帳 & tự gọi DisplayEfColumn() ở cuối DisplayData()
            HighlightRowsBasedOnButtonC();
            RectangleCanvas.Children.Clear();
        }
        // Tạo "core" để so sánh: loại bỏ @p\d+ và C\d+ (checksum) khỏi BVBS
        private static string MakeBvbsCoreKey(string s)
        {
            if (string.IsNullOrWhiteSpace(s)) return "";
            string t = s.Trim();

            // Bỏ @p (番号)
            t = Regex.Replace(t, @"@p\d+", "", RegexOptions.IgnoreCase);

            // Bỏ @C (checksum)
            t = Regex.Replace(t, @"@C\d+", "", RegexOptions.IgnoreCase);

            // Bỏ @n (数量)
            t = Regex.Replace(t, @"@n\d+", "", RegexOptions.IgnoreCase);

            // Bỏ @e (重量, có thể có số thập phân)
            t = Regex.Replace(t, @"@e[0-9.]+", "", RegexOptions.IgnoreCase);

            // Dọn các dấu @@ dư
            t = Regex.Replace(t, @"@{2,}", "@");

            // Bỏ @ đầu/cuối nếu có
            return t.Trim('@');
        }
        // Lấy giá trị p từ chuỗi BVBS (@p8 → 8)
        private int? ExtractP(string bvbs)
        {
            if (string.IsNullOrWhiteSpace(bvbs)) return null;
            var m = System.Text.RegularExpressions.Regex.Match(bvbs, @"@p(\d+)", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            if (m.Success && int.TryParse(m.Groups[1].Value, out int p)) return p;
            return null;
        }
        // Clone RebarData bằng (de)serialize như bạn đã dùng
        private RebarData DeepClone(RebarData src)
        {
            return JsonSerializer.Deserialize<RebarData>(
                JsonSerializer.Serialize(src)
            );
        }
        // Parse tối thiểu các tag chính: @d, @l, @n, @g, ...
        private void ParseBvbsIntoProperties(RebarData item)
        {
            if (item == null || string.IsNullOrWhiteSpace(item.BvbsString)) return;
            var s = item.BvbsString;

            // @d10  →  直径 = "D10"
            var md = System.Text.RegularExpressions.Regex.Match(s, @"@d(\d+)", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            item.直径 = md.Success ? $"D{md.Groups[1].Value}" : "";

            // @l2420 → 切寸 = "2420"
            var ml = System.Text.RegularExpressions.Regex.Match(s, @"@l(\d+)", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            item.切寸 = ml.Success ? ml.Groups[1].Value : "";

            // @n13 → 数量 = "13"
            var mn = System.Text.RegularExpressions.Regex.Match(s, @"@n(\d+)", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            item.数量 = mn.Success ? mn.Groups[1].Value : "1";

            // @gSD295 → 鋼種 = "SD295"
            var mg = System.Text.RegularExpressions.Regex.Match(s, @"@g([A-Za-z0-9]+)", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            item.鋼種 = mg.Success ? mg.Groups[1].Value : "";

            // (tuỳ bạn có dùng 定尺, ピン, 重量 không — set rỗng để không null)
            if (string.IsNullOrEmpty(item.定尺)) item.定尺 = "";
            if (string.IsNullOrEmpty(item.ピン)) item.ピン = "";
            if (string.IsNullOrEmpty(item.重量)) item.重量 = "";

            // Đồng bộ các field mà EF có thể đang dùng (nếu bạn có các property song song)
            item.Diameter = item.直径;   // ví dụ EF label dùng .Diameter
            item.Quantity = item.数量;
            item.SteelType = item.鋼種;
            item.TypeName = ExtractIText(item.BvbsString);
            // Nếu EF/加工図 cần thêm thông tin hình dạng, bạn có parser riêng cho shape → gọi ở đây.
            // ParseShapeIntoGraphics(item); // nếu có
        }
        private void Button_ABS(object sender, RoutedEventArgs e)
        {
            try
            {
                // Hộp thoại chọn nơi lưu file
                var saveFileDialog = new Microsoft.Win32.SaveFileDialog
                {
                    Title = "保存先を選択してください",
                    Filter = "ABS files (*.abs)|*.abs",
                    FileName = "BVBS_Export.abs"
                };

                if (saveFileDialog.ShowDialog() == true)
                {
                    // Gom toàn bộ chuỗi BVBS từ list
                    var sb = new StringBuilder();
                    foreach (var item in rebarDataList)
                    {
                        if (!string.IsNullOrEmpty(item.BvbsString))
                        {
                            sb.AppendLine(item.BvbsString);
                        }
                    }

                    // Ghi ra file .abs
                    File.WriteAllText(saveFileDialog.FileName, sb.ToString(), Encoding.UTF8);

                    MessageBox.Show("BVBSファイル(.abs)を書き出しました！", "完了", MessageBoxButton.OK, MessageBoxImage.Information);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"エクスポート中にエラーが発生しました: {ex.Message}", "エラー", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
        //Thong
        // hàm 並び替え
        // viền hồng khi click mũi tên 
        private void HighlightRowsBasedOnButtonC()
        {
            // Xóa highlight cũ trên trang hiện tại trước khi vẽ lại (tuỳ chọn)
            // (Không bắt buộc nếu DisplayData() luôn tạo Border mới)
            // foreach (var b in dataTableGrid.Children.OfType<Border>()) { ... }

            foreach (var noText in buttonCSquareRows)
            {
                if (!isGreenSelectMode) continue;
                if (string.IsNullOrWhiteSpace(noText)) continue;

                // 1) Tìm index thực tế của phần tử theo 番号 trong rebarDataList
                int globalIndex = rebarDataList.ToList().FindIndex(d => d.番号 == noText);
                if (globalIndex < 0) continue; // không thấy thì bỏ qua

                // 2) --- 加工帳 ---
                // Hàng hiển thị là 1-based (vì hàng 0 là header), nên cộng +1
                int rowIndexInCurrentPage = (globalIndex - ((currentPage - 1) * itemsPerPage)) + 1;
                if (rowIndexInCurrentPage >= 1 && rowIndexInCurrentPage <= itemsPerPage)
                {
                    var rowBorder = dataTableGrid.Children
                        .OfType<Border>()
                        .FirstOrDefault(b => Grid.GetRow(b) == rowIndexInCurrentPage && Grid.GetColumnSpan(b) == 9);

                    if (rowBorder != null)
                    {
                        rowBorder.BorderBrush = Brushes.RoyalBlue;
                        rowBorder.BorderThickness = new Thickness(4);
                    }
                }

                // 3) --- エフ ---
                int efPage = (globalIndex / efItemsPerPage) + 1;     // 0-based → page 1-based
                if (efPage == currentEfPage)
                {
                    int indexInCurrentEfPage = globalIndex % efItemsPerPage; // 0-based trong trang
                    var efBorder = efGrid.Children
                        .OfType<Border>()
                        .FirstOrDefault(b => Grid.GetRow(b) == indexInCurrentEfPage);

                    if (efBorder != null)
                    {
                        efBorder.BorderBrush = Brushes.RoyalBlue;
                        efBorder.BorderThickness = new Thickness(4);
                        selectedEfBorder = efBorder;
                    }
                }
            }
        }
        // Phương thức cập nhật giao diện RectangleCanvas
        private void UpdateRectangleCanvas()
        {
            // Xóa nội dung cũ trên RectangleCanvas
            RectangleCanvas.Children.Clear();

            // Tạo TextBlock
            TextBlock textBlock = new TextBlock
            {
                Text = "または",
                FontSize = 15,
                Foreground = Brushes.Black,
                FontWeight = FontWeights.Bold
            };
            Canvas.SetLeft(textBlock, 103);
            Canvas.SetTop(textBlock, 210);
            RectangleCanvas.Children.Add(textBlock);

            // Tạo 2 button
            string[] buttonNames = { "複製して編集", "複製なしで編集" };
            double[] buttonLeftPositions = { 80, 80 };
            double[] buttonTopPositions = { 160, 250 };

            for (int i = 0; i < buttonNames.Length; i++)
            {
                Button newButton = new Button
                {
                    Content = buttonNames[i],
                    Width = 95,
                    Height = 35,
                    Background = Brushes.White,
                    BorderBrush = Brushes.Gray,
                    BorderThickness = new Thickness(1)
                };

                Canvas.SetLeft(newButton, buttonLeftPositions[i]);
                Canvas.SetTop(newButton, buttonTopPositions[i]);

                newButton.Click += (s, ev) =>
                {

                    switch (newButton.Content.ToString())
                    {
                        case "複製して編集":
                            try
                            {

                                // Lấy danh sách tên hiện có để kiểm tra trùng lặp
                                var existingNames = currentProjectData.Bvbs1.ListKakoucho_Eifu.Select(k => k.Kakoucho_EifuName).ToList();
                                string currentName = _currentKakoucho_Eifu?.Kakoucho_EifuName ?? ""; // Lấy tên hiện tại nếu có

                                // Hiển thị hộp thoại để nhập tên mới
                                var inputDialog = new InputNameDialog(existingNames, currentName);

                                //if(DialogResult == false)
                                //{
                                //    ButtonC.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                                //}
                                if (inputDialog.ShowDialog() == true)
                                {
                                    var newName = inputDialog.InputName; // Lấy tên mới mà người dùng vừa nhập.

                                    // Tạo Kakoucho_Eifu mới
                                    var newKakoucho_Eifu = new Kakoucho_Eifu(_doc, manualinput, revitfilter)
                                    {
                                        Id = Guid.NewGuid().ToString(),
                                        Kakoucho_EifuName = newName,
                                        CreatedBy = _doc.Application.Username,
                                        UpdatedAt = DateTime.Now,
                                        LastUpdatedBy = _doc.Application.Username,
                                        StorageRebarDataList = new ObservableCollection<RebarData>(rebarDataList.Select(data => new RebarData
                                        {
                                            番号 = data.番号,
                                            直径 = data.直径,
                                            切寸 = data.切寸,
                                            数量 = data.数量,
                                            定尺 = data.定尺,
                                            鋼種 = data.鋼種,
                                            ピン = data.ピン,
                                            重量 = data.重量,
                                            PolylinePoints = new PointCollection(data.PolylinePoints),
                                            ShiftedTextPoints = data.ShiftedTextPoints?.ToList(),
                                            ShiftedArcs = data.ShiftedArcs?.Select(arc => new PointCollection(arc)).ToList(),
                                            ShiftedAnglePoints = data.ShiftedAnglePoints?.ToList(),
                                            BvbsString = data.BvbsString,
                                            RebarDataPoint = data.RebarDataPoint,
                                            TypeName = data.TypeName,
                                            Diameter = data.Diameter,
                                            SteelType = data.SteelType,
                                            Quantity = data.Quantity,
                                            BendCount = data.BendCount,
                                            Pin = data.Pin,
                                            Level = data.Level,
                                            LevelValues = data.LevelValues?.ToList(),
                                            BendValues = data.BendValues?.ToList(),
                                            X_Values = data.X_Values?.ToList(),
                                            Y_Values = data.Y_Values?.ToList(),
                                            // 👇 QUAN TRỌNG: copy RebarIds 2025/08/19 Quoc
                                            RebarIds = data.RebarIds.ToList()

                                        })), // Sao chép sâu danh sách
                                        KakouMetadata = new KakouMetadata
                                        {
                                            ProjectName = kakoumetadata.ProjectName,
                                            Location = kakoumetadata.Location,
                                            Company = kakoumetadata.Company,
                                            RebarManufacturer = kakoumetadata.RebarManufacturer,
                                            RebarMemo = kakoumetadata.RebarMemo,
                                            CreationDate = kakoumetadata.CreationDate,
                                            TransportDate = kakoumetadata.TransportDate
                                        }, // Sao chép metadata
                                        UsedInputType = manualinput,
                                        UsedFilter = revitfilter
                                    };

                                    // Đảm bảo ListKakoucho_Eifu được khởi tạo
                                    if (currentProjectData.Bvbs1.ListKakoucho_Eifu == null)
                                    {
                                        currentProjectData.Bvbs1.ListKakoucho_Eifu = new List<Kakoucho_Eifu>();
                                    }

                                    // Thêm Kakoucho_Eifu mới vào danh sách
                                    currentProjectData.Bvbs1.ListKakoucho_Eifu.Add(newKakoucho_Eifu);

                                    // Cập nhật _currentKakoucho_Eifu và _trackedKakoucho
                                    _currentKakoucho_Eifu = newKakoucho_Eifu;
                                    _trackedKakoucho.UpdateCurrent(newKakoucho_Eifu);
                                    // Gán lại dữ liệu theo bản sao mới
                                    rebarDataList = newKakoucho_Eifu.StorageRebarDataList;
                                    kakoumetadata = newKakoucho_Eifu.KakouMetadata;
                                    manualinput = newKakoucho_Eifu.UsedInputType;
                                    revitfilter = newKakoucho_Eifu.UsedFilter;

                                    // Gán dữ liệu cho handler và lưu
                                    AppContext.SaveHandler.Document = _doc;
                                    AppContext.SaveHandler.ProjectData = currentProjectData;
                                    AppContext.SaveEvent.Raise();

                                    // Cập nhật bản gốc để theo dõi thay đổi
                                    _trackedKakoucho.SaveOriginal();

                                    // Đánh dấu đã lưu
                                    _hasEverSaved = true;
                                    source = SaveSource.FromOpen; // tránh bị bắt đặt tên lại khi ấn 保存
                                    // Cập nhật UI
                                    UpdateSaveUI();
                                    OnSavedCallback?.Invoke();

                                    // Hiển thị thông báo thành công
                                    MessageBox.Show($"新しい加工帳・絵符 '{newName}' が保存されました！", "お知らせ", MessageBoxButton.OK, MessageBoxImage.Information);
                                    // Tạo giao diện chỉnh sửa
                                    CreateEditInterface(() =>
                                    {
                                        MessageBox.Show("Xác nhận sao chép và chỉnh sửa!", "Thông báo", MessageBoxButton.OK, MessageBoxImage.Information);
                                        // Thêm logic cho sao chép nếu cần
                                    });
                                    //Đặt cờ : is複製して編集 = true;
                                    //Kiểm tra tên: Nhập tên mới, tránh trùng
                                    //Tạo bản sao: Tạo ID, copy dữ liệu và metadata
                                    //Lưu bản sao: Gán vào danh sách dự án
                                    //Gán dữ liệu: Cập nhật lại các biến dùng cho bản mới
                                    //Lưu tự động: Dùng SaveHandler để lưu
                                    //Thông báo: Hiện thông báo và mở giao diện chỉnh sửa
                                }
                                else
                                {
                                    // Khi nhấn "キャンセル", kích hoạt ButtonC
                                    ButtonC?.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                                }
                            }
                            catch (Exception ex)
                            {
                                MessageBox.Show($"エラーが発生しました: {ex.Message}", "エラー", MessageBoxButton.OK, MessageBoxImage.Error);
                            }


                            break;

                        case "複製なしで編集":
                            is複製して編集 = true;

                            CreateEditInterface(() =>
                            {
                                MessageBox.Show("Xác nhận chỉnh sửa không sao chép!", "Thông báo", MessageBoxButton.OK, MessageBoxImage.Information);
                            });
                            break;
                    }
                };

                RectangleCanvas.Children.Add(newButton);
            }
        }
        // Hàm tạo giao diện chỉnh sửa
        private void CreateEditInterface(Action onOkClick)
        {
            // Xóa nội dung cũ
            RectangleCanvas.Children.Clear();

            // Tạo khung chữ nhật
            Rectangle rectangle = new Rectangle
            {
                Width = 240,
                Height = 395,
                Stroke = Brushes.Black,
                StrokeThickness = 3,
                Fill = Brushes.Transparent
            };
            Canvas.SetLeft(rectangle, 8);
            Canvas.SetTop(rectangle, 10);
            RectangleCanvas.Children.Add(rectangle);

            // Tạo ListBox để hiển thị các hàng có thể chọn
            ListBox rowListBox = new ListBox
            {
                Width = 230,
                Height = 375,
                Margin = new Thickness(0, 0, 0, 0),
                BorderThickness = new Thickness(0),
                Background = Brushes.White,
                //VerticalAlignment = VerticalAlignment.Top
            };
            Style selectedItemStyle = new Style(typeof(ListBoxItem));

            // Nền mặc định
            selectedItemStyle.Setters.Add(new Setter(ListBoxItem.BackgroundProperty, Brushes.LightGoldenrodYellow));
            rowListBox.ItemContainerStyle = selectedItemStyle;

            // Định nghĩa ItemTemplate để hiển thị hai cột
            DataTemplate itemTemplate = new DataTemplate();
            FrameworkElementFactory borderFactory = new FrameworkElementFactory(typeof(Border));
            borderFactory.SetValue(Border.BorderBrushProperty, Brushes.Gray); // ← đổi màu viền ở đây
            borderFactory.SetValue(Border.BorderThicknessProperty, new Thickness(1));
            borderFactory.SetValue(Border.CornerRadiusProperty, new CornerRadius(0.1));
            //borderFactory.SetValue(Border.MarginProperty, new Thickness(0)); // để viền không dính sát nhau
            //MessageBox.Show($"Tổng hàng đã chọn: {buttonCSquareRowsWithOrder.Count}");
            FrameworkElementFactory gridFactory = new FrameworkElementFactory(typeof(Grid));
            if (buttonCSquareRowsWithOrder.Count > 13)
            {
                gridFactory.SetValue(Grid.WidthProperty, 198.0);
            }
            else
            {
                gridFactory.SetValue(Grid.WidthProperty, 215.0);
            }

            // Cột 1
            FrameworkElementFactory col1 = new FrameworkElementFactory(typeof(ColumnDefinition));
            col1.SetValue(ColumnDefinition.WidthProperty, new GridLength(1, GridUnitType.Star));
            // Cột 2
            FrameworkElementFactory col2 = new FrameworkElementFactory(typeof(ColumnDefinition));
            col2.SetValue(ColumnDefinition.WidthProperty, new GridLength(1, GridUnitType.Star));
            gridFactory.AppendChild(col1);
            gridFactory.AppendChild(col2);

            // Text gốc
            FrameworkElementFactory originalText = new FrameworkElementFactory(typeof(TextBlock));
            originalText.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding("Item1"));
            originalText.SetValue(TextBlock.FontSizeProperty, 10.2);
            originalText.SetValue(TextBlock.ForegroundProperty, Brushes.Black);
            originalText.SetValue(TextBlock.PaddingProperty, new Thickness(5, 3, 5, 3));
            originalText.SetValue(Grid.ColumnProperty, 0);
            gridFactory.AppendChild(originalText);

            // Text No.X
            FrameworkElementFactory orderText = new FrameworkElementFactory(typeof(TextBlock));
            orderText.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding("Item2"));
            orderText.SetValue(TextBlock.FontSizeProperty, 10.2);
            orderText.SetValue(TextBlock.ForegroundProperty, Brushes.Black);
            orderText.SetValue(TextBlock.PaddingProperty, new Thickness(5, 3, 5, 3));
            orderText.SetValue(TextBlock.HorizontalAlignmentProperty, System.Windows.HorizontalAlignment.Right);
            orderText.SetValue(Grid.ColumnProperty, 1);
            gridFactory.AppendChild(orderText);

            // Thêm Grid vào Border
            borderFactory.AppendChild(gridFactory);
            itemTemplate.VisualTree = borderFactory;
            rowListBox.ItemTemplate = itemTemplate;


            // Thêm các mục từ buttonCSquareRowsWithOrder vào ListBox
            rowListBox.ItemsSource = buttonCSquareRowsWithOrder.Select(x => new Tuple<string, string>(x.originalRow, $"No.{x.order}")).ToList();

            // Tạo ScrollViewer bọc ListBox
            ScrollViewer scrollViewer = new ScrollViewer
            {
                Content = rowListBox,
                Width = 230,
                Height = 375,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Margin = new Thickness(5, -13, 0, 0)
            };
            Canvas.SetLeft(scrollViewer, 8);
            Canvas.SetTop(scrollViewer, 40);
            RectangleCanvas.Children.Add(scrollViewer);

            // Tạo nút mũi tên lên
            upArrowButton = new Button
            {
                Content = "⇧",
                Width = 20,
                Height = 20,
                FontSize = 12,
                Visibility = System.Windows.Visibility.Collapsed,
                Background = Brushes.LightGray,
                BorderBrush = Brushes.Black,
                BorderThickness = new Thickness(1)
            };

            // 👉 Gán `Margin` theo điều kiện
            if (buttonCSquareRowsWithOrder.Count > 13)
            {
                upArrowButton.Margin = new Thickness(-10, -15, 0, 0);
            }
            else
            {
                upArrowButton.Margin = new Thickness(0, -15, 0, 0); // hoặc margin khác nếu cần
            }


            // Tạo nút mũi tên xuống
            downArrowButton = new Button
            {
                Content = "⇩",
                Width = 20,
                Height = 20,
                FontSize = 12,
                Visibility = System.Windows.Visibility.Collapsed,
                Background = Brushes.LightGray,
                BorderBrush = Brushes.Black,
                BorderThickness = new Thickness(1),
            };
            if (buttonCSquareRowsWithOrder.Count > 13)
            {
                downArrowButton.Margin = new Thickness(-10, -25, 0, 0);
            }
            else
            {
                downArrowButton.Margin = new Thickness(0, -25, 0, 0); // hoặc margin khác nếu cần
            }

            RectangleCanvas.ClipToBounds = true;
            // để mũi tên nổi trên list
            Panel.SetZIndex(upArrowButton, 1000);
            Panel.SetZIndex(downArrowButton, 1000);
            // Thêm nút vào Canvas
            RectangleCanvas.Children.Add(upArrowButton);
            RectangleCanvas.Children.Add(downArrowButton);

            // Hàm cập nhật vị trí mũi tên
            void UpdateArrowPositions()
            {
                if (rowListBox.SelectedIndex < 0) return;

                var selectedContainer = (ListBoxItem)rowListBox.ItemContainerGenerator
                                           .ContainerFromIndex(rowListBox.SelectedIndex);
                if (selectedContainer == null) return;

                // vị trí item so với ScrollViewer
                var toSV = selectedContainer.TransformToAncestor(scrollViewer);
                var posInSV = toSV.Transform(new Point(0, 0));

                double rowHeight = selectedContainer.ActualHeight;

                // vùng hiển thị list trong RectangleCanvas
                // (khớp với SetTop/SetLeft của scrollViewer ở trên)
                const double listLeft = 110;
                const double listTop = 43;           // bạn đang đặt Canvas.SetTop(scrollViewer, 40);
                double listHeight = scrollViewer.ActualHeight;

                // X nằm "bên trong" khung (không chọc ra ngoài)
                double arrowX = listLeft + 6;          // 6px lệch vào bên trong khung chữ nhật

                // Tính Y mong muốn theo vị trí item
                // cộng thêm nửa chiều cao để canh giữa mũi tên quanh item
                double desiredCenterY = listTop + (posInSV.Y - scrollViewer.VerticalOffset) + rowHeight / 2.0;

                // kẹp Y trong vùng [listTop .. listTop + listHeight]
                double minY = listTop + 2;
                double maxY = listTop + listHeight - upArrowButton.Height - 2;

                // vị trí mũi tên lên (trên tâm 25px)
                double upY = Math.Max(minY, Math.Min(maxY, desiredCenterY - 25));
                // mũi tên xuống (dưới tâm 5px), cũng phải kẹp
                double downY = Math.Max(minY, Math.Min(maxY, desiredCenterY + 5));

                Canvas.SetLeft(upArrowButton, arrowX);
                Canvas.SetTop(upArrowButton, upY);

                Canvas.SetLeft(downArrowButton, arrowX);
                Canvas.SetTop(downArrowButton, downY);

                // Ẩn mũi tên nếu item hoàn toàn nằm ngoài viewport → tránh cảm giác “đuổi theo ra ngoài”
                bool itemVisible =
                    posInSV.Y + rowHeight >= scrollViewer.VerticalOffset &&
                    posInSV.Y <= scrollViewer.VerticalOffset + listHeight;

                upArrowButton.Visibility = itemVisible && rowListBox.SelectedIndex > 0
                                             ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;
                downArrowButton.Visibility = itemVisible && rowListBox.SelectedIndex < rowListBox.Items.Count - 1
                                             ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;
            }
            rowListBox.PreviewMouseLeftButtonDown += (s, e) =>
            {
                _dragStartPoint = e.GetPosition(null);
                _isDragging = false;
            };

            rowListBox.PreviewMouseLeftButtonDown += (s, e) =>
            {
                _dragStartPoint = e.GetPosition(null);
            };
            rowListBox.AllowDrop = true;

            rowListBox.MouseMove += (s, e) =>
            {
                if (e.LeftButton == MouseButtonState.Pressed)
                {
                    Point position = e.GetPosition(null);
                    if (Math.Abs(position.X - _dragStartPoint.X) > SystemParameters.MinimumHorizontalDragDistance ||
                        Math.Abs(position.Y - _dragStartPoint.Y) > SystemParameters.MinimumVerticalDragDistance)
                    {
                        ListBoxItem draggedItem = FindAncestor<ListBoxItem>((DependencyObject)e.OriginalSource);
                        if (draggedItem != null)
                        {
                            _draggedIndex = rowListBox.ItemContainerGenerator.IndexFromContainer(draggedItem);
                            DragDrop.DoDragDrop(draggedItem, draggedItem.DataContext, DragDropEffects.Move);
                        }
                    }
                }
            };

            rowListBox.Drop += (s, e) =>
            {
                if (_draggedIndex < 0) return;

                var droppedData = e.Data.GetData(typeof(Tuple<string, string>)) as Tuple<string, string>;
                var target = ((FrameworkElement)e.OriginalSource).DataContext as Tuple<string, string>;
                int targetIndex = rowListBox.Items.IndexOf(target);

                if (targetIndex >= 0 && targetIndex != _draggedIndex)
                {
                    var temp = buttonCSquareRowsWithOrder[_draggedIndex];
                    buttonCSquareRowsWithOrder.RemoveAt(_draggedIndex);
                    buttonCSquareRowsWithOrder.Insert(targetIndex, temp);

                    // Cập nhật lại số thứ tự
                    for (int i = 0; i < buttonCSquareRowsWithOrder.Count; i++)
                    {
                        buttonCSquareRowsWithOrder[i] = (buttonCSquareRowsWithOrder[i].originalRow, i + 1);
                    }

                    // Cập nhật danh sách hiển thị và giữ chọn
                    rowListBox.ItemsSource = buttonCSquareRowsWithOrder
                        .Select(x => new Tuple<string, string>(x.originalRow, $"No.{x.order}")).ToList();
                    rowListBox.SelectedIndex = targetIndex;
                }
                Dispatcher.InvokeAsync(UpdateArrowPositions, DispatcherPriority.Render);
                _draggedIndex = -1;
            };

            // Xử lý sự kiện SelectionChanged để hiển thị/ẩn mũi tên
            rowListBox.SelectionChanged += (s, e) =>
            {
                if (rowListBox.SelectedIndex >= 0)
                {
                    // Hiển thị mũi tên
                    upArrowButton.Visibility = rowListBox.SelectedIndex > 0 ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;
                    downArrowButton.Visibility = rowListBox.SelectedIndex < rowListBox.Items.Count - 1 ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;

                    // Cập nhật vị trí mũi tên
                    UpdateArrowPositions();
                }
                else
                {
                    // Ẩn mũi tên nếu không có hàng nào được chọn
                    upArrowButton.Visibility = System.Windows.Visibility.Collapsed;
                    downArrowButton.Visibility = System.Windows.Visibility.Collapsed;
                }
            };

            // Xử lý sự kiện ScrollChanged để cập nhật vị trí mũi tên khi cuộn
            scrollViewer.ScrollChanged += (s, e) =>
            {
                if (rowListBox.SelectedIndex >= 0)
                {
                    UpdateArrowPositions();
                }
            };

            // Xử lý sự kiện Click cho nút mũi tên lên
            upArrowButton.Click += (s, e) =>
            {
                int selectedIndex = rowListBox.SelectedIndex;

                if (selectedIndex > 0 &&
                    selectedIndex < buttonCSquareRows.Count &&
                    selectedIndex < buttonCSquareRowsWithOrder.Count)
                {
                    // Swap trong buttonCSquareRows
                    var temp = buttonCSquareRows[selectedIndex];
                    buttonCSquareRows[selectedIndex] = buttonCSquareRows[selectedIndex - 1];
                    buttonCSquareRows[selectedIndex - 1] = temp;

                    // Swap trong buttonCSquareRowsWithOrder
                    var tempItem = buttonCSquareRowsWithOrder[selectedIndex];
                    buttonCSquareRowsWithOrder[selectedIndex] = buttonCSquareRowsWithOrder[selectedIndex - 1];
                    buttonCSquareRowsWithOrder[selectedIndex - 1] = tempItem;

                    // Cập nhật lại số thứ tự
                    //for (int i = 0; i < buttonCSquareRowsWithOrder.Count; i++)
                    //{
                    //    buttonCSquareRowsWithOrder[i] = (buttonCSquareRowsWithOrder[i].originalRow, i + 1);
                    //}

                    // Làm mới UI
                    rowListBox.ItemsSource = buttonCSquareRowsWithOrder
                        .Select(x => new Tuple<string, string>(x.originalRow, $"No.{x.order}")).ToList();

                    rowListBox.SelectedIndex = selectedIndex - 1;  // tuỳ ↑ hoặc ↓

                    Dispatcher.InvokeAsync(UpdateArrowPositions, DispatcherPriority.Render);

                }
            };

            // Xử lý sự kiện Click cho nút mũi tên xuống
            downArrowButton.Click += (s, e) =>
            {
                int selectedIndex = rowListBox.SelectedIndex;

                if (selectedIndex >= 0 &&
                    selectedIndex < buttonCSquareRows.Count - 1 &&
                    selectedIndex < buttonCSquareRowsWithOrder.Count - 1)
                {
                    // Swap trong buttonCSquareRows
                    var temp = buttonCSquareRows[selectedIndex];
                    buttonCSquareRows[selectedIndex] = buttonCSquareRows[selectedIndex + 1];
                    buttonCSquareRows[selectedIndex + 1] = temp;

                    // Swap trong buttonCSquareRowsWithOrder
                    var tempItem = buttonCSquareRowsWithOrder[selectedIndex];
                    buttonCSquareRowsWithOrder[selectedIndex] = buttonCSquareRowsWithOrder[selectedIndex + 1];
                    buttonCSquareRowsWithOrder[selectedIndex + 1] = tempItem;

                    // Cập nhật lại số thứ tự
                    //for (int i = 0; i < buttonCSquareRowsWithOrder.Count; i++)
                    //{
                    //    buttonCSquareRowsWithOrder[i] = (buttonCSquareRowsWithOrder[i].originalRow, i + 1);
                    //}

                    // Làm mới UI
                    rowListBox.ItemsSource = buttonCSquareRowsWithOrder
                        .Select(x => new Tuple<string, string>(x.originalRow, $"No.{x.order}")).ToList();

                    rowListBox.SelectedIndex = selectedIndex + 1;  // tuỳ ↑ hoặc ↓

                    Dispatcher.InvokeAsync(UpdateArrowPositions, DispatcherPriority.Render);

                }
            };
            // Tạo TextBlock
            TextBlock 変更前textBlock = new TextBlock
            {
                Text = "変更前",
                FontSize = 11,
                Foreground = Brushes.Black,
                FontWeight = FontWeights.Bold
            };
            Canvas.SetLeft(変更前textBlock, 18);
            Canvas.SetTop(変更前textBlock, 11);
            RectangleCanvas.Children.Add(変更前textBlock);

            TextBlock 変更後textBlock = new TextBlock
            {
                Text = "変更後",
                FontSize = 11,
                Foreground = Brushes.Black,
                FontWeight = FontWeights.Bold
            };
            if (buttonCSquareRowsWithOrder.Count > 13)
            {
                Canvas.SetLeft(変更後textBlock, 187);
            }
            else
            {
                Canvas.SetLeft(変更後textBlock, 203);
            }
            Canvas.SetTop(変更後textBlock, 11);
            RectangleCanvas.Children.Add(変更後textBlock);

            // Tạo 3 button: Delete, Clear, OK
            string[] buttonNames = { "Delete", "Clear", "昇順", "OK" };
            double[] buttonLeftPositions = { 10, 72, 134, 196 };
            double[] buttonTopPositions = { 411, 411, 411, 411 };


            for (int j = 0; j < buttonNames.Length; j++)
            {
                Button newButton = new Button
                {
                    Content = buttonNames[j],
                    Width = 50,
                    Height = 30,
                    Background = Brushes.White,
                    BorderBrush = Brushes.Gray,
                    BorderThickness = new Thickness(1)
                };

                Canvas.SetLeft(newButton, buttonLeftPositions[j]);
                Canvas.SetTop(newButton, buttonTopPositions[j]);

                newButton.Click += (s, ev) =>
                {
                    switch (newButton.Content.ToString())
                    {
                        case "OK":
                            if (rowNumberCounter == 0)
                            {
                                ButtonC?.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                            }
                            else
                            {
                                var result = MessageBox.Show("「はい」をクリックすると、現在のデータが上書き保存されます。\r\n\n実行してもよろしいでしょうか？", "確認",
                                MessageBoxButton.YesNo, MessageBoxImage.Question);
                                if (result == MessageBoxResult.Yes)
                                {
                                    UpdateRebarDataListFromButtonC();
                                    try
                                    {
                                        if (source == SaveSource.FromOpen)
                                        {
                                            if (_currentKakoucho_Eifu != null)
                                            {
                                                _currentKakoucho_Eifu.StorageRebarDataList = rebarDataList;
                                                _currentKakoucho_Eifu.UpdatedAt = DateTime.Now;
                                                _currentKakoucho_Eifu.LastUpdatedBy = _doc.Application.Username;
                                                _currentKakoucho_Eifu.UsedInputType = manualinput;
                                                _currentKakoucho_Eifu.UsedFilter = revitfilter;

                                                if (currentProjectData.Bvbs1.ListKakoucho_Eifu == null)
                                                {
                                                    currentProjectData.Bvbs1.ListKakoucho_Eifu = new List<Kakoucho_Eifu>();
                                                }

                                                // Gán dữ liệu cho handler
                                                AppContext.SaveHandler.Document = _doc;
                                                AppContext.SaveHandler.ProjectData = currentProjectData;
                                                AppContext.SaveEvent.Raise();

                                                //cập nhật lại bản gốc (Original) để tiếp tục theo dõi
                                                _trackedKakoucho.SaveOriginal();
                                                // Đánh dấu đã lưu
                                                _hasEverSaved = true;

                                                // Cập nhật save UI
                                                UpdateSaveUI();
                                                OnSavedCallback?.Invoke();
                                            }
                                            else
                                            {
                                                MessageBox.Show("現在の加工帳・絵符は無効です。", "エラー", MessageBoxButton.OK, MessageBoxImage.Error);
                                            }
                                        }
                                        else
                                        {
                                            //is複製して編集 = true;
                                            // Lấy danh sách tên hiện có để kiểm tra trùng lặp
                                            var existingNames = currentProjectData.Bvbs1.ListKakoucho_Eifu.Select(k => k.Kakoucho_EifuName).ToList();
                                            string currentName = _currentKakoucho_Eifu?.Kakoucho_EifuName ?? ""; // Lấy tên hiện tại nếu có

                                            // Hiển thị hộp thoại để nhập tên mới
                                            var inputDialog = new InputNameDialog(existingNames, currentName);

                                            if (inputDialog.ShowDialog() == true)
                                            {
                                                var newName = inputDialog.InputName; // Lấy tên mới mà người dùng vừa nhập.

                                                // Tạo Kakoucho_Eifu mới
                                                var newKakoucho_Eifu = new Kakoucho_Eifu(_doc, manualinput, revitfilter)
                                                {
                                                    Id = Guid.NewGuid().ToString(),
                                                    Kakoucho_EifuName = newName,
                                                    CreatedBy = _doc.Application.Username,
                                                    UpdatedAt = DateTime.Now,
                                                    LastUpdatedBy = _doc.Application.Username,
                                                    StorageRebarDataList = new ObservableCollection<RebarData>(rebarDataList.Select(data => new RebarData
                                                    {
                                                        番号 = data.番号,
                                                        直径 = data.直径,
                                                        切寸 = data.切寸,
                                                        数量 = data.数量,
                                                        定尺 = data.定尺,
                                                        鋼種 = data.鋼種,
                                                        ピン = data.ピン,
                                                        重量 = data.重量,
                                                        PolylinePoints = new PointCollection(data.PolylinePoints),
                                                        ShiftedTextPoints = data.ShiftedTextPoints?.ToList(),
                                                        ShiftedArcs = data.ShiftedArcs?.Select(arc => new PointCollection(arc)).ToList(),
                                                        ShiftedAnglePoints = data.ShiftedAnglePoints?.ToList(),
                                                        BvbsString = data.BvbsString,
                                                        RebarDataPoint = data.RebarDataPoint,
                                                        TypeName = data.TypeName,
                                                        Diameter = data.Diameter,
                                                        SteelType = data.SteelType,
                                                        Quantity = data.Quantity,
                                                        BendCount = data.BendCount,
                                                        Pin = data.Pin,
                                                        Level = data.Level,
                                                        LevelValues = data.LevelValues?.ToList(),
                                                        BendValues = data.BendValues?.ToList(),
                                                        X_Values = data.X_Values?.ToList(),
                                                        Y_Values = data.Y_Values?.ToList()
                                                    })), // Sao chép sâu danh sách
                                                    KakouMetadata = new KakouMetadata
                                                    {
                                                        ProjectName = kakoumetadata.ProjectName,
                                                        Location = kakoumetadata.Location,
                                                        Company = kakoumetadata.Company,
                                                        RebarManufacturer = kakoumetadata.RebarManufacturer,
                                                        RebarMemo = kakoumetadata.RebarMemo,
                                                        CreationDate = kakoumetadata.CreationDate,
                                                        TransportDate = kakoumetadata.TransportDate
                                                    }, // Sao chép metadata
                                                    UsedInputType = manualinput,
                                                    UsedFilter = revitfilter
                                                };

                                                // Đảm bảo ListKakoucho_Eifu được khởi tạo
                                                if (currentProjectData.Bvbs1.ListKakoucho_Eifu == null)
                                                {
                                                    currentProjectData.Bvbs1.ListKakoucho_Eifu = new List<Kakoucho_Eifu>();
                                                }

                                                // Thêm Kakoucho_Eifu mới vào danh sách
                                                currentProjectData.Bvbs1.ListKakoucho_Eifu.Add(newKakoucho_Eifu);

                                                // Cập nhật _currentKakoucho_Eifu và _trackedKakoucho
                                                _currentKakoucho_Eifu = newKakoucho_Eifu;
                                                _trackedKakoucho.UpdateCurrent(newKakoucho_Eifu);
                                                // Gán lại dữ liệu theo bản sao mới
                                                rebarDataList = newKakoucho_Eifu.StorageRebarDataList;
                                                kakoumetadata = newKakoucho_Eifu.KakouMetadata;
                                                manualinput = newKakoucho_Eifu.UsedInputType;
                                                revitfilter = newKakoucho_Eifu.UsedFilter;

                                                // Gán dữ liệu cho handler và lưu
                                                AppContext.SaveHandler.Document = _doc;
                                                AppContext.SaveHandler.ProjectData = currentProjectData;
                                                AppContext.SaveEvent.Raise();

                                                // Cập nhật bản gốc để theo dõi thay đổi
                                                _trackedKakoucho.SaveOriginal();

                                                // Đánh dấu đã lưu
                                                _hasEverSaved = true;
                                                source = SaveSource.FromOpen; // tránh bị bắt đặt tên lại khi ấn 保存
                                                                              // Cập nhật UI
                                                UpdateSaveUI();
                                                OnSavedCallback?.Invoke();

                                                // Hiển thị thông báo thành công
                                                MessageBox.Show($"新しい加工帳・絵符 '{newName}' が保存されました！", "お知らせ", MessageBoxButton.OK, MessageBoxImage.Information);
                                            }
                                        }
                                    }
                                    catch (Exception ex)
                                    {
                                        MessageBox.Show($"エラーが発生しました: {ex.Message}", "エラー", MessageBoxButton.OK, MessageBoxImage.Error);
                                    }
                                }
                                else
                                {
                                    //
                                }
                            }


                            break;
                        case "Delete":
                            {
                                if (rowListBox.SelectedItem is Tuple<string, string> selectedItem)
                                {
                                    string selectedOriginalRow = selectedItem.Item1; // ví dụ "No.44"

                                    // 1) Bỏ item khỏi 2 danh sách tạm
                                    buttonCSquareRows.Remove(selectedOriginalRow);
                                    buttonCSquareRowsWithOrder.RemoveAll(x => x.originalRow == selectedOriginalRow);

                                    // ❌ KHÔNG renumber ở đây (chỉ "昇順" mới renumber)
                                    // for (int i = 0; i < buttonCSquareRowsWithOrder.Count; i++)
                                    // {
                                    //     buttonCSquareRowsWithOrder[i] = (buttonCSquareRowsWithOrder[i].originalRow, i + 1);
                                    // }

                                    rowNumberCounter = buttonCSquareRows.Count;

                                    // 2) Cập nhật lại giao diện edit (list bên phải)
                                    CreateEditInterface(onOkClick);

                                    // 3) Clear mũi tên/animation/highlight TRƯỚC khi vẽ lại
                                    ArrowCanvas.Children.Clear();
                                    StopBorderAnimation();
                                    ClearEfBorderHighlight();
                                    if (selectedRowBorder != null)
                                    {
                                        selectedRowBorder.BorderBrush = Brushes.Transparent;
                                        selectedRowBorder.BorderThickness = new Thickness(0);
                                        selectedRowBorder = null;
                                    }

                                    // 4) Vẽ lại bảng chính
                                    DisplayData();          // (Nếu DisplayData() không tự gọi DisplayEfColumn(), hãy gọi thêm DisplayEfColumn(); )

                                    // 5) Re-highlight dựa trên buttonCSquareRows (danh sách No. còn lại)
                                    HighlightRowsBasedOnButtonC();
                                }
                                break;
                            }
                        case "昇順":
                            {
                                if (buttonCSquareRowsWithOrder != null && buttonCSquareRowsWithOrder.Count > 0)
                                {
                                    // Đánh lại số theo thứ tự hiện tại trong list (1..N)
                                    for (int i = 0; i < buttonCSquareRowsWithOrder.Count; i++)
                                    {
                                        var item = buttonCSquareRowsWithOrder[i];
                                        buttonCSquareRowsWithOrder[i] = (item.originalRow, i + 1);
                                    }

                                    // Bật cờ: khi bấm OK sẽ renumber theo 1..N
                                    renumberOnOk = true;

                                    // Cập nhật hiển thị
                                    rowListBox.ItemsSource = buttonCSquareRowsWithOrder
                                        .Select(x => new Tuple<string, string>(x.originalRow, $"No.{x.order}"))
                                        .ToList();
                                }
                                break;
                            }
                        case "Clear":
                            if (buttonCSquareRows != null)
                            {
                                rowNumberCounter = 0;
                                buttonCSquareRows.Clear();
                                buttonCSquareRowsWithOrder.Clear();
                                CreateEditInterface(onOkClick);
                                ArrowCanvas.Children.Clear();
                                DisplayData();
                                HighlightRowsBasedOnButtonC();
                                StopBorderAnimation();
                                ClearEfBorderHighlight();
                            }
                            break;
                    }
                };
                RectangleCanvas.Children.Add(newButton);
            }
        }
        //hàm trợ giúp tìm ListBoxItem
        private static T FindAncestor<T>(DependencyObject current) where T : DependencyObject
        {
            while (current != null)
            {
                if (current is T)
                {
                    return (T)current;
                }
                current = VisualTreeHelper.GetParent(current);
            }
            return null;
        }
        // click mũi tên 
        // Thêm danh sách tạm thời để lưu các hàng trong ô vuông của ButtonC
        // Danh sách tạm thời để lưu các hàng trong ô vuông của ButtonC
        private List<string> buttonCSquareRows = new List<string>();
        // Biến đếm số thứ tự cho các hàng mới
        private int rowNumberCounter = 0;
        private List<(string originalRow, int order)> buttonCSquareRowsWithOrder = new List<(string, int)>();
        // Lưu trữ các nút mũi tên để tái sử dụng
        private Button upArrowButton;
        private Button downArrowButton;
        private void Arrow_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (sender is Polygon arrow && arrow.Tag is int rowIndex)
            {
                selectedRowIndex = rowIndex;
                //

                // ✅ LẤY 番号 THỰC TẾ TRÊN BẢNG (VD: "No.49"), KHÔNG DÙNG rowIndex+1
                string currentNo = (rowIndex >= 0 && rowIndex < rebarDataList.Count)
                    ? (rebarDataList[rowIndex]?.番号 ?? $"No.{rowIndex + 1}")
                    : $"No.{rowIndex + 1}";

                // Nếu chưa có trong list tạm thì thêm
                if (!buttonCSquareRows.Contains(currentNo))
                {
                    buttonCSquareRows.Add(currentNo);

                    // "order" ban đầu = chính số đang hiển thị (giữ nguyên cho tới khi bấm 昇順)
                    if (currentNo.StartsWith("No.") && int.TryParse(currentNo.Substring(3), out int parsedNo))
                    {
                        buttonCSquareRowsWithOrder.Add((currentNo, parsedNo));
                    }
                    else
                    {
                        // Fallback an toàn nếu format lạ
                        buttonCSquareRowsWithOrder.Add((currentNo, rowIndex + 1));
                    }

                    rowNumberCounter++;
                    CreateEditInterface(() =>
                    {
                        MessageBox.Show("OK clicked (sau khi chọn mũi tên)");
                    });

                    // Chọn & cuộn tới item vừa thêm
                    Dispatcher.InvokeAsync(() =>
                    {
                        var listBox = RectangleCanvas.Children.OfType<ScrollViewer>()
                            .Select(sv => sv.Content)
                            .OfType<ListBox>()
                            .FirstOrDefault();

                        if (listBox != null)
                        {
                            listBox.SelectedIndex = listBox.Items.Count - 1;
                            listBox.ScrollIntoView(listBox.SelectedItem);
                        }
                    }, DispatcherPriority.Background);

                    ArrowCanvas.Children.Clear();
                }
                else
                {
                    e.Handled = true;
                    return;
                }

                DisplayEfColumn();

                // 🔽 Tìm border hàng theo 番号 thực → lấy đúng vị trí hiện tại
                var targetNo = currentNo;
                int globalIndex = rebarDataList.ToList().FindIndex(d => d.番号 == targetNo);
                int rowIndexInCurrentPage = (globalIndex - ((currentPage - 1) * itemsPerPage)) + 1;

                var rowBorder = dataTableGrid.Children
                    .OfType<Border>()
                    .FirstOrDefault(b => Grid.GetRow(b) == rowIndexInCurrentPage && Grid.GetColumnSpan(b) == 9);

                if (rowBorder != null)
                {
                    if (selectedRowBorder != null)
                    {
                        selectedRowBorder.BorderBrush = Brushes.Transparent;
                        selectedRowBorder.BorderThickness = new Thickness(0);
                    }

                    selectedRowBorder = rowBorder;
                    selectedRowBorder.BorderBrush = Brushes.RoyalBlue;
                    selectedRowBorder.BorderThickness = new Thickness(4);
                }

                if (is複製して編集)
                {
                    CreateEditInterface(() => MessageBox.Show("OK clicked (sau khi chọn mũi tên)"));
                }
                else if (ButtonC != null)
                {
                    ButtonC.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                }
            }
        }
        private void UpdateRebarDataListFromButtonC()
        {
            try
            {
                // 1) Snapshot danh sách gốc để tra cứu theo 番号
                var originalList = rebarDataList.ToList();

                // 2) Duyệt list đang hiển thị trong ô vuông (giữ thứ tự người dùng đã sắp)
                var picked = new List<(RebarData copy, int originalNo, int desiredNo)>();

                foreach (var item in buttonCSquareRowsWithOrder)
                {
                    string noText = item.originalRow; // ví dụ "No.44"
                    if (!(noText?.StartsWith("No.") ?? false)) continue;

                    // ✅ TÌM THEO 番号, KHÔNG SUY CHỈ SỐ
                    int foundIdx = originalList.FindIndex(d => d.番号 == noText);
                    if (foundIdx < 0) continue; // không thấy thì bỏ qua

                    // Parse số cho originalNo để dùng desiredNo/tính toán khác
                    int originalNo = 0;
                    int.TryParse(noText.Substring(3), out originalNo);

                    // Clone để tránh chỉnh nhầm bản gốc
                    var copy = JsonSerializer.Deserialize<RebarData>(
                        JsonSerializer.Serialize(originalList[foundIdx])
                    );

                    // Nếu đã bấm 昇順: dùng item.order (thường 1..N),
                    // Nếu chưa: giữ số gốc originalNo
                    int desiredNo = renumberOnOk ? item.order : originalNo;

                    picked.Add((copy, originalNo, desiredNo));
                }

                // 3) Ghi lại danh sách chính theo thứ tự người dùng sắp xếp (giữ như code hiện tại)
                rebarDataList.Clear();
                foreach (var t in picked)
                {
                    if (renumberOnOk)
                    {
                        t.copy.番号 = $"No.{t.desiredNo}";
                        FixBvbsOrderAndChecksum(t.copy, t.desiredNo);
                    }
                    rebarDataList.Add(t.copy);
                }
                // 4) Cập nhật UI (giữ nguyên phần reset như code hiện tại)
                currentPage = 1;
                currentEfPage = 1;
                rowNumberCounter = 0;
                buttonCSquareRows.Clear();
                buttonCSquareRowsWithOrder.Clear();
                ArrowCanvas.Children.Clear();
                DisplayData();

                HighlightRowsBasedOnButtonC();
                StopBorderAnimation();
                ClearEfBorderHighlight();

                ButtonC?.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

                // Sau khi áp dụng xong, quay lại trạng thái mặc định
                renumberOnOk = false;
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Đã xảy ra lỗi khi cập nhật: {ex.Message}", "Lỗi", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
        private void FixBvbsOrderAndChecksum(RebarData data, int newIndex)
        {
            if (string.IsNullOrEmpty(data.BvbsString)) return;

            // Cập nhật @pX → @p{newIndex}
            string updated = Regex.Replace(data.BvbsString, @"@p\d+", $"@p{newIndex}");

            // Cắt phần @C... cũ
            updated = Regex.Replace(updated, @"@C\d+@", ""); // xóa @Cxx@

            // Tính lại checksum
            string checkLine = updated + "@C";
            int sum = checkLine.Sum(c => (int)c);
            int ip = 96 - (sum % 32);

            data.BvbsString = checkLine + $"{ip}@";
        }
        private (int prefixOrder, string midText, int rebarNumber) ParseViewName(string name)
        {
            // Mặc định
            int prefix = int.MaxValue;
            string midText = "";
            int rebarNum = int.MaxValue;

            // Tách theo dấu .
            var prefixSplit = name.Split(new[] { '.' }, 2);
            if (prefixSplit.Length == 2 && int.TryParse(prefixSplit[0], out int parsedPrefix))
            {
                prefix = parsedPrefix;
                name = prefixSplit[1];
            }

            // Tách phần mid và Rebar
            var match = Regex.Match(name, @"^(.*)_Rebar_(\d+)$");
            if (match.Success)
            {
                midText = match.Groups[1].Value;
                rebarNum = int.Parse(match.Groups[2].Value);
            }

            return (prefix, midText, rebarNum);
        }
        //chuyển chuỗi string
        private string CleanNumberString(string input)
        {
            if (string.IsNullOrWhiteSpace(input)) return "0"; // Trả về "0" nếu chuỗi rỗng hoặc null

            // Loại bỏ các ký tự không phải số, ngoại trừ dấu chấm (.) và dấu phẩy (,)
            var cleaned = new string(input.Where(c => char.IsDigit(c) || c == '.' || c == ',').ToArray());
            return string.IsNullOrEmpty(cleaned) ? "0" : cleaned;
        }
        // Chỉ hiển thị phần thay đổi trong ShowEditButtonAndData, các phần khác giữ nguyên
        public void UpdateCanvasBasedOnMode(AddRebarControl addControl, LevelBendForm levelBendControl)
        {
            if (currentMode == "Add")
            {
                ShowAddButtonAndData(addControl, levelBendControl);
            }
            else if (currentMode == "Edit")
            {
                ShowEditButtonAndDataForSelectedRow(addControl, levelBendControl);
            }
        }
        // phương thức vẽ hình chung 
        private (List<Point2D> shiftedPoints,
                 List<shiftedTextPoint> shiftedTextPoints,
                 List<PointCollection> shiftedArcs,
                 List<shiftedAnglePoint> shiftedAnglePoints,
                 double totalRebarLength,
                 string bvbsString,
                 double weight,
                 string rebarDataPoint,
                 string typeName,
                 List<ElementId> rebarids,
                 int numberingInt)   // 👈 thêm
        ProcessRebarDataAndRender(AddRebarControl addControl, LevelBendForm levelBendControl)

        {
            // Khởi tạo currentData nếu nó là null
            if (currentData == null)
            {
                currentData = new RebarData();
            }

            // Gán giá trị cho currentData
            currentData.Diameter = addControl.Diameter;
            currentData.SteelType = addControl.SteelType;
            currentData.Quantity = addControl.Quantity;
            currentData.Pin = addControl.Pin;
            currentData.Level = addControl.Level;
            currentData.TypeName = addControl.TypeName;
            currentData.RebarIds = addControl.RebarIds;
            currentData.LevelValues = levelBendControl?.LevelValues ?? new List<string>();
            currentData.BendValues = levelBendControl?.BendValues ?? new List<string>();
            currentData.X_Values = levelBendControl?.XOffsets ?? new List<string>();
            currentData.Y_Values = levelBendControl?.YOffsets ?? new List<string>();

            if (int.TryParse(currentData.Level, out int levelCount))
            {
                currentData.BendCount = (levelCount - 1).ToString();
            }
            else
            {
                currentData.BendCount = "0";
            }

            // Tính toán dữ liệu hình học
            List<double> levelValues = currentData.LevelValues.ConvertAll(value => double.TryParse(value, out double result) ? result : 0);
            List<double> bendValues = currentData.BendValues.ConvertAll(value => double.TryParse(value, out double result) ? result : 0);
            List<string> X_Values = currentData.X_Values;
            List<string> Y_Values = currentData.Y_Values;
            double diameter = double.TryParse(CleanNumberString(currentData.Diameter), NumberStyles.Any, CultureInfo.InvariantCulture, out double diameterResult) ? diameterResult : 0;
            double pin = double.TryParse(CleanNumberString(currentData.Pin), NumberStyles.Any, CultureInfo.InvariantCulture, out double pinResult) ? pinResult : 0;
            var ManualInputType = currentProjectData.Bvbs.ManualInput;
            var (rebarDataPoints, totalRebarLength) = RevitUtils.manualExtractor(levelValues, bendValues, diameter, pin, ManualInputType);
            string rebarDataPoint = rebarDataPoints[0];
            var points = PointProcessor.TransformedPointsWithMargin(rebarDataPoints[0]);
            List<Point2D> shiftedPoints = points?.Select(p => new Point2D(45 + p.X, 22.5 + p.Y)).ToList() ?? new List<Point2D>();

            var (insideLines, outsideLines) = RebarProcessor.ExtractLinesFromPoints(points);
            string lAndW = "";
            if (currentData.LevelValues.Count > 0)
            {
                lAndW = $"l{currentData.LevelValues[0]}";
                for (int i = 0; i < currentData.LevelValues.Count; i++)
                {
                    if (i < currentData.BendValues.Count)
                    {
                        lAndW += $"@w{currentData.BendValues[i]}";
                    }
                    if (i + 1 < currentData.LevelValues.Count)
                    {
                        lAndW += $"@l{currentData.LevelValues[i + 1]}";
                    }
                }
            }
            var (listText, listL, listW) = RebarProcessor.ProcessText(insideLines, outsideLines, lAndW);
            List<Point2D> shiftedText = listText?.Select(p => new Point2D(45 + p.X, 22.5 + p.Y)).ToList() ?? new List<Point2D>();
            List<shiftedTextPoint> shiftedTextPoints = listL.Select((t, n) => new shiftedTextPoint { X = shiftedText[n].X, Y = shiftedText[n].Y, Text = t.ToString() }).ToList();

            var (newAngleArcs, listAngle, newListW) = AngleProcessor.ExtractAngleLines(insideLines, outsideLines, listW);
            List<PointCollection> shiftedArcs = newAngleArcs.Select(arc => new PointCollection(arc.Select(p => new Point(45 + p.X, 22.5 + p.Y)))).ToList();
            List<shiftedAnglePoint> shiftedAnglePoints = newListW.Select((w, wIdx) => new shiftedAnglePoint { X = listAngle[wIdx].X + 45, Y = listAngle[wIdx].Y + 22.5, Text = (180 - Math.Abs(w)).ToString(), w = w.ToString(), X_ = wIdx < X_Values.Count ? X_Values[wIdx] : "0", Y_ = wIdx < Y_Values.Count ? Y_Values[wIdx] : "0" }).ToList();//2025/04/17 (180- Math.Abs(w))
            int totalQuantity = int.TryParse(CleanNumberString(currentData.Quantity), NumberStyles.Any, CultureInfo.InvariantCulture, out int totalQuantityResult) ? totalQuantityResult : 0;
            double Length = totalRebarLength;

            var densityFactors = new Dictionary<int, double>
            {
                { 10, 0.56 }, { 13, 0.995 }, { 16, 1.56 }, { 19, 2.25 }, { 22, 3.04 },
                { 25, 3.98 }, { 29, 5.04 }, { 32, 6.23 }, { 35, 7.51 }, { 38, 8.95 },
                { 41, 10.5 }, { 51, 15.9 }
            };

            double densityFactor = densityFactors.ContainsKey((int)diameter) ? densityFactors[(int)diameter] : 1.0;
            double weight = Math.Round(totalQuantity * Length * densityFactor / 1000, 2);
            string typeName = currentData.TypeName ?? "";
            int numberingInt = currentMode == "Add"
                ? GetSmallestAvailableNo()
                : int.Parse(rebarDataList[selectedRowIndex].番号.Replace("No.", ""));
            string numbering = numberingInt.ToString();

            string groupLine =
                $"BF2D@Hj@r@i{typeName}" +                     // ✅ chèn TypeName sau @i
                $"@p{numbering}" +
                $"@l{Length}" +
                $"@n{totalQuantity}" +
                $"@e{weight:F2}";
            string steelTypeSafe = currentData.SteelType ?? "Unknown";
            string lAndWSafe = string.IsNullOrEmpty(lAndW) ? "" : lAndW;

            string rebarLine =
                $"@d{(int)diameter}" +
                $"@g{steelTypeSafe}" +
                $"@s{pin}" +
                "@v@a" +
                $"@G{lAndWSafe}";

            string checkLine = groupLine + rebarLine + "@w0@C";
            int sum = checkLine.Sum(c => (int)c);
            int ip = 96 - (sum % 32);
            string bvbsString = checkLine + $"{ip}@";


            List<ElementId> rebarids = currentData.RebarIds ?? new List<ElementId>();

            return (shiftedPoints, shiftedTextPoints, shiftedArcs, shiftedAnglePoints,
                    totalRebarLength, bvbsString, weight, rebarDataPoint, typeName, rebarids,
                    numberingInt);   // 👈 trả ra luôn
        }
        private Canvas RenderRebarShape(List<Point2D> shiftedPoints, List<shiftedTextPoint> shiftedTextPoints,
                               List<PointCollection> shiftedArcs, List<shiftedAnglePoint> shiftedAnglePoints,
                               double width, double height, double scale, double offsetX, double offsetY)
        {
            Canvas shapeCanvas = new Canvas
            {
                Width = width,
                Height = height,
                ClipToBounds = true
            };

            // Tính toán giới hạn của hình vẽ để căn giữa
            double minX = shiftedPoints.Min(p => p.X);
            double maxX = shiftedPoints.Max(p => p.X);
            double minY = shiftedPoints.Min(p => p.Y);
            double maxY = shiftedPoints.Max(p => p.Y);

            double shapeWidth = (maxX - minX) * scale;
            double shapeHeight = (maxY - minY) * scale;

            // Tính offset để căn giữa hình vẽ trong Canvas
            double centerOffsetX = (width - shapeWidth) / 2 - minX * scale;
            double centerOffsetY = (height - shapeHeight) / 2 - minY * scale;

            Polygon polygon = new Polygon
            {
                Points = new PointCollection(shiftedPoints.Select(p => new Point((p.X * scale) + centerOffsetX, (p.Y * scale) + centerOffsetY))),
                Stroke = Brushes.Black,
                StrokeThickness = Math.Max(1.0 * scale, 1.0),
                Fill = Brushes.Black
            };
            shapeCanvas.Children.Add(polygon);

            ItemsControl textItems = new ItemsControl
            {
                ItemsSource = shiftedTextPoints.Select(t => new { Text = t.Text, X = (t.X * scale) + centerOffsetX, Y = (t.Y * scale) + centerOffsetY })
            };
            textItems.ItemsPanel = new ItemsPanelTemplate(new FrameworkElementFactory(typeof(Canvas)));
            DataTemplate textTemplate = new DataTemplate();
            FrameworkElementFactory textCanvasFactory = new FrameworkElementFactory(typeof(Canvas));
            FrameworkElementFactory textBlockFactory = new FrameworkElementFactory(typeof(TextBlock));
            textBlockFactory.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding("Text"));
            textBlockFactory.SetBinding(Canvas.LeftProperty, new System.Windows.Data.Binding("X"));
            textBlockFactory.SetBinding(Canvas.TopProperty, new System.Windows.Data.Binding("Y"));
            textBlockFactory.SetValue(TextBlock.ForegroundProperty, Brushes.Black);
            textBlockFactory.SetValue(TextBlock.FontSizeProperty, Math.Max(12.0 * scale, 1.0));
            textCanvasFactory.AppendChild(textBlockFactory);
            textTemplate.VisualTree = textCanvasFactory;
            textItems.ItemTemplate = textTemplate;
            shapeCanvas.Children.Add(textItems);

            var specialAngles = new List<int> { -90, 90, 0, 180, -180, 45, -45 };
            var filteredAnglePoints = shiftedAnglePoints
                .Select((a, index) => new { Angle = a, Index = index })
                .Where(x => !specialAngles.Contains(int.Parse(x.Angle.Text)))
                .ToList();

            ItemsControl arcItems = new ItemsControl
            {
                ItemsSource = filteredAnglePoints
                    .Where(x => x.Index < shiftedArcs.Count)
                    .Select(x => new PointCollection(shiftedArcs[x.Index].Select(p => new Point((p.X * scale) + centerOffsetX, (p.Y * scale) + centerOffsetY))))
            };
            arcItems.ItemsPanel = new ItemsPanelTemplate(new FrameworkElementFactory(typeof(Canvas)));
            DataTemplate arcTemplate = new DataTemplate();
            FrameworkElementFactory polylineFactory = new FrameworkElementFactory(typeof(Polyline));
            polylineFactory.SetBinding(Polyline.PointsProperty, new System.Windows.Data.Binding());
            polylineFactory.SetValue(Polyline.StrokeProperty, Brushes.Red);
            polylineFactory.SetValue(Polyline.StrokeThicknessProperty, Math.Max(1.0 * scale, 1.0));
            arcTemplate.VisualTree = polylineFactory;
            arcItems.ItemTemplate = arcTemplate;
            shapeCanvas.Children.Add(arcItems);

            ItemsControl angleItems = new ItemsControl
            {
                ItemsSource = filteredAnglePoints.Select(x => new { Text = x.Angle.Text, X = ((x.Angle.X + TryParseDouble(x.Angle.X_)) * scale) + centerOffsetX, Y = ((x.Angle.Y + TryParseDouble(x.Angle.Y_)) * scale) + centerOffsetY })
            };
            angleItems.ItemsPanel = new ItemsPanelTemplate(new FrameworkElementFactory(typeof(Canvas)));
            DataTemplate angleTemplate = new DataTemplate();
            FrameworkElementFactory angleCanvasFactory = new FrameworkElementFactory(typeof(Canvas));
            FrameworkElementFactory angleTextBlockFactory = new FrameworkElementFactory(typeof(TextBlock));
            angleTextBlockFactory.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding("Text"));
            angleTextBlockFactory.SetBinding(Canvas.LeftProperty, new System.Windows.Data.Binding("X"));
            angleTextBlockFactory.SetBinding(Canvas.TopProperty, new System.Windows.Data.Binding("Y"));
            angleTextBlockFactory.SetValue(TextBlock.ForegroundProperty, Brushes.Red);
            angleTextBlockFactory.SetValue(TextBlock.FontSizeProperty, Math.Max(8.0 * scale, 1.0));
            angleCanvasFactory.AppendChild(angleTextBlockFactory);
            angleTemplate.VisualTree = angleCanvasFactory;
            angleItems.ItemTemplate = angleTemplate;
            shapeCanvas.Children.Add(angleItems);

            return shapeCanvas;
        }
        private void ShowAddButtonAndData(AddRebarControl addControl, LevelBendForm levelBendControl)
        {
            var (shiftedPoints, shiftedTextPoints, shiftedArcs, shiftedAnglePoints,
                 totalRebarLength, bvbsString, weight, rebarDataPoint, typeName, rebarids,
                 numberingInt) = ProcessRebarDataAndRender(addControl, levelBendControl);


            RectangleCanvas.Children.Clear();

            Button addButton = new Button
            {
                Content = "追加",
                Width = 100,
                Height = 40,
                Background = Brushes.White,
                BorderBrush = Brushes.Gray,
                BorderThickness = new Thickness(1)
            };
            Canvas.SetLeft(addButton, (RectangleCanvas.Width - addButton.Width) / 2);
            Canvas.SetTop(addButton, 50);
            RectangleCanvas.Children.Add(addButton);

            Button editButton = new Button
            {
                Content = "修正",
                Width = 100,
                Height = 40,
                Background = Brushes.White,
                BorderBrush = Brushes.Gray,
                BorderThickness = new Thickness(1)
            };
            Canvas.SetLeft(editButton, (RectangleCanvas.Width - editButton.Width) / 2);
            Canvas.SetTop(editButton, Canvas.GetTop(addButton) + addButton.Height + 10);
            RectangleCanvas.Children.Add(editButton);

            // Đặt kích thước của dataRectangle giống với previewShapeRectangle (200x200)
            Rectangle dataRectangle = new Rectangle
            {
                Width = 200,
                Height = 200, // Thay đổi từ 150 thành 200 để đồng bộ với previewShapeRectangle
                Stroke = Brushes.Black,
                StrokeThickness = 1,
                Fill = Brushes.White
            };
            Canvas.SetLeft(dataRectangle, (RectangleCanvas.Width - dataRectangle.Width) / 2);
            Canvas.SetTop(dataRectangle, Canvas.GetTop(editButton) + editButton.Height + 10);
            RectangleCanvas.Children.Add(dataRectangle);

            // Sử dụng drawingScaleFactor, drawingOffsetX, drawingOffsetY thay vì shapeScaleFactor, shapeOffsetX, shapeOffsetY
            Canvas shapeCanvas = RenderRebarShape(shiftedPoints, shiftedTextPoints, shiftedArcs, shiftedAnglePoints,
                                                 dataRectangle.Width, dataRectangle.Height, // Đặt kích thước của shapeCanvas bằng với dataRectangle
                                                 drawingScaleFactor, drawingOffsetX, drawingOffsetY);

            // Đặt vị trí của shapeCanvas trùng với dataRectangle
            Canvas.SetLeft(shapeCanvas, Canvas.GetLeft(dataRectangle));
            Canvas.SetTop(shapeCanvas, Canvas.GetTop(dataRectangle));
            RectangleCanvas.Children.Add(shapeCanvas);

            Button okButton = new Button
            {
                Content = "OK",
                Width = 100,
                Height = 40,
                Background = Brushes.White,
                BorderBrush = Brushes.Gray,
                BorderThickness = new Thickness(1)
            };
            Canvas.SetLeft(okButton, (RectangleCanvas.Width - okButton.Width) / 2);
            Canvas.SetTop(okButton, Canvas.GetTop(dataRectangle) + dataRectangle.Height + 10);
            RectangleCanvas.Children.Add(okButton);

            okButton.Click += (s, ev) =>
            {

                if (currentData == null)
                {
                    MessageBox.Show("Dữ liệu chưa được khởi tạo. Vui lòng nhập thông tin trước khi thêm.", "Lỗi", MessageBoxButton.OK, MessageBoxImage.Error);
                    return;
                }

                string diameterSafe = currentData.Diameter ?? "0";
                string quantitySafe = currentData.Quantity ?? "0";
                string steelTypeSafe = currentData.SteelType ?? "Unknown";
                string pinSafe = currentData.Pin ?? "0";
                //MessageBox.Show($"鉄筋が追加されました:{totalRebarLength}");
                MessageBox.Show($"鉄筋が追加されました");
                RebarData newRebarData = new RebarData
                {
                    番号 = $"No.{numberingInt}",
                    直径 = diameterSafe,
                    切寸 = $"{totalRebarLength}",
                    数量 = quantitySafe,
                    定尺 = "",
                    鋼種 = steelTypeSafe,
                    ピン = pinSafe,
                    重量 = $"{weight}",
                    PolylinePoints = new PointCollection(shiftedPoints?.Select(p => new System.Windows.Point(p.X, p.Y)) ?? new List<System.Windows.Point>()),
                    ShiftedTextPoints = new List<shiftedTextPoint>(shiftedTextPoints ?? new List<shiftedTextPoint>()),
                    ShiftedArcs = shiftedArcs ?? new List<PointCollection>(),
                    ShiftedAnglePoints = shiftedAnglePoints ?? new List<shiftedAnglePoint>(),
                    BvbsString = bvbsString ?? "",
                    RebarDataPoint = rebarDataPoint ?? "",
                    TypeName = typeName ?? "",
                    RebarIds = rebarids ?? new List<ElementId>(),
                };

                // Thêm dữ liệu mới vào danh sách
                rebarDataList.Add(newRebarData);
                //MessageBox.Show($"鉄筋が追加されました: {bvbsString ?? "N/A"}\n{totalRebarLength}", "Revit", MessageBoxButton.OK, MessageBoxImage.Information);

                // Tính toán trang cuối cùng và di chuyển đến đó
                int totalPages = (int)Math.Ceiling((double)rebarDataList.Count / itemsPerPage);
                currentPage = totalPages; // Di chuyển đến trang cuối cùng

                // Cập nhật selectedRowIndex thành chỉ số của hàng vừa thêm
                selectedRowIndex = rebarDataList.Count - 1;

                // Làm mới bảng dữ liệu để hiển thị trang cuối cùng
                DisplayData();

                // Tìm và làm nổi bật hàng vừa thêm
                int rowIndexInCurrentPage = selectedRowIndex - ((currentPage - 1) * itemsPerPage) + 1;
                if (rowIndexInCurrentPage >= 1 && rowIndexInCurrentPage <= dataTableGrid.RowDefinitions.Count - 1)
                {
                    var newRowBorder = dataTableGrid.Children
                        .OfType<Border>()
                        .FirstOrDefault(b => Grid.GetRow(b) == rowIndexInCurrentPage && Grid.GetColumnSpan(b) == 9);

                    if (newRowBorder != null)
                    {
                        // Xóa hiệu ứng viền của hàng cũ (nếu có)
                        if (selectedRowBorder != null)
                        {
                            selectedRowBorder.BorderBrush = Brushes.Transparent;
                            selectedRowBorder.BorderThickness = new Thickness(0);
                            selectedRowBorder.ClearValue(Border.BorderBrushProperty);
                        }

                        // Cập nhật selectedRowBorder và làm nổi bật hàng mới
                        selectedRowBorder = newRowBorder;
                        selectedRowBorder.BorderBrush = Brushes.Red;
                        selectedRowBorder.BorderThickness = new Thickness(2);
                    }
                }

                // Cập nhật cột エフ để hiển thị trang chứa hàng mới
                int totalEfPages = (int)Math.Ceiling((double)rebarDataList.Count / efItemsPerPage);
                currentEfPage = totalEfPages; // Di chuyển đến trang cuối cùng của cột エフ
                DisplayEfColumn();

                // Chuyển sang chế độ chỉnh sửa (Edit) cho hàng vừa thêm
                currentMode = "Edit";
                UpdateCanvasBasedOnMode(addControl, levelBendControl);
                if (ButtonB != null)
                {
                    ButtonB.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); // Kích hoạt sự kiện Click của ButtonB
                }

            };

            addButton.Click += (s, ev) =>
            {
                selectedRowIndex = -1;
                Window addWindow = new Window
                {
                    Title = "Add Rebar",
                    Width = 400,
                    Height = 230,
                    WindowStartupLocation = WindowStartupLocation.CenterScreen,
                    Content = new AddRebarControl(this),
                    ResizeMode = ResizeMode.NoResize
                };
                addWindow.ShowDialog();
            };

            editButton.Click += (s, ev) =>
            {
                Window editWindow = new Window
                {
                    Title = "Edit Rebar",
                    Width = 400,
                    Height = 230,
                    WindowStartupLocation = WindowStartupLocation.CenterScreen,
                    Content = new AddRebarControl(this, currentData),
                    ResizeMode = ResizeMode.NoResize
                };
                editWindow.ShowDialog();
            };
        }
        // Trả về số thứ tự nhỏ nhất chưa dùng (1..N)
        private int GetSmallestAvailableNo()
        {
            var used = new HashSet<int>();

            foreach (var d in rebarDataList)
            {
                // Ưu tiên đọc từ 番号 (No.X)
                if (!string.IsNullOrWhiteSpace(d?.番号) &&
                    d.番号.StartsWith("No.", StringComparison.OrdinalIgnoreCase) &&
                    int.TryParse(d.番号.Substring(3), out var n))
                {
                    used.Add(n);
                    continue;
                }

                // Fallback: đọc @pX trong BVBS nếu 番号 thiếu
                var m = Regex.Match(d?.BvbsString ?? "", @"@p(\d+)", RegexOptions.IgnoreCase);
                if (m.Success && int.TryParse(m.Groups[1].Value, out var p))
                    used.Add(p);
            }

            int x = 1;
            while (used.Contains(x)) x++;
            return x;
        }
        private void ShowEditButtonAndDataForSelectedRow(AddRebarControl addControl, LevelBendForm levelBendControl)
        {
            var (shiftedPoints, shiftedTextPoints, shiftedArcs, shiftedAnglePoints,
                 totalRebarLength, bvbsString, weight, rebarDataPoint, typeName, rebarids,
                 numberingInt) = ProcessRebarDataAndRender(addControl, levelBendControl);

            // Cập nhật dữ liệu trong rebarDataList tại selectedRowIndex
            if (selectedRowIndex >= 0 && selectedRowIndex < rebarDataList.Count)
            {
                var selectedRebar = rebarDataList[selectedRowIndex];

                // Cập nhật từng thuộc tính của selectedRebar
                selectedRebar.直径 = currentData.Diameter;
                selectedRebar.切寸 = $"{totalRebarLength}";
                selectedRebar.数量 = currentData.Quantity;
                selectedRebar.鋼種 = currentData.SteelType;
                selectedRebar.ピン = currentData.Pin;
                selectedRebar.重量 = $"{weight}";
                selectedRebar.PolylinePoints = new PointCollection(shiftedPoints.Select(p => new Point(p.X, p.Y)));
                selectedRebar.ShiftedTextPoints = shiftedTextPoints;
                selectedRebar.ShiftedArcs = shiftedArcs;
                selectedRebar.ShiftedAnglePoints = shiftedAnglePoints;
                selectedRebar.BvbsString = bvbsString;
                selectedRebar.RebarDataPoint = rebarDataPoint;
                selectedRebar.TypeName = typeName;
                selectedRebar.RebarIds = rebarids;
            }

            // Làm mới bảng 加工帳
            dataTableGrid.Children.Clear();
            dataTableGrid.RowDefinitions.Clear();
            DisplayData();

            // Đảm bảo hàng được chọn vẫn được chọn sau khi làm mới bảng
            if (selectedRowIndex >= 0 && selectedRowIndex < rebarDataList.Count)
            {
                int rowIndexInCurrentPage = selectedRowIndex - ((currentPage - 1) * itemsPerPage) + 1;
                if (rowIndexInCurrentPage >= 1 && rowIndexInCurrentPage <= dataTableGrid.RowDefinitions.Count - 1)
                {
                    var newRowBorder = dataTableGrid.Children
                        .OfType<Border>()
                        .FirstOrDefault(b => Grid.GetRow(b) == rowIndexInCurrentPage && Grid.GetColumnSpan(b) == 9);
                    if (newRowBorder != null)
                    {
                        if (selectedRowBorder != null)
                        {
                            selectedRowBorder.BorderBrush = Brushes.Transparent;
                            selectedRowBorder.BorderThickness = new Thickness(0);
                            selectedRowBorder.ClearValue(Border.BorderBrushProperty);
                        }
                        selectedRowBorder = newRowBorder;
                        selectedRowBorder.BorderBrush = Brushes.Red;
                        selectedRowBorder.BorderThickness = new Thickness(2);
                    }
                }
            }

            // Cập nhật lại bảng エフ
            int targetEfPage = (selectedRowIndex / efItemsPerPage) + 1;
            if (currentEfPage != targetEfPage)
            {
                currentEfPage = targetEfPage;
                DisplayEfColumn();
            }
            else
            {
                DisplayEfColumn();
            }

            RectangleCanvas.Children.Clear();

            Button edit1Button = new Button
            {
                Content = "修正",
                Width = 100,
                Height = 40,
                Background = Brushes.White,
                BorderBrush = Brushes.Gray,
                BorderThickness = new Thickness(1)
            };
            Canvas.SetLeft(edit1Button, (RectangleCanvas.Width - edit1Button.Width) / 2);
            Canvas.SetTop(edit1Button, 50);
            RectangleCanvas.Children.Add(edit1Button);

            Rectangle previewShapeRectangle = new Rectangle
            {
                Width = 200,
                Height = 200,
                Stroke = Brushes.Black,
                StrokeThickness = 1,
                Fill = Brushes.White
            };
            Canvas.SetLeft(previewShapeRectangle, (RectangleCanvas.Width - previewShapeRectangle.Width) / 2);
            Canvas.SetTop(previewShapeRectangle, Canvas.GetTop(edit1Button) + edit1Button.Height + 10);
            RectangleCanvas.Children.Add(previewShapeRectangle);

            Canvas previewShapeCanvas = RenderRebarShape(shiftedPoints, shiftedTextPoints, shiftedArcs, shiftedAnglePoints,
                                                        previewShapeRectangle.Width, previewShapeRectangle.Height,
                                                        drawingScaleFactor, drawingOffsetX, drawingOffsetY);
            Canvas.SetLeft(previewShapeCanvas, Canvas.GetLeft(previewShapeRectangle));
            Canvas.SetTop(previewShapeCanvas, Canvas.GetTop(previewShapeRectangle));
            RectangleCanvas.Children.Add(previewShapeCanvas);

            Button deleteButton = new Button
            {
                Content = "削除",
                Width = 100,
                Height = 40,
                Background = Brushes.White,
                BorderBrush = Brushes.Gray,
                BorderThickness = new Thickness(1)
            };
            Canvas.SetLeft(deleteButton, (RectangleCanvas.Width - deleteButton.Width) / 2);
            Canvas.SetTop(deleteButton, Canvas.GetTop(previewShapeRectangle) + previewShapeRectangle.Height + 10);
            RectangleCanvas.Children.Add(deleteButton);

            deleteButton.Click += (sender, args) =>
            {
                int globalIndex = selectedRowIndex;
                if (globalIndex < 0 || globalIndex >= rebarDataList.Count) return;

                // Hiển thị Yes/No/Cancel để phân biệt rõ "không xóa"
                var result = MessageBox.Show(
                    "この行を削除しますか？\r\n\r\n" +
                    "Yes：削除して番号に並び替える",
                    "確認",
                    MessageBoxButton.YesNoCancel,
                    MessageBoxImage.Question,
                    MessageBoxResult.Cancel // mặc định trỏ vào Cancel cho an toàn
                );

                if (result == MessageBoxResult.Yes)
                {
                    // Xóa + renumber
                    RemoveRowAndUpdateUI(globalIndex, renumber: true);
                }
                else if (result == MessageBoxResult.No)
                {
                    // Xóa nhưng KHÔNG renumber
                    RemoveRowAndUpdateUI(globalIndex, renumber: false);
                }
                else
                {
                    // result == Cancel hoặc None (đóng bằng ✕) → KHÔNG xóa
                    return;
                }
            };

            edit1Button.Click += (senderEdit, eventArgs) =>
            {
                Window editWindow = new Window
                {
                    Title = "Edit Rebar",
                    Width = 400,
                    Height = 230,
                    WindowStartupLocation = WindowStartupLocation.CenterScreen,
                    Content = new AddRebarControl(this, currentData),
                    ResizeMode = ResizeMode.NoResize
                };
                editWindow.ShowDialog();

                if (editWindow.DialogResult == true)
                {
                    UpdateCanvasBasedOnMode((AddRebarControl)editWindow.Content, ((AddRebarControl)editWindow.Content).LevelBendControl);
                }
            };
        }
        private void AnimateButtonWidth(Button button, double targetWidth)
        {
            DoubleAnimation widthAnimation = new DoubleAnimation
            {
                To = targetWidth,
                Duration = TimeSpan.FromSeconds(0.1),
                EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseInOut }
            };
            button.BeginAnimation(FrameworkElement.WidthProperty, widthAnimation);
        }
        private void AnimateBorderColor(Button button, Color targetColor)
        {
            ColorAnimation colorAnimation = new ColorAnimation
            {
                To = targetColor,
                Duration = TimeSpan.FromSeconds(0.1),
                EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseInOut }
            };
            button.BorderBrush = new SolidColorBrush((Color)button.BorderBrush.GetValue(SolidColorBrush.ColorProperty));
            button.BorderBrush.BeginAnimation(SolidColorBrush.ColorProperty, colorAnimation);
        }
        private void AnimateBorderThickness(Button button, Thickness targetThickness)
        {
            ThicknessAnimation thicknessAnimation = new ThicknessAnimation
            {
                To = targetThickness,
                Duration = TimeSpan.FromSeconds(0.1),
                EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseInOut }
            };
            button.BeginAnimation(Control.BorderThicknessProperty, thicknessAnimation);
        }
        private void AnimateRectangleBorderColor(Color targetColor)
        {
            ColorAnimation colorAnimation = new ColorAnimation
            {
                To = targetColor,
                Duration = TimeSpan.FromSeconds(0.1),
                EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseInOut }
            };
            MyRectangle.Stroke = new SolidColorBrush((Color)MyRectangle.Stroke.GetValue(SolidColorBrush.ColorProperty));
            MyRectangle.Stroke.BeginAnimation(SolidColorBrush.ColorProperty, colorAnimation);
        }
        //end bảng điều khiển
        // Thêm hàm xử lý TextChanged để cập nhật giá trị trong a4Border
        private void TextBlock_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ClickCount == 2) // Kiểm tra double-click
            {
                TextBlock textBlock = sender as TextBlock;
                if (textBlock == null) return;

                // Lấy parent (có thể là Border hoặc StackPanel)
                FrameworkElement parent = textBlock.Parent as FrameworkElement;
                if (parent == null) return;

                // Tạo TextBox với giá trị hiện tại của TextBlock
                TextBox textBox = new TextBox
                {
                    Text = textBlock.Text,
                    FontSize = textBlock.FontSize,
                    MinWidth = textBlock.ActualWidth > 0 ? textBlock.ActualWidth : 50, // Đảm bảo chiều rộng tối thiểu
                    MinHeight = textBlock.ActualHeight > 0 ? textBlock.ActualHeight : 20, // Đảm bảo chiều cao tối thiểu
                    HorizontalAlignment = textBlock.HorizontalAlignment,
                    VerticalAlignment = textBlock.VerticalAlignment,
                    Margin = textBlock.Margin
                };

                if (parent is Border border)
                {
                    // Thay thế TextBlock bằng TextBox trong Border
                    border.Child = textBox;
                }
                else if (parent is Panel panel)
                {
                    // Thay thế TextBlock bằng TextBox trong Panel (StackPanel hoặc Grid)
                    int index = panel.Children.IndexOf(textBlock);
                    if (index >= 0) // Kiểm tra index hợp lệ
                    {
                        panel.Children.RemoveAt(index);
                        panel.Children.Insert(index, textBox);
                    }
                    else
                    {
                        return; // Nếu index không hợp lệ, thoát
                    }
                }
                else
                {
                    return; // Không hỗ trợ parent khác
                }

                // Focus vào TextBox để người dùng có thể chỉnh sửa ngay
                textBox.Focus();
                textBox.SelectAll();

                // Xử lý khi người dùng hoàn tất chỉnh sửa
                textBox.LostFocus += (s, ev) =>
                {
                    SwitchToTextBlock(parent, textBox, textBlock);
                };
                textBox.KeyDown += (s, ev) =>
                {
                    if (ev.Key == Key.Enter)
                    {
                        SwitchToTextBlock(parent, textBox, textBlock);
                    }
                };

                e.Handled = true;
            }
        }
        private void SwitchToTextBlock(FrameworkElement parent, TextBox textBox, TextBlock textBlock)
        {
            if (textBox != null)
            {
                // Cập nhật giá trị từ TextBox vào TextBlock
                textBlock.Text = textBox.Text;

                // Cập nhật giá trị mới vào _trackedKakoucho.Value.Metadata
                if (_trackedKakoucho != null)
                {
                    string name = textBlock.Name;
                    var metadata = _trackedKakoucho.Value.KakouMetadata;

                    switch (name)
                    {
                        case "lblProjectName":
                            metadata.ProjectName = textBox.Text;
                            break;
                        case "lblLocation":
                            metadata.Location = textBox.Text;
                            break;
                        case "lblCompany":
                            metadata.Company = textBox.Text;
                            break;
                        case "lblRebarManufacturer":
                            metadata.RebarManufacturer = textBox.Text;
                            break;
                        case "lblRebarMEMO":
                            metadata.RebarMemo = textBox.Text;
                            break;
                        case "lblCreationDate":
                            metadata.CreationDate = textBox.Text;
                            break;
                        case "lblTransportDate":
                            metadata.TransportDate = textBox.Text;
                            break;
                    }
                }

                if (parent is Border border)
                {
                    border.Child = textBlock;
                }
                else if (parent is Panel panel)
                {
                    int index = panel.Children.IndexOf(textBox);
                    if (index >= 0) // Kiểm tra index hợp lệ
                    {
                        panel.Children.RemoveAt(index);
                        panel.Children.Insert(index, textBlock);
                    }
                }

                // Gọi lại DisplayEfColumn để cập nhật cột bên phải
                DisplayEfColumn();
            }
        }
        // Hàm xử lý sự kiện MouseWheel
        private void A4Border_MouseWheel(object sender, MouseWheelEventArgs e)
        {
            if (Keyboard.Modifiers == ModifierKeys.Control)
            {
                if (e.Delta > 0)
                {
                    zoomFactor += ZoomStep; // Phóng to
                }
                else
                {
                    zoomFactor -= ZoomStep; // Thu nhỏ
                }

                zoomFactor = Math.Max(MinZoom, Math.Min(MaxZoom, zoomFactor));
                A4ScaleTransform.ScaleX = zoomFactor;
                A4ScaleTransform.ScaleY = zoomFactor;

                e.Handled = true; // Ngăn sự kiện truyền tiếp
            }
        }
        public void LoadData()
        {
            try
            {
                // Lấy filter từ thiết lập trong project
                var filterType = currentProjectData.Bvbs.Revitfilter;
                var ManualInputType = currentProjectData.Bvbs.ManualInput;
                // Gọi hàm GetRebarData với filter được truyền vào
                var data = RevitUtils.GetRebarData(_uidoc, _doc, _doc.ActiveView, filterType, out List<ElementId> rebarIDs, out List<string> typeNames, out List<List<ElementId>> groupedRebarIDs);

                // Gọi tiếp GetRebarDataPoints
                var (rebarDataPoints, checkUMA, checkUMAOppositeDirection, checkUMARightLegAtFront) = RevitUtils.GetRebarDataPoints(_doc, rebarIDs);

                if (data == null || data.Count == 0)
                {
                    MessageBox.Show("フィルターに一致する適切な鉄筋データがあることを確認してください。", "お知らせ", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                for (int i = 0; i < rebarDataPoints.Count; i++)
                {
                    string rebarDataPoint = rebarDataPoints[i];
                    string typeName = typeNames[i];
                    List<ElementId> RebarIDs = groupedRebarIDs[i];
                    // Truyền chuỗi BVBS từ data[i] vào RebarData
                    string bvbsString = data[i];

                    string lAndW = StringUtils.ExtractValue(data[i], "@G", "@w0");

                    // Kiểm tra nếu là isUMA, chỉ xử lý dữ liệu cần thiết
                    bool isUMA = checkUMA[i];
                    bool isUMAOppositeDirection = checkUMAOppositeDirection[i];
                    bool RightLegAtBehind = checkUMARightLegAtFront[i];

                    // Trích xuất LevelValues và BendValues từ l_and_w
                    List<double> LevelValues = new List<double>();
                    List<double> BendValues = new List<double>();
                    var lAndWParts = lAndW.Split('@').Where(s => !string.IsNullOrEmpty(s)).ToList();
                    for (int j = 0; j < lAndWParts.Count; j++)
                    {
                        if (lAndWParts[j].StartsWith("l"))
                        {
                            if (double.TryParse(lAndWParts[j].Substring(1), out double length))
                            {
                                LevelValues.Add(length);
                            }
                        }
                        else if (lAndWParts[j].StartsWith("w"))
                        {
                            if (double.TryParse(lAndWParts[j].Substring(1), out double angle))
                            {
                                BendValues.Add(angle);
                            }
                        }
                    }
                    // Trích xuất đường kính và pin từ chuỗi BVBS
                    double diameter = 16; // Mặc định, cần trích xuất thực tế
                    double pin = 0; // Mặc định, cần trích xuất thực tế
                    int quantity = 1; // Giá trị mặc định nếu không tìm được
                    string diameterStr = StringUtils.ExtractValue(bvbsString, "@d", "@g");
                    if (double.TryParse(diameterStr, out double parsedDiameter))
                    {
                        diameter = parsedDiameter;
                    }
                    string pinStr = StringUtils.ExtractValue(bvbsString, "@s", "@v");
                    if (double.TryParse(pinStr, out double parsedPin))
                    {
                        pin = parsedPin;
                    }
                    string quantityStr = StringUtils.ExtractValue(bvbsString, "@n", "@e");
                    if (int.TryParse(quantityStr, out int parsedQuantity))
                    {
                        quantity = parsedQuantity;
                    }
                    var (newPointsStr, totalRebarLength) = RevitUtils.manualExtractor(LevelValues, BendValues, diameter, pin, ManualInputType);

                    string pointsStr = newPointsStr.FirstOrDefault() ?? rebarDataPoints[i]; // Fallback về điểm gốc nếu lỗi

                    // Tạo lại chuỗi BVBS mới để đồng bộ mã QR
                    string material = RevitUtils.GetMaterial(diameter); // Lấy từ hàm có sẵn
                    List<string> newLAndWParts = new List<string>();
                    for (int j = 0; j < LevelValues.Count; j++)
                    {
                        newLAndWParts.Add($"l{(int)Math.Round(LevelValues[j])}");
                        if (j < BendValues.Count)
                        {
                            newLAndWParts.Add($"w{(int)BendValues[j]}");
                        }
                    }
                    string newLAndW = string.Join("@", newLAndWParts);

                    // Đoạn build BVBS trong LoadData:
                    string newBvbsString =
                        $"BF2D@Hj@r@i{typeName}" +     // ✅ chèn @i{typeName}
                        $"@p{i + 1}" +
                        $"@l{(int)totalRebarLength}" +
                        $"@n{quantity}" +
                        $"@e{RevitUtils.CalculateWeight(quantity, totalRebarLength, diameter):F2}" +
                        $"@d{(int)diameter}" +
                        $"@g{material}" +
                        $"@s{(pin == 0 ? "" : pin.ToString())}" +
                        "@v@a" +
                        $"@G{newLAndW}@w0@C";

                    int ip = RevitUtils.CalculateIP(newBvbsString);
                    newBvbsString += $"{ip}@";

                    // Chuyển đổi chuỗi điểm 2D thành danh sách các đối tượng Point2D (double)
                    var points = PointProcessor.TransformedPointsWithMargin(pointsStr);

                    List<Point2D> shiftedPoints = points
                    .Select(p => new Point2D(45 + p.X, 22.5 + p.Y))
                    .ToList();

                    if (isUMA)
                    {
                        List<int> UMA_listL = Regex.Matches(lAndW, @"l(\d+)")
                       .Cast<Match>()
                       .Select(m => int.Parse(m.Groups[1].Value))
                       .ToList();
                        List<Point2D> UMA_shiftedText = new List<Point2D>
                        {
                            isUMAOppositeDirection ? new Point2D(128, 72) : new Point2D(130, 75),
                            new Point2D(135, 40),
                            new Point2D(100, 8),
                            isUMAOppositeDirection ? new Point2D(45, 40) : new Point2D(40, 37),
                            new Point2D(70, 70)
                        };
                        List<shiftedTextPoint> UMA_shiftedTextPoints = new List<shiftedTextPoint>();
                        for (int n = 0; n < UMA_listL.Count; n++)
                        {
                            UMA_shiftedTextPoints.Add(new shiftedTextPoint
                            {
                                X = UMA_shiftedText[n].X,
                                Y = UMA_shiftedText[n].Y,
                                Text = UMA_listL[n].ToString(), // Gán giá trị từ listL vào Text
                            });
                        }

                        // Thêm shiftedPoints vào rebarDataList mà không cần xử lý các dữ liệu khác
                        rebarDataList.Add(new RebarData(newBvbsString, shiftedPoints, UMA_shiftedTextPoints, new List<PointCollection>(), new List<shiftedAnglePoint>(), newBvbsString, rebarDataPoint, typeName, RebarIDs));
                    }
                    else
                    {
                        var (insideLines, outsideLines) = RebarProcessor.ExtractLinesFromPoints(points);

                        var (listText, listL, listW) = RebarProcessor.ProcessText(insideLines, outsideLines, newLAndW);

                        var (newAngleArcs, listAngle, newListW) = AngleProcessor.ExtractAngleLines(insideLines, outsideLines, listW);

                        List<Point2D> shiftedText = listText
                            .Select(p => new Point2D(45 + p.X, 22.5 + p.Y))
                            .ToList();

                        List<Point2D> shiftedAngle = listAngle
                            .Select(p => new Point2D(45 + p.X, 22.5 + p.Y))
                            .ToList();

                        List<PointCollection> shiftedArcs = new List<PointCollection>();
                        foreach (var arc in newAngleArcs)
                        {
                            PointCollection shifted_arc = new PointCollection(arc.Select(p => new System.Windows.Point(45 + p.X, 22.5 + p.Y)));
                            shiftedArcs.Add(shifted_arc);
                        }

                        List<shiftedTextPoint> shiftedTextPoints = new List<shiftedTextPoint>();
                        for (int n = 0; n < listL.Count; n++)
                        {
                            shiftedTextPoints.Add(new shiftedTextPoint
                            {
                                X = shiftedText[n].X,
                                Y = shiftedText[n].Y,
                                Text = listL[n].ToString()
                            });
                        }

                        List<shiftedAnglePoint> shiftedAnglePoints = new List<shiftedAnglePoint>();
                        for (int w = 0; w < newListW.Count; w++)
                        {
                            shiftedAnglePoints.Add(new shiftedAnglePoint
                            {
                                X = shiftedAngle[w].X,
                                Y = shiftedAngle[w].Y,
                                w = newListW[w].ToString(),
                                Text = (180 - Math.Abs(newListW[w])).ToString(),
                                X_ = "0",
                                Y_ = "0"
                            });
                        }
                        rebarDataList.Add(
                            new RebarData(newBvbsString, shiftedPoints, shiftedTextPoints, shiftedArcs, shiftedAnglePoints,
                                          newBvbsString, rebarDataPoint, typeName, RebarIDs)  // ✅ truyền typeName
                        );
                    }
                }

                if (rebarDataList.Count == 0)
                {
                    MessageBox.Show("Dữ liệu cốt thép không hợp lệ hoặc không thể phân tích.", "Lỗi", MessageBoxButton.OK, MessageBoxImage.Error);
                    return;
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Đã xảy ra lỗi khi tải dữ liệu: {ex.Message}", "Lỗi", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            DisplayData();
            DisplayEfColumn(); // Đảm bảo cột エフ được cập nhật đồng bộ
        }
        public void DisplayData()
        {
            // Xóa các hàng cũ trong dataTableGrid
            dataTableGrid.Children.Clear();
            dataTableGrid.RowDefinitions.Clear();

            var pagedData = rebarDataList.Skip((currentPage - 1) * itemsPerPage).Take(itemsPerPage).ToList();

            // Thêm hàng tiêu đề
            dataTableGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(30) });
            string[] headers = { "番号", "直径", "切寸", "数量", "定尺", "鋼種", "加工図", "ピン", "重量" };
            for (int col = 0; col < headers.Length; col++)
            {
                Border cellBorder = new Border
                {
                    BorderBrush = Brushes.Black,
                    BorderThickness = new Thickness(0.5),
                    Background = Brushes.LightGray
                };
                TextBlock headerText = new TextBlock
                {
                    Text = headers[col],
                    FontSize = 20,
                    FontWeight = FontWeights.Bold,
                    HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                };
                cellBorder.Child = headerText;
                Grid.SetRow(cellBorder, 0);
                Grid.SetColumn(cellBorder, col);
                dataTableGrid.Children.Add(cellBorder);
            }

            // Thêm các hàng dữ liệu
            for (int row = 0; row < pagedData.Count; row++)
            {
                dataTableGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(73.15) });
                var item = pagedData[row];

                // Tạo Border bao quanh toàn bộ hàng
                Border rowBorder = new Border
                {
                    BorderBrush = Brushes.Transparent, // Ban đầu không có viền
                    BorderThickness = new Thickness(2),
                    Margin = new Thickness(1),
                    Background = Brushes.Transparent, // Đảm bảo không che khuất nội dung
                };
                Grid.SetRow(rowBorder, row + 1);
                Grid.SetColumnSpan(rowBorder, 9); // Bao trùm toàn bộ cột của hàng
                dataTableGrid.Children.Add(rowBorder);

                // Sử dụng PreviewMouseLeftButtonDown để bắt sự kiện trước các phần tử con
                rowBorder.PreviewMouseLeftButtonDown += (s, e) =>
                {

                    // hiệu ứng viền xanh buttonC
                    if (isGreenSelectMode == true)
                    {

                        if (is複製して編集 == true)
                        {
                            //is複製して編集 = true;
                            if (rowBorder.BorderBrush is SolidColorBrush brush && brush.Color == Colors.RoyalBlue)
                            {
                                // Nếu đã có viền hồng, không làm gì và đánh dấu sự kiện đã được xử lý
                                e.Handled = true;
                                return;
                            }
                            if (is複製して編集 == false)
                            {
                                e.Handled = true;
                                return;
                            }
                            // Xóa viền cũ nếu có
                            if (selectedRowBorder != null && selectedRowBorder.BorderBrush is SolidColorBrush oldBrush && oldBrush.Color == Colors.Red)
                            {
                                selectedRowBorder.BorderBrush = Brushes.Transparent;
                                selectedRowBorder.BorderThickness = new Thickness(0);
                                selectedRowBorder.ClearValue(Border.BorderBrushProperty);
                            }

                            // Gán viền cam cho dòng đang chọn
                            rowBorder.BorderBrush = Brushes.Red;
                            rowBorder.BorderThickness = new Thickness(3);

                            selectedRowBorder = rowBorder;

                            // Xóa mũi tên cũ nếu có
                            ArrowCanvas.Children.Clear();
                            // Tính tọa độ của rowBorder trên màn hình
                            Point relativePosition = rowBorder.TransformToAncestor(MainGrid).Transform(new Point(0, 0));

                            // Tạo mũi tên màu hồng
                            Polygon arrow = new Polygon
                            {
                                Fill = Brushes.RoyalBlue,
                                Points = new PointCollection
                            {
                                new Point(0, 20),    // đầu mũi tên
                                new Point(15, 10),
                                new Point(15, 30)
                            },
                                Width = 15,
                                Height = 40,
                                Cursor = Cursors.Hand,
                                Tag = (currentPage - 1) * itemsPerPage + pagedData.IndexOf(item)
                            };

                            arrow.MouseLeftButtonDown += Arrow_MouseLeftButtonDown;

                            // Đặt vị trí mũi tên
                            Canvas.SetLeft(arrow, relativePosition.X - 22); // Nằm ngoài bên trái
                            Canvas.SetTop(arrow, relativePosition.Y + 8);   // Căn giữa hàng

                            // Thêm vào canvas
                            ArrowCanvas.Children.Add(arrow);

                            // Cập nhật selectedRowIndex
                            selectedRowIndex = (int)arrow.Tag;

                            // Chuyển trang EF nếu cần
                            int targetEfPage1 = (selectedRowIndex / efItemsPerPage) + 1;
                            if (currentEfPage != targetEfPage1)
                            {
                                currentEfPage = targetEfPage1;
                            }

                            // Hiển thị bảng EF tương ứng
                            DisplayEfColumn();

                            e.Handled = true;
                            return;
                        }

                    }

                    // Nếu click vào cùng hàng đã chọn, không làm gì
                    if (selectedRowBorder == rowBorder)
                    {
                        e.Handled = true;
                        return;
                    }
                    // Xóa hiệu ứng của hàng trước đó nếu có
                    if (selectedRowBorder != null)
                    {
                        selectedRowBorder.BorderBrush = Brushes.Transparent;
                        selectedRowBorder.BorderThickness = new Thickness(0); // Đặt lại độ dày viền
                        selectedRowBorder.ClearValue(Border.BorderBrushProperty);
                    }
                    if (lastClickedButton != ButtonB)
                    {
                        // Nếu trước đó là nút khác → thu nút đó lại
                        if (lastClickedButton != null)
                        {
                            AnimateButtonWidth(lastClickedButton, OriginalWidth);
                            AnimateBorderColor(lastClickedButton, OriginalButtonBorderColor);
                            AnimateBorderThickness(lastClickedButton, OriginalBorderThickness);
                        }

                        // Kéo dài ButtonB
                        AnimateButtonWidth(ButtonB, ExtendedWidth);
                        AnimateBorderColor(ButtonB, ConnectedColor);
                        AnimateBorderThickness(ButtonB, ConnectedBorderThickness);
                        AnimateRectangleBorderColor(ConnectedColor);
                        lastClickedButton = ButtonB;
                    }
                    // Áp dụng hiệu ứng viền tĩnh cho hàng được chọn
                    rowBorder.BorderBrush = Brushes.Red; // Viền đỏ tĩnh
                    rowBorder.BorderThickness = new Thickness(3); // Độ dày viền

                    // Cập nhật hàng được chọn
                    selectedRowBorder = rowBorder;

                    // Lưu chỉ số của hàng được chọn
                    selectedRowIndex = (currentPage - 1) * itemsPerPage + pagedData.IndexOf(item);

                    // Tính toán trang tương ứng trong bảng エフ
                    int targetEfPage = (selectedRowIndex / efItemsPerPage) + 1;

                    if (currentEfPage != targetEfPage)
                    {
                        currentEfPage = targetEfPage;
                        DisplayEfColumn(); // Chuyển đến trang tương ứng
                    }
                    else
                    {
                        DisplayEfColumn(); // Cập nhật lại bảng エフ để áp dụng viền đỏ
                    }

                    // Đặt trạng thái thành "Edit"
                    currentMode = "Edit";

                    // Xóa nội dung hiện tại của RectangleCanvas
                    RectangleCanvas.Children.Clear();

                    // Tạo nút "編集1" và thêm vào RectangleCanvas
                    Button edit1Button = new Button
                    {
                        Content = "修正",
                        Width = 100,
                        Height = 40,
                        Background = Brushes.White,
                        BorderBrush = Brushes.Gray,
                        BorderThickness = new Thickness(1)
                    };
                    Canvas.SetLeft(edit1Button, (RectangleCanvas.Width - edit1Button.Width) / 2);
                    Canvas.SetTop(edit1Button, 50);
                    RectangleCanvas.Children.Add(edit1Button);

                    // Tạo hình vuông chứa 加工図
                    Rectangle previewShapeRectangle = new Rectangle
                    {
                        Width = 200,
                        Height = 200,
                        Stroke = Brushes.Black,
                        StrokeThickness = 1,
                        Fill = Brushes.White
                    };
                    Canvas.SetLeft(previewShapeRectangle, (RectangleCanvas.Width - previewShapeRectangle.Width) / 2);
                    Canvas.SetTop(previewShapeRectangle, Canvas.GetTop(edit1Button) + edit1Button.Height + 10);
                    RectangleCanvas.Children.Add(previewShapeRectangle);

                    // Tạo Canvas để vẽ hình 加工図
                    Canvas previewShapeCanvas = new Canvas
                    {
                        Width = previewShapeRectangle.Width,
                        Height = previewShapeRectangle.Height,
                        ClipToBounds = true
                    };

                    // Vẽ Polyline của 加工図
                    Polygon previewPolygon = new Polygon
                    {
                        Points = new PointCollection(item.PolylinePoints.Select(p => new Point((p.X * drawingScaleFactor) + drawingOffsetX, (p.Y * drawingScaleFactor) + drawingOffsetY))),
                        Stroke = Brushes.Black,
                        StrokeThickness = Math.Max(1.0 * drawingScaleFactor, 1.0),
                        Fill = Brushes.Black
                    };
                    previewShapeCanvas.Children.Add(previewPolygon);

                    // Vẽ các TextBlock từ ShiftedTextPoints
                    ItemsControl previewTextItems = new ItemsControl
                    {
                        ItemsSource = item.ShiftedTextPoints.Select(t => new { Text = t.Text, X = (t.X * drawingScaleFactor) + drawingOffsetX, Y = (t.Y * drawingScaleFactor) + drawingOffsetY })
                    };
                    previewTextItems.ItemsPanel = new ItemsPanelTemplate(new FrameworkElementFactory(typeof(Canvas)));
                    DataTemplate previewTextTemplate = new DataTemplate();
                    FrameworkElementFactory previewTextCanvasFactory = new FrameworkElementFactory(typeof(Canvas));
                    FrameworkElementFactory previewTextBlockFactory = new FrameworkElementFactory(typeof(TextBlock));
                    previewTextBlockFactory.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding("Text"));
                    previewTextBlockFactory.SetBinding(Canvas.LeftProperty, new System.Windows.Data.Binding("X"));
                    previewTextBlockFactory.SetBinding(Canvas.TopProperty, new System.Windows.Data.Binding("Y"));
                    previewTextBlockFactory.SetValue(TextBlock.ForegroundProperty, Brushes.Black);
                    previewTextBlockFactory.SetValue(TextBlock.FontSizeProperty, Math.Max(12.0 * drawingScaleFactor, 1.0));
                    previewTextCanvasFactory.AppendChild(previewTextBlockFactory);
                    previewTextTemplate.VisualTree = previewTextCanvasFactory;
                    previewTextItems.ItemTemplate = previewTextTemplate;
                    previewShapeCanvas.Children.Add(previewTextItems);

                    // Lọc các góc đặc biệt (90, 0, 180) trước khi vẽ trong preview
                    var specialAngles = new List<int> { -90, 90, 0, 180, -180, 45, -45 };
                    var filteredAnglePoints = item.ShiftedAnglePoints
                        .Select((a, index) => new { Angle = a, Index = index })
                        .Where(x => !specialAngles.Contains(int.Parse(x.Angle.Text)))
                        .ToList();

                    // Vẽ các cung tròn chỉ cho các góc không phải 90, 0, 180
                    ItemsControl previewArcItems = new ItemsControl
                    {
                        ItemsSource = filteredAnglePoints
                            .Where(x => x.Index < item.ShiftedArcs.Count)
                            .Select(x => new PointCollection(item.ShiftedArcs[x.Index].Select(p => new Point((p.X * drawingScaleFactor) + drawingOffsetX, (p.Y * drawingScaleFactor) + drawingOffsetY))))
                    };
                    previewArcItems.ItemsPanel = new ItemsPanelTemplate(new FrameworkElementFactory(typeof(Canvas)));
                    DataTemplate previewArcTemplate = new DataTemplate();
                    FrameworkElementFactory previewPolylineFactory = new FrameworkElementFactory(typeof(Polyline));
                    previewPolylineFactory.SetBinding(Polyline.PointsProperty, new System.Windows.Data.Binding());
                    previewPolylineFactory.SetValue(Polyline.StrokeProperty, Brushes.Red);
                    previewPolylineFactory.SetValue(Polyline.StrokeThicknessProperty, Math.Max(1.0 * drawingScaleFactor, 1.0));
                    previewArcTemplate.VisualTree = previewPolylineFactory;
                    previewArcItems.ItemTemplate = previewArcTemplate;
                    previewShapeCanvas.Children.Add(previewArcItems);

                    // Vẽ các góc chỉ cho các góc không phải 90, 0, 180
                    ItemsControl previewAngleItems = new ItemsControl
                    {
                        ItemsSource = filteredAnglePoints.Select(x => new { Text = x.Angle.Text, X = ((x.Angle.X + TryParseDouble(x.Angle.X_)) * drawingScaleFactor) + drawingOffsetX, Y = ((x.Angle.Y + TryParseDouble(x.Angle.Y_)) * drawingScaleFactor) + drawingOffsetY })
                    };
                    previewAngleItems.ItemsPanel = new ItemsPanelTemplate(new FrameworkElementFactory(typeof(Canvas)));
                    DataTemplate previewAngleTemplate = new DataTemplate();
                    FrameworkElementFactory previewAngleCanvasFactory = new FrameworkElementFactory(typeof(Canvas));
                    FrameworkElementFactory previewAngleTextBlockFactory = new FrameworkElementFactory(typeof(TextBlock));
                    previewAngleTextBlockFactory.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding("Text"));
                    previewAngleTextBlockFactory.SetBinding(Canvas.LeftProperty, new System.Windows.Data.Binding("X"));
                    previewAngleTextBlockFactory.SetBinding(Canvas.TopProperty, new System.Windows.Data.Binding("Y"));
                    previewAngleTextBlockFactory.SetValue(TextBlock.ForegroundProperty, Brushes.Red);
                    previewAngleTextBlockFactory.SetValue(TextBlock.FontSizeProperty, Math.Max(8.0 * drawingScaleFactor, 1.0));
                    previewAngleCanvasFactory.AppendChild(previewAngleTextBlockFactory);
                    previewAngleTemplate.VisualTree = previewAngleCanvasFactory;
                    previewAngleItems.ItemTemplate = previewAngleTemplate;
                    previewShapeCanvas.Children.Add(previewAngleItems);

                    // Đặt Canvas vào vị trí trong hình vuông
                    Canvas.SetLeft(previewShapeCanvas, Canvas.GetLeft(previewShapeRectangle));
                    Canvas.SetTop(previewShapeCanvas, Canvas.GetTop(previewShapeRectangle));
                    RectangleCanvas.Children.Add(previewShapeCanvas);

                    // Tạo nút "Delete" và thêm vào RectangleCanvas
                    Button deleteButton = new Button
                    {
                        Content = "削除",
                        Width = 100,
                        Height = 40,
                        Background = Brushes.White,
                        BorderBrush = Brushes.Gray,
                        BorderThickness = new Thickness(1)
                    };
                    Canvas.SetLeft(deleteButton, (RectangleCanvas.Width - deleteButton.Width) / 2);
                    Canvas.SetTop(deleteButton, Canvas.GetTop(previewShapeRectangle) + previewShapeRectangle.Height + 10);
                    RectangleCanvas.Children.Add(deleteButton);

                    // Xử lý sự kiện nhấn nút "編集1"
                    edit1Button.Click += (senderEdit, eventArgs) =>
                    {
                        RebarData editData = new RebarData
                        {
                            Diameter = item.直径,
                            SteelType = item.鋼種,
                            Quantity = item.数量,
                            Pin = item.ピン,

                            Level = (item.ShiftedTextPoints?.Count ?? 0).ToString(),
                            TypeName = item.TypeName ?? string.Empty,

                            LevelValues = item.ShiftedTextPoints?
                                .Select(txt => txt?.Text)
                                .Where(textVal => !string.IsNullOrEmpty(textVal))
                                .ToList()
                                ?? new List<string>(),

                            BendValues = item.ShiftedAnglePoints?
                                .Select(ang => ang?.w)
                                .Where(wVal => !string.IsNullOrEmpty(wVal))
                                .ToList()
                                ?? new List<string>(),

                            X_Values = item.ShiftedAnglePoints?
                                .Select(ang => ang?.X_)
                                .Where(xVal => !string.IsNullOrEmpty(xVal))
                                .ToList()
                                ?? new List<string>(),

                            Y_Values = item.ShiftedAnglePoints?
                                .Select(ang => ang?.Y_)
                                .Where(yVal => !string.IsNullOrEmpty(yVal))
                                .ToList()
                                ?? new List<string>(),

                            RebarIds = item.RebarIds?.ToList() ?? new List<Autodesk.Revit.DB.ElementId>()
                        };

                        var editWindow = new Window
                        {
                            Title = "Edit Rebar",
                            Width = 400,
                            Height = 230,
                            WindowStartupLocation = WindowStartupLocation.CenterScreen,
                            Content = new AddRebarControl(this, editData),
                            ResizeMode = ResizeMode.NoResize
                        };
                        editWindow.ShowDialog();

                        if (editWindow.DialogResult == true)
                        {
                            UpdateCanvasBasedOnMode(
                                (AddRebarControl)editWindow.Content,
                                ((AddRebarControl)editWindow.Content).LevelBendControl);
                        }
                    };

                    // Xử lý sự kiện nhấn nút Delete
                    deleteButton.Click += (sender, args) =>
                    {
                        int globalIndex = selectedRowIndex;
                        if (globalIndex < 0 || globalIndex >= rebarDataList.Count) return;

                        // Hiển thị Yes/No/Cancel để phân biệt rõ "không xóa"
                        var result = MessageBox.Show(
                            "この行を削除しますか？\r\n\r\n" +
                            "Yes：削除して番号に並び替える",
                            "確認",
                            MessageBoxButton.YesNoCancel,
                            MessageBoxImage.Question,
                            MessageBoxResult.Cancel // mặc định trỏ vào Cancel cho an toàn
                        );

                        if (result == MessageBoxResult.Yes)
                        {
                            // Xóa + renumber
                            RemoveRowAndUpdateUI(globalIndex, renumber: true);
                        }
                        else if (result == MessageBoxResult.No)
                        {
                            // Xóa nhưng KHÔNG renumber
                            RemoveRowAndUpdateUI(globalIndex, renumber: false);
                        }
                        else
                        {
                            // result == Cancel hoặc None (đóng bằng ✕) → KHÔNG xóa
                            return;
                        }
                    };

                    e.Handled = true;
                };

                // Các cột văn bản
                string[] values = { item.番号, item.直径, item.切寸, item.数量, item.定尺, item.鋼種, "", item.ピン, item.重量 };
                for (int col = 0; col < values.Length; col++)
                {
                    if (col == 6) continue; // Bỏ qua cột 加工図, sẽ xử lý riêng

                    Border cellBorder = new Border
                    {
                        BorderBrush = Brushes.Black,
                        BorderThickness = new Thickness(0.5)
                    };
                    TextBlock cellText = new TextBlock
                    {
                        Text = values[col],
                        FontSize = 20,
                        HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
                        VerticalAlignment = VerticalAlignment.Center
                    };
                    //cellText.MouseLeftButtonDown += TextBlock_MouseLeftButtonDown;
                    cellBorder.Child = cellText;
                    Grid.SetRow(cellBorder, row + 1);
                    Grid.SetColumn(cellBorder, col);
                    dataTableGrid.Children.Add(cellBorder);
                }

                // Cột 加工図 với offset và scale
                Border shapeBorder = new Border
                {
                    BorderBrush = Brushes.Black,
                    BorderThickness = new Thickness(0.5)
                };
                Canvas shapeCanvas = new Canvas { ClipToBounds = true };

                Polygon polygon = new Polygon
                {
                    Points = new PointCollection(item.PolylinePoints.Select(p => new Point((p.X * shapeScaleFactor) + shapeOffsetX, (p.Y * shapeScaleFactor) + shapeOffsetY))),
                    Stroke = Brushes.Black,
                    StrokeThickness = Math.Max(1.0 * shapeScaleFactor, 1.0),
                    Fill = Brushes.Black
                };
                shapeCanvas.Children.Add(polygon);

                ItemsControl textItems = new ItemsControl
                {
                    ItemsSource = item.ShiftedTextPoints.Select(t => new { Text = t.Text, X = (t.X * shapeScaleFactor) + shapeOffsetX, Y = (t.Y * shapeScaleFactor) + shapeOffsetY })
                };
                textItems.ItemsPanel = new ItemsPanelTemplate(new FrameworkElementFactory(typeof(Canvas)));
                DataTemplate textTemplate = new DataTemplate();
                FrameworkElementFactory textCanvasFactory = new FrameworkElementFactory(typeof(Canvas));
                FrameworkElementFactory textBlockFactory = new FrameworkElementFactory(typeof(TextBlock));
                textBlockFactory.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding("Text"));
                textBlockFactory.SetBinding(Canvas.LeftProperty, new System.Windows.Data.Binding("X"));
                textBlockFactory.SetBinding(Canvas.TopProperty, new System.Windows.Data.Binding("Y"));
                textBlockFactory.SetValue(TextBlock.ForegroundProperty, Brushes.Black);
                textBlockFactory.SetValue(TextBlock.FontSizeProperty, Math.Max(12.0 * shapeScaleFactor, 1.0));
                textCanvasFactory.AppendChild(textBlockFactory);
                textTemplate.VisualTree = textCanvasFactory;
                textItems.ItemTemplate = textTemplate;
                shapeCanvas.Children.Add(textItems);

                // Lọc các góc đặc biệt (90, 0, 180) trước khi vẽ trong bảng
                var specialAngles2 = new List<int> { -90, 90, 0, 180, -180, 45, -45 };
                var filteredAnglePoints2 = item.ShiftedAnglePoints
                    .Select((a, index) => new { Angle = a, Index = index })
                    .Where(x => !specialAngles2.Contains(int.Parse(x.Angle.Text)))
                    .ToList();

                // Vẽ các cung tròn chỉ cho các góc không phải 90, 0, 180
                ItemsControl arcItems = new ItemsControl
                {
                    ItemsSource = filteredAnglePoints2
                        .Where(x => x.Index < item.ShiftedArcs.Count)
                        .Select(x => new PointCollection(item.ShiftedArcs[x.Index].Select(p => new Point((p.X * shapeScaleFactor) + shapeOffsetX, (p.Y * shapeScaleFactor) + shapeOffsetY))))
                };
                arcItems.ItemsPanel = new ItemsPanelTemplate(new FrameworkElementFactory(typeof(Canvas)));
                DataTemplate arcTemplate = new DataTemplate();
                FrameworkElementFactory polylineFactory = new FrameworkElementFactory(typeof(Polyline));
                polylineFactory.SetBinding(Polyline.PointsProperty, new System.Windows.Data.Binding());
                polylineFactory.SetValue(Polyline.StrokeProperty, Brushes.Red);
                polylineFactory.SetValue(Polyline.StrokeThicknessProperty, Math.Max(1.0 * shapeScaleFactor, 1.0));
                arcTemplate.VisualTree = polylineFactory;
                arcItems.ItemTemplate = arcTemplate;
                shapeCanvas.Children.Add(arcItems);

                // Vẽ các góc chỉ cho các góc không phải 90, 0, 180
                ItemsControl angleItems = new ItemsControl
                {
                    ItemsSource = filteredAnglePoints2.Select(x => new { Text = x.Angle.Text, X = ((x.Angle.X + TryParseDouble(x.Angle.X_)) * shapeScaleFactor) + shapeOffsetX, Y = ((x.Angle.Y + TryParseDouble(x.Angle.Y_)) * shapeScaleFactor) + shapeOffsetY })
                };
                angleItems.ItemsPanel = new ItemsPanelTemplate(new FrameworkElementFactory(typeof(Canvas)));
                DataTemplate angleTemplate = new DataTemplate();
                FrameworkElementFactory angleCanvasFactory = new FrameworkElementFactory(typeof(Canvas));
                FrameworkElementFactory angleTextBlockFactory = new FrameworkElementFactory(typeof(TextBlock));
                angleTextBlockFactory.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding("Text"));
                angleTextBlockFactory.SetBinding(Canvas.LeftProperty, new System.Windows.Data.Binding("X"));
                angleTextBlockFactory.SetBinding(Canvas.TopProperty, new System.Windows.Data.Binding("Y"));
                angleTextBlockFactory.SetValue(TextBlock.ForegroundProperty, Brushes.Red);
                angleTextBlockFactory.SetValue(TextBlock.FontSizeProperty, Math.Max(8.0 * shapeScaleFactor, 1.0));
                angleCanvasFactory.AppendChild(angleTextBlockFactory);
                angleTemplate.VisualTree = angleCanvasFactory;
                angleItems.ItemTemplate = angleTemplate;
                shapeCanvas.Children.Add(angleItems);

                shapeBorder.Child = shapeCanvas;
                Grid.SetRow(shapeBorder, row + 1);
                Grid.SetColumn(shapeBorder, 6);
                dataTableGrid.Children.Add(shapeBorder);
            }

            // Đưa rowBorder lên trên cùng
            foreach (var child in dataTableGrid.Children.Cast<UIElement>().Where(c => Grid.GetRow(c) > 0 && Grid.GetColumnSpan(c) == 9).ToList())
            {
                dataTableGrid.Children.Remove(child);
                dataTableGrid.Children.Add(child);
            }

            double totalQuantity = pagedData.Sum(item => double.TryParse(item.数量, out double qty) ? qty : 0);
            double totalWeight = pagedData.Sum(item => double.TryParse(item.重量, out double weight) ? weight : 0);

            TotalQuantity.Text = $"{totalQuantity} 本";
            TotalWeight.Text = $"{totalWeight:F2} kg";

            int totalPages = (int)Math.Ceiling((double)rebarDataList.Count / itemsPerPage);
            if (txtPage != null)
            {
                txtPage.Text = $"{currentPage}/{totalPages}";
            }

            prevButton.IsEnabled = currentPage > 1;
            nextButton.IsEnabled = currentPage < totalPages;

            efOffsetX = -5;
            efOffsetY = 30;
            scaleFactor = 1.2;
            DisplayEfColumn();
        }
        private void DisplayEfColumn()
        {
            efColumn1.Items.Clear();
            efColumn2.Items.Clear();

            // Lấy trang EF hiện tại
            var efPagedData = rebarDataList
                .Skip((currentEfPage - 1) * efItemsPerPage)
                .Take(efItemsPerPage)
                .ToList();

            // Chia 2 cột (lẻ/chẵn) theo thứ tự hiện có
            var oddItems = efPagedData.Where((item, index) => index % 2 == 0).ToList();
            var evenItems = efPagedData.Where((item, index) => index % 2 == 1).ToList();

            // ===== CỘT 1 (lẻ) =====
            for (int i = 0; i < oddItems.Count; i++)
            {
                var item = oddItems[i];

                // ✅ Số hiển thị lấy từ item.番号 (ví dụ "No.44")
                int displayNo = 0;
                if (!string.IsNullOrEmpty(item.番号) && item.番号.StartsWith("No."))
                    int.TryParse(item.番号.Substring(3), out displayNo);

                // Nếu vì lý do gì 番号 trống/không chuẩn, fallback về số tính từ vị trí (giữ app ổn định)
                if (displayNo <= 0)
                    displayNo = (currentEfPage - 1) * efItemsPerPage + (i * 2) + 1;

                Border rebarItem = CreateRebarItem(item, displayNo, true);

                // Xác định chỉ số toàn cục của phần tử này trong trang EF hiện tại
                int globalIndex = (currentEfPage - 1) * efItemsPerPage + (i * 2);

                // Viền border cho item đang chọn (giữ logic cũ theo selectedRowIndex)
                if (globalIndex == selectedRowIndex)
                {
                    rebarItem.BorderBrush = Brushes.Red;
                    rebarItem.BorderThickness = new Thickness(3);
                    selectedEfBorder = rebarItem;
                }

                efColumn1.Items.Add(rebarItem);

                // ✅ Highlight hồng nếu nằm trong danh sách đã chọn — so theo 番号 thật
                string noKey = item.番号;
                if (!string.IsNullOrWhiteSpace(noKey) && buttonCSquareRows.Contains(noKey))
                {
                    rebarItem.BorderBrush = Brushes.RoyalBlue;
                    rebarItem.BorderThickness = new Thickness(4);
                }
            }

            // ===== CỘT 2 (chẵn) =====
            for (int i = 0; i < evenItems.Count; i++)
            {
                var item = evenItems[i];

                // ✅ Số hiển thị lấy từ item.番号
                int displayNo = 0;
                if (!string.IsNullOrEmpty(item.番号) && item.番号.StartsWith("No."))
                    int.TryParse(item.番号.Substring(3), out displayNo);

                // Fallback an toàn nếu 番号 rỗng/không chuẩn
                if (displayNo <= 0)
                    displayNo = (currentEfPage - 1) * efItemsPerPage + (i * 2) + 2;

                Border rebarItem = CreateRebarItem(item, displayNo, true);

                // Chỉ số toàn cục của phần tử này (cột chẵn)
                int globalIndex = (currentEfPage - 1) * efItemsPerPage + (i * 2) + 1;

                // Viền border cho item đang chọn
                if (globalIndex == selectedRowIndex)
                {
                    if (globalIndex == selectedRowIndex)
                    {
                        rebarItem.BorderBrush = Brushes.Red;
                        rebarItem.BorderThickness = new Thickness(3);
                        selectedEfBorder = rebarItem;
                    }
                }

                efColumn2.Items.Add(rebarItem);

                // ✅ Highlight hồng theo 番号 thật
                string noKey = item.番号;
                if (!string.IsNullOrWhiteSpace(noKey) && buttonCSquareRows.Contains(noKey))
                {
                    rebarItem.BorderBrush = Brushes.RoyalBlue;
                    rebarItem.BorderThickness = new Thickness(4);
                }
            }
            // Cập nhật trạng thái phân trang EF
            int totalEfPages = (int)Math.Ceiling((double)rebarDataList.Count / efItemsPerPage);
            prevEfButton.IsEnabled = currentEfPage > 1;
            nextEfButton.IsEnabled = currentEfPage < totalEfPages;
        }
        private Border CreateRebarItem(RebarData item, int itemNumber, bool typeNameVisibility = true)
        {
            Canvas shapeCanvas = new Canvas { ClipToBounds = false, Height = 120, Width = 200 };

            shapeCanvas.Children.Clear();  // xóa toàn bộ nội dung cũ

            PointCollection shiftedPoints = new PointCollection();
            foreach (var point in item.PolylinePoints)
            {
                shiftedPoints.Add(new Point((point.X + efOffsetX) * scaleFactor, (point.Y + efOffsetY) * scaleFactor));
            }
            Polygon polygon = new Polygon
            {
                Points = shiftedPoints,
                Stroke = Brushes.Black,
                StrokeThickness = 1 * scaleFactor,
                Fill = Brushes.Black
            };
            shapeCanvas.Children.Add(polygon);

            ItemsControl textItems = new ItemsControl
            {
                ItemsSource = item.ShiftedTextPoints.Select(t => new { Text = t.Text, X = (t.X + efOffsetX) * scaleFactor, Y = (t.Y + efOffsetY) * scaleFactor })
            };
            textItems.ItemsPanel = new ItemsPanelTemplate(new FrameworkElementFactory(typeof(Canvas)));
            DataTemplate textTemplate = new DataTemplate();
            FrameworkElementFactory textCanvasFactory = new FrameworkElementFactory(typeof(Canvas));
            FrameworkElementFactory textBlockFactory = new FrameworkElementFactory(typeof(TextBlock));
            textBlockFactory.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding("Text"));
            textBlockFactory.SetBinding(Canvas.LeftProperty, new System.Windows.Data.Binding("X"));
            textBlockFactory.SetBinding(Canvas.TopProperty, new System.Windows.Data.Binding("Y"));
            textBlockFactory.SetValue(TextBlock.ForegroundProperty, Brushes.Black);
            textBlockFactory.SetValue(TextBlock.FontSizeProperty, 12.0 * scaleFactor);
            textBlockFactory.SetValue(TextBlock.FontFamilyProperty, new FontFamily("Yu Gothic"));
            textCanvasFactory.AppendChild(textBlockFactory);
            textTemplate.VisualTree = textCanvasFactory;
            textItems.ItemTemplate = textTemplate;
            shapeCanvas.Children.Add(textItems);

            // Lọc các góc đặc biệt (90, 0, 180) trước khi vẽ
            var specialAngles = new List<int> { -90, 90, 0, 180, -180, 45, -45 };
            var filteredAnglePoints = item.ShiftedAnglePoints
                .Select((a, index) => new { Angle = a, Index = index })
                .Where(x => !specialAngles.Contains(int.Parse(x.Angle.Text)))
                .ToList();

            // Vẽ các cung tròn chỉ cho các góc không phải 90, 0, 180
            ItemsControl arcItems = new ItemsControl
            {
                ItemsSource = filteredAnglePoints
                    .Where(x => x.Index < item.ShiftedArcs.Count)
                    .Select(x => new PointCollection(item.ShiftedArcs[x.Index].Select(p => new Point((p.X + efOffsetX) * scaleFactor, (p.Y + efOffsetY) * scaleFactor))))
            };
            arcItems.ItemsPanel = new ItemsPanelTemplate(new FrameworkElementFactory(typeof(Canvas)));
            DataTemplate arcTemplate = new DataTemplate();
            FrameworkElementFactory polylineFactory = new FrameworkElementFactory(typeof(Polyline));
            polylineFactory.SetBinding(Polyline.PointsProperty, new System.Windows.Data.Binding());
            polylineFactory.SetValue(Polyline.StrokeProperty, Brushes.Red);
            polylineFactory.SetValue(Polyline.StrokeThicknessProperty, 1.0 * scaleFactor);
            arcTemplate.VisualTree = polylineFactory;
            arcItems.ItemTemplate = arcTemplate;
            shapeCanvas.Children.Add(arcItems);


            // Vẽ các góc chỉ cho các góc không phải 90, 0, 180
            ItemsControl angleItems = new ItemsControl
            {
                ItemsSource = filteredAnglePoints.Select(x => new { Text = x.Angle.Text, X = (x.Angle.X + efOffsetX + TryParseDouble(x.Angle.X_)) * scaleFactor, Y = (x.Angle.Y + efOffsetY + TryParseDouble(x.Angle.Y_)) * scaleFactor })
            };
            angleItems.ItemsPanel = new ItemsPanelTemplate(new FrameworkElementFactory(typeof(Canvas)));
            DataTemplate angleTemplate = new DataTemplate();
            FrameworkElementFactory angleCanvasFactory = new FrameworkElementFactory(typeof(Canvas));
            FrameworkElementFactory angleTextBlockFactory = new FrameworkElementFactory(typeof(TextBlock));
            angleTextBlockFactory.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding("Text"));
            angleTextBlockFactory.SetBinding(Canvas.LeftProperty, new System.Windows.Data.Binding("X"));
            angleTextBlockFactory.SetBinding(Canvas.TopProperty, new System.Windows.Data.Binding("Y"));
            angleTextBlockFactory.SetValue(TextBlock.ForegroundProperty, Brushes.Red);
            angleTextBlockFactory.SetValue(TextBlock.FontSizeProperty, 8.0 * scaleFactor);
            angleTextBlockFactory.SetValue(TextBlock.FontFamilyProperty, new FontFamily("Yu Gothic"));
            angleCanvasFactory.AppendChild(angleTextBlockFactory);
            angleTemplate.VisualTree = angleCanvasFactory;
            angleItems.ItemTemplate = angleTemplate;
            shapeCanvas.Children.Add(angleItems);

            // Tạo Grid chính với kích thước cố định
            Grid containerGrid = new Grid
            {
                Width = 600,
                Height = 250
            };
            containerGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(50) }); // Hàng 0: Tiêu đề
            containerGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(100) }); // Hàng 1: Hình vẽ và thông tin
            containerGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(100) }); // Hàng 2: Ô vuông cố định
            containerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(120) }); // Cột 0: Hình vẽ
            containerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(480) }); // Cột 1: Thông tin và QR

            // Thêm shapeCanvas vào Grid
            Grid.SetRow(shapeCanvas, 1);
            Grid.SetColumn(shapeCanvas, 0);
            containerGrid.Children.Add(shapeCanvas);

            // Hàng 0: Tiêu đề (lblProjectName, lblRebarManufacturer bên trái, lblCompany bên giữa, lblLocation bên phải)
            TextBlock projectNameText = new TextBlock
            {
                Text = lblProjectName.Text, // 某工事名
                FontSize = 16,
                FontFamily = new FontFamily("Yu Gothic"),
                HorizontalAlignment = System.Windows.HorizontalAlignment.Left,
                Margin = new Thickness(-115, 0, 20, 0)
            };
            TextBlock rebarManufacturerText = new TextBlock
            {
                Text = lblRebarManufacturer.Text, // 某会社
                FontSize = 16,
                FontFamily = new FontFamily("Yu Gothic"),
                TextAlignment = TextAlignment.Right,
                Height = 25,
                Width = 350,
                Margin = new Thickness(-250, -227, 0, -200) // Dịch sang phải để nằm bên phải lblProjectName
            };
            TextBlock companyText = new TextBlock
            {
                Text = lblCompany.Text, // 株式会社ABC
                FontSize = 16,
                FontFamily = new FontFamily("Yu Gothic"),
                HorizontalAlignment = System.Windows.HorizontalAlignment.Left,
                Margin = new Thickness(-115, 26, 20, 0)
            };
            TextBlock locationText = new TextBlock
            {
                Text = lblLocation.Text, // Y1-X1 柱
                FontSize = 16,
                FontFamily = new FontFamily("Yu Gothic"),
                TextAlignment = TextAlignment.Right,
                Height = 25,
                Width = 350,
                Margin = new Thickness(-250, -175, 0, -200) // Dịch sang phải để nằm bên phải lblProjectName
            };
            Grid.SetRow(projectNameText, 0);
            Grid.SetColumn(projectNameText, 1);
            Grid.SetRow(rebarManufacturerText, 0);
            Grid.SetColumn(rebarManufacturerText, 0);
            Grid.SetColumnSpan(rebarManufacturerText, 2);
            Grid.SetRow(companyText, 0);
            Grid.SetColumn(companyText, 1);
            Grid.SetRow(locationText, 0);
            Grid.SetColumn(locationText, 0);
            Grid.SetColumnSpan(locationText, 2);
            containerGrid.Children.Add(projectNameText);
            containerGrid.Children.Add(rebarManufacturerText);
            containerGrid.Children.Add(companyText);
            containerGrid.Children.Add(locationText);

            // Hàng 1: Thông tin (đường kính, chiều dài, số lượng, và thêm ピン)
            TextBlock diameterText = new TextBlock
            {
                Text = $"{item.直径}",
                FontSize = 18,
                FontFamily = new FontFamily("Yu Gothic"),
                Margin = new Thickness(-105, 0, 0, 0)
            };
            TextBlock lengthText = new TextBlock
            {
                Text = $"{item.切寸} mm",
                FontSize = 18,
                FontFamily = new FontFamily("Yu Gothic"),
                Margin = new Thickness(-20, 0, 0, 0)
            };
            TextBlock quantityText = new TextBlock
            {
                Text = $"{item.数量} 本",
                FontSize = 18,
                FontFamily = new FontFamily("Yu Gothic"),
                Margin = new Thickness(90, 0, 0, 0)
            };
            if (item.ピン != "")
            {
                TextBlock pinText = new TextBlock
                {
                    Text = $"ピン= {item.ピン}",
                    FontSize = 15,
                    FontFamily = new FontFamily("Yu Gothic"),
                    Margin = new Thickness(150, 3, 0, 0) // Dịch sang phải để nằm bên cạnh quantityText
                };
                Grid.SetRow(pinText, 1);
                Grid.SetColumn(pinText, 1); // Đặt pinText ở cột 1, bên cạnh quantityText
                containerGrid.Children.Add(pinText); // Thêm TextBlock cho ピン
            }

            Grid.SetRow(diameterText, 1);
            Grid.SetColumn(diameterText, 1);
            Grid.SetRow(lengthText, 1);
            Grid.SetColumn(lengthText, 1);
            Grid.SetRow(quantityText, 1);
            Grid.SetColumn(quantityText, 1);

            containerGrid.Children.Add(diameterText);
            containerGrid.Children.Add(lengthText);
            containerGrid.Children.Add(quantityText);

            // Hàng 2: Canvas cho thông tin bổ sung trong ô vuông cố định
            Canvas infoCanvas = new Canvas
            {
                Width = 480, // Kích thước cố định của cột 1 (600 - 120)
                Height = 100 // Kích thước cố định của hàng 2
            };

            //2025/05/09 Add typeName
            TextBlock typeNameText = new TextBlock
            {
                Text = item.TypeName, // 配力筋（下端筋）D10
                FontSize = 18,
                FontFamily = new FontFamily("Yu Gothic"),
                FontStyle = FontStyles.Italic
            };
            Canvas.SetLeft(typeNameText, -110);
            Canvas.SetTop(typeNameText, 45);

            TextBlock steelTypeText = new TextBlock
            {
                Text = item.鋼種, // SD295
                FontSize = 18,
                FontFamily = new FontFamily("Yu Gothic")
            };
            Canvas.SetLeft(steelTypeText, 10);
            Canvas.SetTop(steelTypeText, 65);

            TextBlock creationDateText = new TextBlock
            {
                Text = lblCreationDate.Text,
                FontSize = 14,
                FontFamily = new FontFamily("Yu Gothic")
            };
            Canvas.SetLeft(creationDateText, 150);
            Canvas.SetTop(creationDateText, 70);

            TextBlock numberText = new TextBlock
            {
                Text = $"No.{itemNumber}",
                FontSize = 18,
                FontFamily = new FontFamily("Yu Gothic")
            };
            Canvas.SetLeft(numberText, -110);
            Canvas.SetTop(numberText, 65);

            // Tạo QR code SVG với chuỗi BVBS từ BvbsString
            Image qrImage = GenerateQrCodeSvg(item.BvbsString, 120, 120); // Sử dụng chuỗi BVBS từ RevitUtils
            Canvas.SetLeft(qrImage, 110);
            Canvas.SetTop(qrImage, -70);

            if (typeNameVisibility)
            {
                infoCanvas.Children.Add(typeNameText);
            }
            infoCanvas.Children.Add(steelTypeText);
            infoCanvas.Children.Add(creationDateText);
            infoCanvas.Children.Add(numberText);
            infoCanvas.Children.Add(qrImage);

            Grid.SetRow(infoCanvas, 2);
            Grid.SetColumn(infoCanvas, 1);
            containerGrid.Children.Add(infoCanvas);

            double X2 = 357;  // Điểm kết thúc của đường ngang (chiều ngang của ô)
            double borderHeight = 243; // Chiều cao của ô (rectangleBorder.Height)

            // Thêm hai đường ngang màu đen 
            double X1 = -122; // Điểm bắt đầu của đường ngang
            double middleY = borderHeight / 2; // Vị trí giữa của ô theo chiều dọc

            // Tham số điều chỉnh vị trí lên xuống (offset) cho từng đường
            double firstLineOffset = -100; // Đường thứ nhất: dịch lên 100 pixel so với giữa ô
            double secondLineOffset = -74; // Đường thứ hai: dịch lên 75 pixel so với giữa ô

            // Tạo Canvas để chứa hai đường ngang
            Canvas linesCanvas = new Canvas
            {
                Width = X2,
                Height = borderHeight
            };

            // Đường ngang thứ nhất
            Line firstLine = new Line
            {
                X1 = X1,
                Y1 = middleY + firstLineOffset,
                X2 = X2,
                Y2 = middleY + firstLineOffset,
                Stroke = Brushes.Black,
                StrokeThickness = 1
            };
            RenderOptions.SetEdgeMode(firstLine, EdgeMode.Aliased); // Tắt chống răng cưa
            linesCanvas.Children.Add(firstLine);

            // Đường ngang thứ hai
            Line secondLine = new Line
            {
                X1 = X1,
                Y1 = middleY + secondLineOffset,
                X2 = X2,
                Y2 = middleY + secondLineOffset,
                Stroke = Brushes.Black,
                StrokeThickness = 1
            };
            RenderOptions.SetEdgeMode(secondLine, EdgeMode.Aliased); // Tắt chống răng cưa
            linesCanvas.Children.Add(secondLine);

            // Thêm linesCanvas vào containerGrid
            Grid.SetRow(linesCanvas, 0);
            Grid.SetRowSpan(linesCanvas, 3); // Kéo dài qua cả 3 hàng để đảm bảo đường hiển thị đúng vị trí
            Grid.SetColumn(linesCanvas, 0);
            Grid.SetColumnSpan(linesCanvas, 2); // Kéo dài qua cả hai cột
            containerGrid.Children.Add(linesCanvas);

            Border rectangleBorder = new Border
            {
                BorderBrush = Brushes.Black,
                BorderThickness = new Thickness(1),
                Child = containerGrid,
                Width = X2,
                Height = borderHeight,
                Margin = new Thickness(0, 0, 0, 37.8)
            };

            return rectangleBorder;
        }
        private void ExportEfPDF_Click(object sender, RoutedEventArgs e)
        {
            if (rebarDataList == null || rebarDataList.Count == 0)
            {
                MessageBox.Show("Không có dữ liệu để xuất PDF.", "Thông báo", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            // Sử dụng SaveFileDialog để chọn đường dẫn lưu file
            SaveFileDialog saveFileDialog = new SaveFileDialog
            {
                Filter = "PDF Files (*.pdf)|*.pdf",
                FileName = $"エフ_PDF出力.pdf"
            };

            if (saveFileDialog.ShowDialog() == true)
            {
                try
                {
                    // Dừng hiệu ứng viền động trước khi xuất PDF
                    StopBorderAnimation();
                    ClearEfBorderHighlight();
                    string savePath = System.IO.Path.GetDirectoryName(saveFileDialog.FileName);
                    string fileName = System.IO.Path.GetFileNameWithoutExtension(saveFileDialog.FileName);
                    string timestamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
                    string xpsFilePath = System.IO.Path.Combine(savePath, $"Temp_Ef_{timestamp}.xps");
                    string pdfFilePath = System.IO.Path.Combine(savePath, $"{fileName}.pdf");

                    // Đảm bảo efBorder được cập nhật
                    efBorder.UpdateLayout();

                    // Lấy nội dung của efBorder
                    Grid contentToPrint = efBorder.Child as Grid;
                    if (contentToPrint == null)
                    {
                        MessageBox.Show("Không tìm thấy Grid bên trong efBorder!", "Lỗi", MessageBoxButton.OK, MessageBoxImage.Error);
                        return;
                    }

                    contentToPrint.UpdateLayout();

                    // Tạo file XPS
                    using (XpsDocument xpsDocument = new XpsDocument(xpsFilePath, FileAccess.ReadWrite))
                    {
                        XpsDocumentWriter xpsWriter = XpsDocument.CreateXpsDocumentWriter(xpsDocument);
                        xpsWriter.Write(contentToPrint);
                    }

                    // Chuyển đổi XPS thành PDF
                    PdfSharp.Xps.XpsConverter.Convert(xpsFilePath, pdfFilePath, 0);

                    // Xóa file XPS tạm thời
                    if (File.Exists(xpsFilePath))
                    {
                        File.Delete(xpsFilePath);
                    }

                    MessageBox.Show($"ページの出力に成功しました！\n保存先: {pdfFilePath}", "お知らせ", MessageBoxButton.OK, MessageBoxImage.Information);

                }
                catch (Exception ex)
                {
                    MessageBox.Show($"Lỗi khi xuất PDF: {ex.Message}", "Lỗi", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }
        private void ExportAllEfPDF_Click(object sender, RoutedEventArgs e)
        {
            if (rebarDataList == null || rebarDataList.Count == 0)
            {
                MessageBox.Show("Không có dữ liệu để xuất PDF.", "Thông báo", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            // Sử dụng SaveFileDialog để chọn đường dẫn lưu file
            SaveFileDialog saveFileDialog = new SaveFileDialog
            {
                Filter = "PDF Files (*.pdf)|*.pdf",
                FileName = "エフ_全ページPDF出力.pdf"
            };

            if (saveFileDialog.ShowDialog() == true)
            {
                try
                {
                    // Dừng hiệu ứng viền động trước khi xuất PDF
                    StopBorderAnimation();

                    string savePath = System.IO.Path.GetDirectoryName(saveFileDialog.FileName);
                    string fileName = System.IO.Path.GetFileNameWithoutExtension(saveFileDialog.FileName);
                    string timestamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
                    string finalPdfFilePath = System.IO.Path.Combine(savePath, $"{fileName}.pdf");

                    // Tính tổng số trang
                    int totalEfPages = (int)Math.Ceiling((double)rebarDataList.Count / efItemsPerPage);
                    int originalPage = currentEfPage; // Lưu trang hiện tại để khôi phục sau khi xuất
                    List<string> tempPdfFiles = new List<string>();

                    // Xuất từng trang
                    for (int page = 1; page <= totalEfPages; page++)
                    {
                        // Cập nhật nội dung của efBorder cho trang hiện tại
                        currentEfPage = page;
                        DisplayEfColumn(); // Cập nhật efColumn1 và efColumn2
                        ClearEfBorderHighlight();
                        // Đảm bảo efBorder được cập nhật
                        efBorder.UpdateLayout();

                        // Xuất PDF cho trang hiện tại
                        string tempXpsFilePath = System.IO.Path.Combine(savePath, $"Temp_Ef_{timestamp}_Page{page}.xps");
                        string tempPdfFilePath = System.IO.Path.Combine(savePath, $"Temp_Ef_{timestamp}_Page{page}.pdf");

                        Grid contentToPrint = efBorder.Child as Grid;
                        if (contentToPrint == null)
                        {
                            MessageBox.Show("Không tìm thấy Grid bên trong efBorder!", "Lỗi", MessageBoxButton.OK, MessageBoxImage.Error);
                            return;
                        }

                        contentToPrint.UpdateLayout();

                        // Tạo file XPS
                        using (XpsDocument xpsDocument = new XpsDocument(tempXpsFilePath, FileAccess.ReadWrite))
                        {
                            XpsDocumentWriter xpsWriter = XpsDocument.CreateXpsDocumentWriter(xpsDocument);
                            xpsWriter.Write(contentToPrint);
                        }

                        // Chuyển đổi XPS thành PDF
                        PdfSharp.Xps.XpsConverter.Convert(tempXpsFilePath, tempPdfFilePath, 0);

                        // Xóa file XPS tạm thời
                        if (File.Exists(tempXpsFilePath))
                        {
                            File.Delete(tempXpsFilePath);
                        }

                        tempPdfFiles.Add(tempPdfFilePath);
                    }

                    // Gộp các file PDF tạm thời thành một file PDF duy nhất
                    using (PdfSharp.Pdf.PdfDocument outputDocument = new PdfSharp.Pdf.PdfDocument())
                    {
                        foreach (string tempPdfFile in tempPdfFiles)
                        {
                            using (PdfSharp.Pdf.PdfDocument inputDocument = PdfSharp.Pdf.IO.PdfReader.Open(tempPdfFile, PdfSharp.Pdf.IO.PdfDocumentOpenMode.Import))
                            {
                                foreach (PdfSharp.Pdf.PdfPage page in inputDocument.Pages)
                                {
                                    outputDocument.AddPage(page);
                                }
                            }
                        }
                        outputDocument.Save(finalPdfFilePath);
                    }

                    // Xóa các file PDF tạm thời
                    foreach (string tempPdfFile in tempPdfFiles)
                    {
                        if (File.Exists(tempPdfFile))
                        {
                            File.Delete(tempPdfFile);
                        }
                    }

                    // Khôi phục trang hiện tại
                    currentEfPage = originalPage;
                    DisplayEfColumn();
                    ClearEfBorderHighlight();
                    MessageBox.Show($"全ページの出力に成功しました！\n保存先: {finalPdfFilePath}", "お知らせ", MessageBoxButton.OK, MessageBoxImage.Information);

                }
                catch (Exception ex)
                {
                    MessageBox.Show($"Lỗi khi xuất PDF: {ex.Message}", "Lỗi", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }
        private void PrevEfPage_Click(object sender, RoutedEventArgs e)
        {
            if (currentEfPage > 1)
            {
                if (currentMode == "Edit" && is複製して編集 == false && isGreenSelectMode == false)
                {
                    RectangleCanvas.Children.Clear();
                }
                currentEfPage--;
                ArrowCanvas.Children.Clear();
                DisplayEfColumn();
                StopBorderAnimation();
                ClearEfBorderHighlight(); // Chỉ xóa khi KHÔNG đang chọn mũi tên
                HighlightRowsBasedOnButtonC();
            }
        }
        private void NextEfPage_Click(object sender, RoutedEventArgs e)
        {
            int totalEfPages = (int)Math.Ceiling((double)rebarDataList.Count / efItemsPerPage);
            if (currentEfPage < totalEfPages)
            {
                if (currentMode == "Edit" && is複製して編集 == false && isGreenSelectMode == false)
                {
                    RectangleCanvas.Children.Clear();
                }
                currentEfPage++;
                ArrowCanvas.Children.Clear();
                DisplayEfColumn();
                StopBorderAnimation();
                ClearEfBorderHighlight();
                HighlightRowsBasedOnButtonC();
            }
        }
        private void NextPage_Click(object sender, RoutedEventArgs e)
        {
            if (currentPage < Math.Ceiling((double)rebarDataList.Count / itemsPerPage))
            {
                //MessageBox.Show($"{currentMode} vaf {is複製して編集}", "Thông báo", MessageBoxButton.OK, MessageBoxImage.Information);
                if (currentMode == "Edit" && is複製して編集 == false && isGreenSelectMode == false)
                {
                    RectangleCanvas.Children.Clear();
                }
                currentPage++;
                ArrowCanvas.Children.Clear();
                DisplayData();
                StopBorderAnimation();
                ClearEfBorderHighlight(); // Chỉ xóa khi KHÔNG đang chọn mũi tên
                HighlightRowsBasedOnButtonC();
            }
        }
        private void PrevPage_Click(object sender, RoutedEventArgs e)
        {
            if (currentPage > 1)
            {
                if (currentMode == "Edit" && is複製して編集 == false && isGreenSelectMode == false)
                {
                    RectangleCanvas.Children.Clear();
                }
                currentPage--;
                ArrowCanvas.Children.Clear();
                DisplayData();
                StopBorderAnimation();
                ClearEfBorderHighlight(); // Chỉ xóa khi KHÔNG đang chọn mũi tên
                HighlightRowsBasedOnButtonC();

            }
        }
        private void ExportPDF_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                // Sử dụng SaveFileDialog thay vì CommonOpenFileDialog
                SaveFileDialog saveFileDialog = new SaveFileDialog
                {
                    Filter = "PDF Files (*.pdf)|*.pdf",
                    // Đặt tên tệp mặc định (có thể thêm timestamp nếu muốn)
                    FileName = "加工帳_PDF出力.pdf"
                };

                // Hiển thị hộp thoại và kiểm tra xem người dùng có nhấn OK không
                if (saveFileDialog.ShowDialog() == true)
                {
                    string pdfFilePath = saveFileDialog.FileName; // Lấy đường dẫn đầy đủ từ hộp thoại

                    // Dừng hiệu ứng viền động trước khi xuất PDF
                    StopBorderAnimation();
                    ClearEfBorderHighlight();

                    // Tạo đường dẫn cho tệp XPS tạm thời (vẫn cần thiết cho PdfSharp)
                    string tempPath = System.IO.Path.GetTempPath();
                    string timestamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
                    string xpsFilePath = System.IO.Path.Combine(tempPath, $"Temp_RebarTable_{timestamp}.xps");

                    Border a4Border = FindVisualChildByName<Border>(this, "a4Border");
                    if (a4Border == null)
                    {
                        MessageBox.Show("Không tìm thấy Border khổ A4!", "Lỗi", MessageBoxButton.OK, MessageBoxImage.Error);
                        return;
                    }

                    StackPanel contentToPrint = a4Border.Child as StackPanel;
                    if (contentToPrint == null)
                    {
                        MessageBox.Show("Không tìm thấy StackPanel bên trong Border!", "Lỗi", MessageBoxButton.OK, MessageBoxImage.Error);
                        return;
                    }

                    contentToPrint.UpdateLayout(); // Đảm bảo layout được cập nhật

                    // Tạo file XPS
                    using (XpsDocument xpsDocument = new XpsDocument(xpsFilePath, FileAccess.ReadWrite))
                    {
                        XpsDocumentWriter xpsWriter = XpsDocument.CreateXpsDocumentWriter(xpsDocument);
                        xpsWriter.Write(contentToPrint);
                    }

                    // Chuyển đổi XPS sang PDF đến đường dẫn người dùng đã chọn
                    PdfSharp.Xps.XpsConverter.Convert(xpsFilePath, pdfFilePath, 0);

                    // Xóa file XPS tạm
                    if (File.Exists(xpsFilePath))
                    {
                        File.Delete(xpsFilePath);
                    }

                    MessageBox.Show($"ページの出力に成功しました！\n保存先: {pdfFilePath}", "お知らせ", MessageBoxButton.OK, MessageBoxImage.Information);

                }
                // Nếu người dùng nhấn Cancel, không làm gì cả
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Lỗi khi xuất PDF: {ex.Message}", "Lỗi", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
        private T FindVisualChildByName<T>(DependencyObject parent, string name) where T : DependencyObject
        {
            if (parent == null) return null;

            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
            {
                DependencyObject child = VisualTreeHelper.GetChild(parent, i);
                if (child is T typedChild && (child is FrameworkElement fe && fe.Name == name))
                {
                    return typedChild;
                }

                T foundChild = FindVisualChildByName<T>(child, name);
                if (foundChild != null)
                {
                    return foundChild;
                }
            }
            return null;
        }
        private void ExportAllPDF_Click(object sender, RoutedEventArgs e)
        {
            if (rebarDataList == null || rebarDataList.Count == 0)
            {
                MessageBox.Show("Không có dữ liệu để xuất PDF.", "Thông báo", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            try
            {
                // Sử dụng SaveFileDialog để người dùng chọn vị trí và tên tệp cuối cùng
                SaveFileDialog saveFileDialog = new SaveFileDialog
                {
                    Filter = "PDF Files (*.pdf)|*.pdf",
                    // Đặt tên tệp mặc định cho file tổng hợp
                    FileName = "加工帳_全ページPDF出力.pdf"
                };

                // Hiển thị hộp thoại và kiểm tra xem người dùng có nhấn OK không
                if (saveFileDialog.ShowDialog() == true)
                {
                    string finalPdfFilePath = saveFileDialog.FileName; // Lấy đường dẫn đầy đủ người dùng đã chọn
                    string tempPath = System.IO.Path.GetTempPath(); // Sử dụng thư mục tạm của hệ thống
                    string timestamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
                    List<string> tempPdfFiles = new List<string>();

                    int totalPages = (int)Math.Ceiling((double)rebarDataList.Count / itemsPerPage);

                    // Tính tổng của toàn bộ dữ liệu (không phụ thuộc vào trang)
                    double totalQuantityAll = rebarDataList.Sum(item => double.TryParse(item.数量, out double qty) ? qty : 0);
                    double totalWeightAll = rebarDataList.Sum(item => double.TryParse(item.重量, out double weight) ? weight : 0);

                    // Lưu trạng thái ban đầu của currentPage và totalGrid
                    int originalPage = currentPage;
                    System.Windows.Visibility originalTotalGridVisibility = totalGrid.Visibility;

                    // Dừng hiệu ứng viền động trước khi xuất PDF
                    StopBorderAnimation();
                    ClearEfBorderHighlight(); // Cũng nên xóa highlight của Ef nếu có

                    // Xuất từng trang vào file tạm
                    for (int page = 0; page < totalPages; page++)
                    {
                        // Cập nhật currentPage để hiển thị dữ liệu của trang hiện tại
                        currentPage = page + 1;
                        txtPage.Text = $"{currentPage}/{totalPages}"; // Cập nhật hiển thị số trang
                        DisplayData(); // Cập nhật dữ liệu trong dataTableGrid và các phần tử khác

                        // Ẩn totalGrid nếu không phải trang cuối
                        if (page != totalPages - 1)
                        {
                            totalGrid.Visibility = System.Windows.Visibility.Collapsed;
                        }
                        else
                        {
                            // Hiển thị totalGrid ở trang cuối và cập nhật giá trị tổng của toàn bộ dữ liệu
                            totalGrid.Visibility = System.Windows.Visibility.Visible;
                            TotalQuantity.Text = $"{totalQuantityAll} 本";
                            TotalWeight.Text = $"{totalWeightAll:F2} kg";
                        }

                        // Đảm bảo giao diện được cập nhật
                        a4Border.UpdateLayout();

                        // Xuất PDF cho trang hiện tại vào thư mục tạm
                        string tempXpsFilePath = System.IO.Path.Combine(tempPath, $"Temp_RebarTable_{timestamp}_Page{page + 1}.xps");
                        string tempPdfFilePath = System.IO.Path.Combine(tempPath, $"Temp_RebarTable_{timestamp}_Page{page + 1}.pdf");

                        Border a4BorderContent = FindVisualChildByName<Border>(this, "a4Border");
                        if (a4BorderContent == null)
                        {
                            MessageBox.Show("Không tìm thấy Border khổ A4!", "Lỗi", MessageBoxButton.OK, MessageBoxImage.Error);
                            // Cân nhắc dọn dẹp file tạm nếu lỗi ở đây
                            return;
                        }

                        StackPanel contentToPrint = a4BorderContent.Child as StackPanel;
                        if (contentToPrint == null)
                        {
                            MessageBox.Show("Không tìm thấy StackPanel bên trong Border!", "Lỗi", MessageBoxButton.OK, MessageBoxImage.Error);
                            // Cân nhắc dọn dẹp file tạm nếu lỗi ở đây
                            return;
                        }

                        contentToPrint.UpdateLayout();

                        // Tạo file XPS tạm
                        using (XpsDocument xpsDocument = new XpsDocument(tempXpsFilePath, FileAccess.ReadWrite))
                        {
                            XpsDocumentWriter xpsWriter = XpsDocument.CreateXpsDocumentWriter(xpsDocument);
                            xpsWriter.Write(contentToPrint);
                        }

                        // Chuyển đổi XPS sang PDF tạm
                        PdfSharp.Xps.XpsConverter.Convert(tempXpsFilePath, tempPdfFilePath, 0);

                        // Xóa file XPS tạm
                        if (File.Exists(tempXpsFilePath))
                        {
                            File.Delete(tempXpsFilePath);
                        }

                        tempPdfFiles.Add(tempPdfFilePath); // Thêm đường dẫn file PDF tạm vào danh sách
                    }

                    // Gộp các file PDF tạm thời thành một file PDF duy nhất tại vị trí người dùng chọn
                    using (PdfSharp.Pdf.PdfDocument outputDocument = new PdfSharp.Pdf.PdfDocument())
                    {
                        foreach (string tempPdfFile in tempPdfFiles)
                        {
                            try
                            {
                                using (PdfSharp.Pdf.PdfDocument inputDocument = PdfSharp.Pdf.IO.PdfReader.Open(tempPdfFile, PdfSharp.Pdf.IO.PdfDocumentOpenMode.Import))
                                {
                                    foreach (PdfSharp.Pdf.PdfPage page in inputDocument.Pages)
                                    {
                                        outputDocument.AddPage(page);
                                    }
                                }
                            }
                            catch (PdfSharp.Pdf.IO.PdfReaderException pdfEx)
                            {
                                // Log lỗi hoặc thông báo về file PDF tạm bị lỗi
                                Console.WriteLine($"Error reading temp PDF {tempPdfFile}: {pdfEx.Message}");
                                // Có thể bỏ qua file lỗi hoặc dừng quá trình
                            }
                        }
                        // Chỉ lưu nếu có trang được thêm vào
                        if (outputDocument.PageCount > 0)
                        {
                            outputDocument.Save(finalPdfFilePath);
                        }
                        else
                        {
                            MessageBox.Show("Không thể tạo file PDF cuối cùng do lỗi đọc file tạm.", "Lỗi", MessageBoxButton.OK, MessageBoxImage.Error);
                        }
                    }

                    // Xóa các file PDF tạm thời
                    foreach (string tempPdfFile in tempPdfFiles)
                    {
                        if (File.Exists(tempPdfFile))
                        {
                            try
                            {
                                File.Delete(tempPdfFile);
                            }
                            catch (IOException ioEx)
                            {
                                // Log lỗi nếu không xóa được file tạm
                                Console.WriteLine($"Could not delete temp file {tempPdfFile}: {ioEx.Message}");
                            }
                        }
                    }

                    // Khôi phục trạng thái ban đầu
                    currentPage = originalPage;
                    totalGrid.Visibility = originalTotalGridVisibility;
                    DisplayData(); // Hiển thị lại trang ban đầu
                    ClearEfBorderHighlight();

                    MessageBox.Show($"全ページの出力に成功しました！\n保存先: {finalPdfFilePath}", "お知らせ", MessageBoxButton.OK, MessageBoxImage.Information);

                }
                // Nếu người dùng nhấn Cancel trong SaveFileDialog, không làm gì cả
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Lỗi khi xuất toàn bộ PDF: {ex.Message}", "Lỗi", MessageBoxButton.OK, MessageBoxImage.Error);
                // Nên thêm logic dọn dẹp file tạm ở đây nếu có lỗi xảy ra giữa chừng
            }
        }
        private void ExportToDXF_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var saveFileDialog = new SaveFileDialog
                {
                    Title = "保存フォルダを選択",
                    FileName = "フォルダを選択してください", // không có ý nghĩa, chỉ để lừa chọn thư mục
                    Filter = "Folder|*.this.directory" // để tránh chọn file thật
                };

                string selectedPath = null;
                if (saveFileDialog.ShowDialog() == true)
                {
                    // Lấy thư mục
                    selectedPath = Path.GetDirectoryName(saveFileDialog.FileName);
                }
                else
                {
                    MessageBox.Show("保存先のフォルダが選択されていません。", "お知らせ", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                string baseFileName = "Rebar";
                string extension = ".dxf";
                string directory = selectedPath;

                for (int i = 0; i < rebarDataList.Count; i++)
                {
                    RebarData rebarData = rebarDataList[i];
                    string pointString = rebarData.RebarDataPoint;
                    string outputPath = Path.Combine(directory, $"{baseFileName}{i + 1}{extension}");

                    using (StreamWriter sw = new StreamWriter(outputPath))
                    {
                        sw.WriteLine("0\nSECTION\n2\nHEADER\n0\nENDSEC");
                        sw.WriteLine("0\nSECTION\n2\nTABLES\n0\nENDSEC");
                        sw.WriteLine("0\nSECTION\n2\nBLOCKS\n0\nENDSEC");
                        sw.WriteLine("0\nSECTION\n2\nENTITIES");

                        var pointPairs = pointString.Split(';').Where(p => !string.IsNullOrWhiteSpace(p)).ToList();

                        if (pointPairs.Count >= 2)
                            pointPairs.Add(pointPairs[0]);

                        sw.WriteLine("0\nPOLYLINE\n8\n0\n66\n1");

                        foreach (var pair in pointPairs)
                        {
                            var coords = pair.Split(',');
                            if (coords.Length == 2 &&
                                double.TryParse(coords[0], out double x) &&
                                double.TryParse(coords[1], out double y))
                            {
                                sw.WriteLine($"0\nVERTEX\n8\n0\n10\n{x}\n20\n{y}\n30\n0.0");
                            }
                        }

                        sw.WriteLine("0\nSEQEND");
                        sw.WriteLine("0\nENDSEC\n0\nEOF");
                    }
                }

                MessageBox.Show("DXFファイルが保存されました。\n" + directory, "成功", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"DXFファイルを保存できませんでした: {ex.Message}", "エラー", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
        private void UpdateSaveUI()
        {
            // Kiểm tra thay đổi và cập nhật giao diện
            bool hasChanged = _trackedKakoucho.HasChanged();

            // Hiển thị thông báo với giá trị HasChanged
            //MessageBox.Show($"UpdateSaveUI - HasChanged: {hasChanged}");

            // Cập nhật nút Save, chỉ bật khi có thay đổi
            saveButton.IsEnabled = hasChanged;

            // Hiển thị thông báo với trạng thái nút Save
            //MessageBox.Show($"saveButton.IsEnabled: {saveButton.IsEnabled}");

            // Chỉ hiển thị dấu tick nếu không có thay đổi và đã từng bấm Save
            SavedTickText.Visibility = (!hasChanged && _hasEverSaved) ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;

            // Hiển thị thông báo với trạng thái của dấu tick
            //MessageBox.Show($"SavedTickText.Visibility: {SavedTickText.Visibility}");
        }
        private void SaveKakoucho_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (source == SaveSource.FromOpen)
                {
                    if (_currentKakoucho_Eifu != null)
                    {
                        _currentKakoucho_Eifu.StorageRebarDataList = rebarDataList;
                        _currentKakoucho_Eifu.UpdatedAt = DateTime.Now;
                        _currentKakoucho_Eifu.LastUpdatedBy = _doc.Application.Username;
                        _currentKakoucho_Eifu.UsedInputType = manualinput;
                        _currentKakoucho_Eifu.UsedFilter = revitfilter;

                        if (currentProjectData.Bvbs1.ListKakoucho_Eifu == null)
                        {
                            currentProjectData.Bvbs1.ListKakoucho_Eifu = new List<Kakoucho_Eifu>();
                        }

                        // Gán dữ liệu cho handler
                        AppContext.SaveHandler.Document = _doc;
                        AppContext.SaveHandler.ProjectData = currentProjectData;
                        AppContext.SaveEvent.Raise();

                        //cập nhật lại bản gốc (Original) để tiếp tục theo dõi
                        _trackedKakoucho.SaveOriginal();
                        // Đánh dấu đã lưu
                        _hasEverSaved = true;

                        // Cập nhật save UI
                        UpdateSaveUI();
                        OnSavedCallback?.Invoke();
                    }
                    else
                    {
                        MessageBox.Show("現在の加工帳・絵符は無効です。", "エラー", MessageBoxButton.OK, MessageBoxImage.Error);
                    }
                }
                else
                {
                    var existingNames = currentProjectData.Bvbs1.ListKakoucho_Eifu.Select(k => k.Kakoucho_EifuName).ToList();
                    string currentName = _currentKakoucho_Eifu?.Kakoucho_EifuName ?? "";  // Lấy tên hiện tại nếu có

                    var inputDialog = new InputNameDialog(existingNames, currentName);  // Truyền vào tên hiện tại

                    if (inputDialog.ShowDialog() == true)
                    {
                        var newName = inputDialog.InputName;
                        var newKakoucho_Eifu = new Kakoucho_Eifu(_doc, manualinput, revitfilter)
                        {
                            Id = Guid.NewGuid().ToString(),
                            Kakoucho_EifuName = newName,
                            CreatedBy = _doc.Application.Username,
                            UpdatedAt = DateTime.Now,
                            LastUpdatedBy = _doc.Application.Username,
                            StorageRebarDataList = rebarDataList,
                            KakouMetadata = kakoumetadata,
                            UsedInputType = manualinput,
                            UsedFilter = revitfilter
                        };

                        if (currentProjectData.Bvbs1.ListKakoucho_Eifu == null)
                        {
                            currentProjectData.Bvbs1.ListKakoucho_Eifu = new List<Kakoucho_Eifu>();
                        }

                        currentProjectData.Bvbs1.ListKakoucho_Eifu.Add(newKakoucho_Eifu);

                        // Cập nhật biến hiện tại
                        _currentKakoucho_Eifu = newKakoucho_Eifu;

                        // Gán dữ liệu cho handler
                        AppContext.SaveHandler.Document = _doc;
                        AppContext.SaveHandler.ProjectData = currentProjectData;
                        AppContext.SaveEvent.Raise();

                        //cập nhật lại bản gốc (Original) để tiếp tục theo dõi
                        _trackedKakoucho.SaveOriginal();
                        // Đánh dấu đã lưu
                        _hasEverSaved = true;
                        // Cập nhật source thành FromLoad sau khi đã lưu thành công lần đầu tiên
                        if (source != SaveSource.FromOpen)
                        {
                            source = SaveSource.FromOpen;
                        }
                        // Cập nhật UI
                        UpdateSaveUI();
                        OnSavedCallback?.Invoke();
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"エラーが発生しました: {ex.Message}", "エラー", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
        private void OnTrackedKakouchoChanged()
        {
            // Kiểm tra HasChanged để cập nhật UI ngay khi giá trị thay đổi
            bool hasChanged = _trackedKakoucho.HasChanged();

            // Hiển thị thông báo với giá trị HasChanged
            //MessageBox.Show($"OnTrackedKakouchoChanged - HasChanged: {hasChanged}");

            if (hasChanged)
            {
                UpdateSaveUI();  // Cập nhật lại UI khi HasChanged thay đổi
            }
        }
        private void MainWindow_Closing(object sender, CancelEventArgs e)
        {
            if (_trackedKakoucho != null && _trackedKakoucho.HasChanged())
            {
                var result = MessageBox.Show("保存していません。保存しますか？", "確認",
                    MessageBoxButton.YesNoCancel, MessageBoxImage.Question);

                if (result == MessageBoxResult.Yes)
                {
                    SaveKakoucho_Click(null, null);
                }
                else if (result == MessageBoxResult.Cancel)
                {
                    e.Cancel = true; // Ngăn cửa sổ bị đóng
                }
            }
        }
    }
    public class SaveKakouchoHandler : IExternalEventHandler
    {
        public Document Document { get; set; }
        public ProjectData ProjectData { get; set; }

        public void Execute(UIApplication app)
        {
            try
            {
                if (Document == null || ProjectData == null)
                {
                    return;
                }
                StorageUtils.SaveProject(Document, ProjectData);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"エラーが発生しました: {ex.Message}", "エラー", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }


        public string GetName()
        {
            return "SaveKakouchoHandler";
        }
    }
    public static class AppContext
    {
        public static SaveKakouchoHandler SaveHandler { get; set; }
        public static ExternalEvent SaveEvent { get; set; }
        public static DuplicateThreeDViewHandler ThreeDViewHandler { get; set; }
        public static ExternalEvent ThreeDViewEvent { get; set; }
        public static PDFexportHandler PDFHandler { get; set; }
        public static ExternalEvent PDFEvent { get; set; }
        public static ApplyCommentsHandler ApplyCommentsHandler { get; set; }
        public static ExternalEvent ApplyCommentsEvent { get; set; }
    }
    public class ApplyCommentsHandler : IExternalEventHandler
    {
        public Document _doc { get; set; }
        public ObservableCollection<RebarData> rebarDataList { get; set; }

        // Nếu không truyền từ UI thì auto sinh 6 ký tự
        public string UniqueIdForThisRun { get; set; } = Guid.NewGuid().ToString("N").Substring(0, 6);

        public void Execute(UIApplication app)
        {
            try
            {
                if (_doc == null) { MessageBox.Show("Document is null."); return; }
                if (rebarDataList == null || rebarDataList.Count == 0) { MessageBox.Show("rebarDataList rỗng hoặc null."); return; }

                int success = 0, fail = 0;

                using (Transaction t = new Transaction(_doc, "Apply Rebar Comments by 番号 + Create Filters"))
                {
                    t.Start();

                    // 1) Set Comments = 番号 (No.X)
                    for (int i = 0; i < rebarDataList.Count; i++)
                    {
                        var data = rebarDataList[i];
                        string bango = NormalizeNoLabel(data?.番号, i);

                        if (data?.RebarIds == null || data.RebarIds.Count == 0)
                            continue;

                        foreach (var id in data.RebarIds.Distinct())
                        {
                            try
                            {
                                var rebar = _doc.GetElement(id) as Rebar;
                                if (rebar == null) { fail++; continue; }

                                Parameter cmt = rebar.get_Parameter(BuiltInParameter.ALL_MODEL_INSTANCE_COMMENTS)
                                                ?? rebar.LookupParameter("Comments");

                                if (cmt != null && !cmt.IsReadOnly && cmt.StorageType == StorageType.String)
                                {
                                    cmt.Set(bango);
                                    success++;
                                }
                                else fail++;
                            }
                            catch { fail++; }
                        }
                    }

                    // 2) Chuẩn bị Solid fill + bảng màu
                    FillPatternElement solidPattern = new FilteredElementCollector(_doc)
                        .OfClass(typeof(FillPatternElement))
                        .Cast<FillPatternElement>()
                        .FirstOrDefault(p => p.GetFillPattern().IsSolidFill);

                    if (solidPattern == null)
                        throw new InvalidOperationException("Không tìm được FillPattern dạng solid.");

                    var palette = BuildColorPalette(rebarDataList.Count);

                    // 3) Tạo Parameter Filter & Selection Filter cho từng nhóm (番号 + uniqueID)
                    var targetViews = new FilteredElementCollector(_doc)
                        .OfClass(typeof(View3D)).Cast<View3D>()
                        .Where(v => !v.IsTemplate)
                        .Where(v => v.Name.Contains("3Dビュー") || v.Name.Contains("上面図") || v.Name.Contains("正面図") || v.Name.Contains("右面図"))
                        .ToList();

                    for (int i = 0; i < rebarDataList.Count; i++)
                    {
                        var data = rebarDataList[i];
                        string label = NormalizeNoLabel(data?.番号, i);
                        if (string.IsNullOrWhiteSpace(label)) continue;

                        // Tên riêng cho 2 loại filter
                        var (paramFilterName, selectFilterName) = BuildFilterNames(label, UniqueIdForThisRun);

                        // 3a) Parameter Filter: Comments == label
                        var paramFilter = CreateOrUpdateRebarCommentFilter(_doc, paramFilterName, label);

                        // 3b) Selection Filter: chứa chính các RebarIds của nhóm
                        CreateOrUpdateSelectionFilter(_doc, selectFilterName, data.RebarIds?.Distinct().ToList() ?? new List<ElementId>());

                        // 3c) Áp ParamFilter vào các View đích + Override theo màu riêng
                        Autodesk.Revit.DB.Color col = palette[i % palette.Count];

                        var ogs = new OverrideGraphicSettings();
                        ogs.SetHalftone(false);

                        // Projection (mặt)
                        TrySetSurfacePatterns(ogs, solidPattern.Id, col);

                        // Cut (mặt)
                        TrySetCutPatterns(ogs, solidPattern.Id, col);

                        foreach (var v in targetViews)
                        {
                            if (!v.IsFilterApplied(paramFilter.Id))
                                v.AddFilter(paramFilter.Id);

                            v.SetFilterOverrides(paramFilter.Id, ogs);
                        }
                    }

                    t.Commit();
                }

                MessageBox.Show(
                    $"Apply Comments + Filters hoàn tất.\nThành công: {success}\nThất bại: {fail}\nuniqueID: {UniqueIdForThisRun}",
                    "Revit", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Đã xảy ra lỗi: {ex.Message}", "Lỗi", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private string NormalizeNoLabel(string bango, int index)
        {
            if (string.IsNullOrWhiteSpace(bango)) return $"No.{index + 1}";
            var trimmed = bango.Trim();
            if (trimmed.StartsWith("No.", StringComparison.OrdinalIgnoreCase)) return trimmed;
            return $"No.{trimmed}";
        }

        // ================= Helpers =================

        private (string paramFilterName, string selectFilterName) BuildFilterNames(string label, string uniqueId)
        {
            string baseName = $"Rebar_番号_{label}_uniqueID_{uniqueId}";
            return ($"{baseName}_ParamFilter", $"{baseName}_SelectFilter");
        }

        // ParameterFilterElement (áp vào View)
        private ParameterFilterElement CreateOrUpdateRebarCommentFilter(Document doc, string paramFilterName, string commentEquals)
        {
            IList<ElementId> cats = new List<ElementId> { new ElementId(BuiltInCategory.OST_Rebar) };

            var pvp = new ParameterValueProvider(new ElementId(BuiltInParameter.ALL_MODEL_INSTANCE_COMMENTS));
            var evaluator = new FilterStringEquals();
            // tham số cuối: ignoreCase=false để khớp chính xác
            var rule = new FilterStringRule(pvp, evaluator, commentEquals);
            var epf = new ElementParameterFilter(rule);

            var existing = new FilteredElementCollector(doc)
                .OfClass(typeof(ParameterFilterElement))
                .Cast<ParameterFilterElement>()
                .FirstOrDefault(f => f.Name.Equals(paramFilterName, StringComparison.OrdinalIgnoreCase));

            if (existing == null)
                return ParameterFilterElement.Create(doc, paramFilterName, cats, epf);

            existing.SetCategories(cats);
            existing.SetElementFilter(epf);
            return existing;
        }

        // SelectionFilterElement (để select nhanh)
        private void CreateOrUpdateSelectionFilter(Document doc, string selectFilterName, IList<ElementId> elementIds)
        {
            if (elementIds == null) elementIds = new List<ElementId>();

            var existing = new FilteredElementCollector(doc)
                .OfClass(typeof(SelectionFilterElement))
                .Cast<SelectionFilterElement>()
                .FirstOrDefault(f => f.Name.Equals(selectFilterName, StringComparison.OrdinalIgnoreCase));

            if (existing == null)
            {
                var created = SelectionFilterElement.Create(doc, selectFilterName);
                try { created.SetElementIds(elementIds); } catch { /* nếu version không có SetElementIds */ }
            }
            else
            {
                try { existing.SetElementIds(elementIds); }
                catch
                {
                    // Version cũ không có SetElementIds -> xóa & tạo lại
                    doc.Delete(existing.Id);
                    var recreated = SelectionFilterElement.Create(doc, selectFilterName);
                    try { recreated.SetElementIds(elementIds); } catch { }
                }
            }
        }

        private void TrySetSurfacePatterns(OverrideGraphicSettings ogs, ElementId solidPatternId, Autodesk.Revit.DB.Color c)
        {
            try { ogs.SetSurfaceForegroundPatternId(solidPatternId); } catch { }
            try { ogs.SetSurfaceForegroundPatternColor(c); } catch { }
            try { ogs.SetSurfaceBackgroundPatternId(solidPatternId); } catch { }
            try { ogs.SetSurfaceBackgroundPatternColor(c); } catch { }
        }

        private void TrySetCutPatterns(OverrideGraphicSettings ogs, ElementId solidPatternId, Autodesk.Revit.DB.Color c)
        {
            try { ogs.SetCutForegroundPatternId(solidPatternId); } catch { }
            try { ogs.SetCutForegroundPatternColor(c); } catch { }
            try { ogs.SetCutBackgroundPatternId(solidPatternId); } catch { }
            try { ogs.SetCutBackgroundPatternColor(c); } catch { }
        }

        // Sinh bảng màu động theo số lượng nhóm
        private List<Autodesk.Revit.DB.Color> BuildColorPalette(int count)
        {
            var colors = new List<Autodesk.Revit.DB.Color>();
            if (count <= 0) return colors;

            for (int i = 0; i < count; i++)
            {
                double hue = (360.0 / count) * i; // chia đều 360°
                colors.Add(HslToColor(hue, 0.7, 0.5)); // saturation=0.7, lightness=0.5
            }
            return colors;
        }

        // Convert HSL → Autodesk.Revit.DB.Color
        private Autodesk.Revit.DB.Color HslToColor(double h, double s, double l)
        {
            h = h % 360;
            double c = (1 - Math.Abs(2 * l - 1)) * s;
            double x = c * (1 - Math.Abs((h / 60) % 2 - 1));
            double m = l - c / 2;

            double r1 = 0, g1 = 0, b1 = 0;
            if (h < 60) { r1 = c; g1 = x; b1 = 0; }
            else if (h < 120) { r1 = x; g1 = c; b1 = 0; }
            else if (h < 180) { r1 = 0; g1 = c; b1 = x; }
            else if (h < 240) { r1 = 0; g1 = x; b1 = c; }
            else if (h < 300) { r1 = x; g1 = 0; b1 = c; }
            else { r1 = c; g1 = 0; b1 = x; }

            byte R = (byte)((r1 + m) * 255);
            byte G = (byte)((g1 + m) * 255);
            byte B = (byte)((b1 + m) * 255);
            return new Autodesk.Revit.DB.Color(R, G, B);
        }


        public string GetName() => "ApplyCommentsHandler";
    }
    public class PDFexportHandler : IExternalEventHandler
    {
        public Document _doc { get; set; }// Thêm thuộc tính này
        public List<View3D> selectedViews { get; set; } // Thêm thuộc tính này

        public Kakoucho_Eifu _currentKakoucho_Eifu { get; set; } // Thêm thuộc tính này
        public ObservableCollection<RebarData> rebarDataList { get; set; } // Thêm thuộc tính này

        private string GetUniqueSheetNumber(Document doc, string baseNumber, int index)
        {
            string proposedNumber = $"{baseNumber} - {index:D2}";
            int suffix = 1;
            string uniqueNumber = proposedNumber;

            // Collect all existing SheetNumbers
            var existingSheetNumbers = new FilteredElementCollector(doc)
                .OfClass(typeof(ViewSheet))
                .Cast<ViewSheet>()
                .Select(sheet => sheet.SheetNumber)
                .ToHashSet();

            // Keep appending a suffix until a unique SheetNumber is found
            while (existingSheetNumbers.Contains(uniqueNumber))
            {
                uniqueNumber = $"{baseNumber} - {index:D2}-{suffix}";
                suffix++;
            }

            return uniqueNumber;
        }

        public void Execute(UIApplication app)
        {

            // Chia danh sách thành 4 nhóm (tương ứng với 4 viewport mỗi sheet)
            int k = selectedViews.Count / 4;
            int m = selectedViews.Count % 4;

            List<List<View3D>> groupedViews = new List<List<View3D>>();
            for (int i = 0; i < 4; i++)
            {
                int start = i * k + Math.Min(i, m);
                int end = (i + 1) * k + Math.Min(i + 1, m);
                groupedViews.Add(selectedViews.GetRange(start, end - start));
            }

            int numPages = groupedViews[0].Count;

            // Tìm sheet mẫu
            ViewSheet sampleSheet = new FilteredElementCollector(_doc)
                .OfClass(typeof(ViewSheet))
                .Cast<ViewSheet>()
                .FirstOrDefault(sheet => sheet.Name == "Sample Sheet");

            if (sampleSheet == null)
            {
                MessageBox.Show("Không tìm thấy Sample Sheet.");
                return;
            }

            // Lấy Title Block từ sheet mẫu
            var titleBlock = new FilteredElementCollector(_doc, sampleSheet.Id)
                .OfCategory(BuiltInCategory.OST_TitleBlocks)
                .WhereElementIsNotElementType()
                .FirstOrDefault();

            if (titleBlock == null)
            {
                MessageBox.Show("Sheet mẫu không chứa Title Block.");
                return;
            }

            ElementId titleBlockTypeId = ((FamilyInstance)titleBlock).GetTypeId();

            List<ElementId> newSheetIds = new List<ElementId>();
            using (Transaction t = new Transaction(_doc, "Create Sheets"))
            {
                t.Start();
                for (int i = 0; i < numPages; i++)
                {
                    string Kakoucho_EifuName = _currentKakoucho_Eifu.Kakoucho_EifuName;

                    // Generate unique SheetNumber
                    string uniqueSheetNumber = GetUniqueSheetNumber(_doc, "S", i + 1);

                    ViewSheet newSheet = ViewSheet.Create(_doc, titleBlockTypeId);
                    newSheet.Name = "鉄筋色分け図";
                    newSheet.SheetNumber = uniqueSheetNumber;


                    try
                    {
                        ApplyRebarDataToSheet(_doc, newSheet, rebarDataList[i], Kakoucho_EifuName);
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show($"Lỗi khi gọi ApplyRebarDataToSheet: {ex.Message}");
                    }


                    newSheetIds.Add(newSheet.Id);
                }
                t.Commit();
            }

            // Lấy Viewports từ sheet mẫu
            var sampleViewports = new FilteredElementCollector(_doc, sampleSheet.Id)
                .OfClass(typeof(Viewport))
                .Cast<Viewport>()
                .ToList();

            if (sampleViewports.Count != 4)
            {
                MessageBox.Show("Sample sheet phải có đúng 4 Viewport.");
                return;
            }

            using (Transaction t = new Transaction(_doc, "Assign Viewports"))
            {
                t.Start();
                for (int pageIndex = 0; pageIndex < numPages; pageIndex++)
                {
                    ViewSheet targetSheet = _doc.GetElement(newSheetIds[pageIndex]) as ViewSheet;

                    for (int vpIndex = 0; vpIndex < 4; vpIndex++)
                    {
                        if (groupedViews[vpIndex].Count <= pageIndex) continue;

                        View3D viewToPlace = groupedViews[vpIndex][pageIndex];
                        XYZ center = sampleViewports[vpIndex].GetBoxCenter();
                        Viewport.Create(_doc, targetSheet.Id, viewToPlace.Id, center);
                    }
                }
                t.Commit();
            }

            // Gợi ý lưu file
            string folderPath;
            string fileName;


            if (System.Windows.Application.Current == null)
            {
                MessageBox.Show("Môi trường giao diện người dùng không khả dụng. \nXuất PDF đến Desktop với tên file mặc định.");
                folderPath = Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
                fileName = $"鉄筋色分け図_{DateTime.Now:yyyyMMdd_HHmmss}.pdf";
            }
            else
            {
                Microsoft.Win32.SaveFileDialog saveFileDialog = new Microsoft.Win32.SaveFileDialog
                {
                    Filter = "PDF Files (*.pdf)|*.pdf",
                    Title = "Chọn nơi lưu PDF xuất ra",
                    FileName = "鉄筋色分け図",
                    InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.Desktop)
                };

                System.Diagnostics.Debug.WriteLine("Chuẩn bị mở SaveFileDialog...");
                bool? result = saveFileDialog.ShowDialog();
                System.Diagnostics.Debug.WriteLine($"Kết quả SaveFileDialog: {result}");

                if (result != true)
                {
                    MessageBox.Show("エラー", "Bạn chưa chọn nơi lưu PDF.");
                    return;
                }

                folderPath = Path.GetDirectoryName(saveFileDialog.FileName);
                fileName = Path.GetFileName(saveFileDialog.FileName);
            }

            // Kiểm tra quyền truy cập thư mục
            try
            {
                if (!Directory.Exists(folderPath))
                {
                    Directory.CreateDirectory(folderPath);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Không thể tạo thư mục lưu PDF: {ex.Message}");
                return;
            }

            // Thiết lập tùy chọn xuất PDF
            PDFExportOptions options = new PDFExportOptions
            {
                FileName = fileName,
                PaperFormat = ExportPaperFormat.ISO_A3,
                PaperOrientation = PageOrientationType.Landscape,
                PaperPlacement = PaperPlacementType.Center,
                Combine = true,
                ZoomType = ZoomType.Zoom,
                ZoomPercentage = 100
            };

            bool exported = _doc.Export(folderPath, newSheetIds, options);

            if (exported)
                MessageBox.Show($"Đã xuất PDF thành công.\n保存先: {Path.Combine(folderPath, fileName)}");
            else
                MessageBox.Show("Xuất PDF thất bại. Kiểm tra quyền truy cập thư mục hoặc cấu hình sheet.");
        }

        public void ApplyRebarDataToSheet(Document doc, ViewSheet sheet, RebarData data, string Kakoucho_EifuName)
        {

            Parameter pKakouchoEifuName = sheet.LookupParameter("KakouchoEifuName");
            if (pKakouchoEifuName != null && pKakouchoEifuName.StorageType == StorageType.String)
                pKakouchoEifuName.Set(Kakoucho_EifuName);

            Parameter pBango = sheet.LookupParameter("RebarData_番号");
            if (pBango != null && pBango.StorageType == StorageType.String)
                pBango.Set(data.番号);

            Parameter pSuryo = sheet.LookupParameter("RebarData_数量");
            if (pSuryo != null && pSuryo.StorageType == StorageType.String)
                pSuryo.Set($"{data.数量}本");

            Parameter pType = sheet.LookupParameter("RebarData_TypeName");
            if (pType != null && pType.StorageType == StorageType.String)
                pType.Set(data.TypeName);
        }

        public string GetName()
        {
            return "PDFexportHandler";
        }
    }
    public class DuplicateThreeDViewHandler : IExternalEventHandler
    {
        public Document _doc { get; set; }// Thêm thuộc tính này
        public ObservableCollection<RebarData> rebarDataList { get; set; } // Thêm thuộc tính này
        public List<View3D> selectedViews { get; set; } // Thêm thuộc tính này
        public void Execute(UIApplication app)
        {
            try
            {
                if (_doc == null)
                {
                    MessageBox.Show("No document!", "DEBUG", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                if (rebarDataList == null || rebarDataList.Count == 0)
                {
                    MessageBox.Show("rebarDataList rỗng hoặc null.", "DEBUG", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                if (selectedViews == null || selectedViews.Count == 0)
                {
                    MessageBox.Show("Chưa chọn View3D nào.", "DEBUG", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                // Lấy danh sách tất cả các RebarId từ tất cả nhóm
                List<ElementId> allRebarIds = rebarDataList
                    .SelectMany(data => data.RebarIds)
                    .Distinct()
                    .ToList();

                // Màu đỏ và FillPattern dạng solid
                Autodesk.Revit.DB.Color red = new Autodesk.Revit.DB.Color(255, 0, 0);
                FillPatternElement solidPattern = new FilteredElementCollector(_doc)
                    .OfClass(typeof(FillPatternElement))
                    .Cast<FillPatternElement>()
                    .FirstOrDefault(p => p.GetFillPattern().IsSolidFill);

                if (solidPattern == null)
                {
                    MessageBox.Show("Không tìm được FillPattern dạng solid.", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
                    return;
                }

                // Cài đặt override cho highlight và halftone
                OverrideGraphicSettings highlightSettings = new OverrideGraphicSettings();
                highlightSettings.SetHalftone(false);
                highlightSettings.SetSurfaceForegroundPatternId(solidPattern.Id);
                highlightSettings.SetSurfaceBackgroundPatternId(solidPattern.Id);
                highlightSettings.SetSurfaceForegroundPatternColor(red);
                highlightSettings.SetSurfaceBackgroundPatternColor(red);

                OverrideGraphicSettings halftoneSettings = new OverrideGraphicSettings();
                halftoneSettings.SetHalftone(true);

                for (int i = 0; i < rebarDataList.Count; i++)
                {
                    List<ElementId> highlightIds = rebarDataList[i].RebarIds;

                    foreach (View3D originalView in selectedViews)
                    {
                        View3D duplicatedView = null;

                        // Duplicate View
                        using (Transaction t = new Transaction(_doc, $"Duplicate View: {originalView.Name}"))
                        {
                            t.Start();
                            ElementId duplicatedViewId = originalView.Duplicate(ViewDuplicateOption.WithDetailing); //2025/06/13 sua thanh with Detailing
                            duplicatedView = _doc.GetElement(duplicatedViewId) as View3D;

                            if (duplicatedView != null)
                            {
                                string prefix;
                                if (originalView.Name.Contains("上面図"))
                                    prefix = "1.";
                                else if (originalView.Name.Contains("正面図"))
                                    prefix = "2.";
                                else if (originalView.Name.Contains("右面図"))
                                    prefix = "3.";
                                else
                                    prefix = "0.";

                                duplicatedView.Name = $"{prefix}{originalView.Name}_Rebar_{i + 1}";
                            }

                            t.Commit();
                        }

                        if (duplicatedView == null)
                        {
                            MessageBox.Show($"Không thể duplicate view từ {originalView.Name}", "Lỗi", MessageBoxButton.OK, MessageBoxImage.Error);
                            continue;
                        }

                        // Gán override cho view mới
                        using (Transaction t = new Transaction(_doc, $"Override Rebar in View: {duplicatedView.Name}"))
                        {
                            try
                            {
                                t.Start();

                                string viewName = duplicatedView.Name;
                                bool isSpecialView = viewName.Contains("上面図") || viewName.Contains("正面図") || viewName.Contains("右面図");

                                // Highlight các thanh thuộc nhóm hiện tại
                                foreach (ElementId rebarId in highlightIds)
                                {
                                    Rebar rebar = _doc.GetElement(rebarId) as Rebar;
                                    if (rebar != null)
                                    {
                                        rebar.SetUnobscuredInView(duplicatedView, true);
                                        duplicatedView.SetElementOverrides(rebar.Id, highlightSettings);
                                    }
                                }

                                // Làm mờ hoặc ẩn các thanh khác
                                foreach (ElementId rebarId in allRebarIds)
                                {
                                    if (!highlightIds.Contains(rebarId))
                                    {
                                        Rebar rebar = _doc.GetElement(rebarId) as Rebar;
                                        if (rebar != null)
                                        {
                                            if (isSpecialView)
                                            {
                                                //duplicatedView.HideElements(new List<ElementId> { rebar.Id }); 2025/06/13 lam mo thoi ko an nua
                                                rebar.SetUnobscuredInView(duplicatedView, true);
                                                duplicatedView.SetElementOverrides(rebar.Id, halftoneSettings);
                                            }
                                            else
                                            {
                                                rebar.SetUnobscuredInView(duplicatedView, true);
                                                duplicatedView.SetElementOverrides(rebar.Id, halftoneSettings);
                                            }
                                        }
                                    }
                                }

                                t.Commit();
                            }
                            catch (Exception ex)
                            {
                                t.RollBack();
                                MessageBox.Show($"Lỗi khi override View '{duplicatedView.Name}': {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
                            }
                        }
                    }
                }


                MessageBox.Show("Tạo các View thành công", "Revit", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Đã xảy ra lỗi: {ex.Message}", "Lỗi", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        public string GetName()
        {
            return "DuplicateThreeDViewHandler";
        }
    }
    public class TrackedObject<T> where T : class
    {
        private T _original; // Bản sao dữ liệu ban đầu để so sánh thay đổi
        private T _current;  // Dữ liệu hiện tại đang được theo dõi
        private INotifyPropertyChanged _currentNotifyChanged; // Để lắng nghe sự thay đổi của _current

        public event Action Changed; // Sự kiện fired khi dữ liệu bị thay đổi

        // Constructor: khởi tạo với dữ liệu ban đầu
        public TrackedObject(T initialData)
        {
            SetCurrent(initialData); // Gán dữ liệu hiện tại và đăng ký lắng nghe thay đổi
            SaveOriginal();          // Lưu snapshot ban đầu để sau này so sánh
        }

        // Property Current: dữ liệu hiện tại
        public T Current
        {
            get => _current;
            private set
            {
                if (!EqualityComparer<T>.Default.Equals(_current, value))
                {
                    // Nếu đổi Current, phải hủy đăng ký object cũ
                    UnsubscribePropertyChanged(_currentNotifyChanged);

                    _current = value;

                    // Đăng ký lắng nghe object mới
                    SubscribePropertyChanged(_current);

                    // Báo sự kiện Changed
                    Changed?.Invoke();
                }
            }
        }

        // Property Value: alias để lấy dữ liệu hiện tại (giống Current nhưng public và readonly)
        public T Value => _current;

        // Hàm để cập nhật dữ liệu hiện tại
        public void UpdateCurrent(T newData)
        {
            Current = newData;
        }

        // Hàm kiểm tra xem dữ liệu hiện tại có khác với ban đầu không
        public bool HasChanged()
        {
            var originalJson = JsonSerializer.Serialize(_original, JsonHelper.Options);
            var currentJson = JsonSerializer.Serialize(_current, JsonHelper.Options);
            return originalJson != currentJson;
        }

        // Lưu lại trạng thái hiện tại thành bản "gốc" để làm mốc
        public void SaveOriginal()
        {
            var serialized = JsonSerializer.Serialize(_current, JsonHelper.Options);
            _original = JsonSerializer.Deserialize<T>(serialized, JsonHelper.Options);
        }

        // Đăng ký lắng nghe sự kiện PropertyChanged nếu object hỗ trợ
        private void SubscribePropertyChanged(T data)
        {
            if (data is INotifyPropertyChanged npc)
            {
                _currentNotifyChanged = npc;
                _currentNotifyChanged.PropertyChanged += Current_PropertyChanged;
            }
        }

        // Hủy đăng ký sự kiện PropertyChanged nếu có
        private void UnsubscribePropertyChanged(INotifyPropertyChanged npc)
        {
            if (npc != null)
            {
                npc.PropertyChanged -= Current_PropertyChanged;
            }
            _currentNotifyChanged = null;
        }

        // Khi thuộc tính bên trong object thay đổi thì gọi sự kiện Changed
        private void Current_PropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            Changed?.Invoke();
        }

        // Hàm riêng để vừa gán Current vừa đăng ký lắng nghe
        private void SetCurrent(T data)
        {
            _current = data;
            SubscribePropertyChanged(data);
        }
    }
    public class RebarData : INotifyPropertyChanged
    {
        // Các biến private để lưu trữ giá trị của các thuộc tính
        private string _lAndW;
        private string _番号;
        private string _直径;
        private string _切寸;
        private string _数量;
        private string _定尺;
        private string _鋼種;
        private string _加工図;
        private string _ピン;
        private string _重量;
        private string _BvbsString;
        private string _RebarDataPoint;
        private string _TypeName;
        private List<ElementId> _RebarIds;
        private PointCollection _PolylinePoints;
        private List<shiftedTextPoint> _ShiftedTextPoints;
        private List<PointCollection> _ShiftedArcs;
        private List<shiftedAnglePoint> _ShiftedAnglePoints;
        // Các thuộc tính được ánh xạ từ các biến private
        public string lAndW
        {
            get => _lAndW;
            set => SetField(ref _lAndW, value);
        }
        public string 番号
        {
            get => _番号;
            set => SetField(ref _番号, value);
        }
        public string 直径
        {
            get => _直径;
            set => SetField(ref _直径, value);
        }
        public string 切寸
        {
            get => _切寸;
            set => SetField(ref _切寸, value);
        }
        public string 数量
        {
            get => _数量;
            set => SetField(ref _数量, value);
        }
        public string 定尺
        {
            get => _定尺;
            set => SetField(ref _定尺, value);
        }
        public string 鋼種
        {
            get => _鋼種;
            set => SetField(ref _鋼種, value);
        }
        public string 加工図
        {
            get => _加工図;
            set => SetField(ref _加工図, value);
        }
        public string ピン
        {
            get => _ピン;
            set => SetField(ref _ピン, value);
        }
        public string 重量
        {
            get => _重量;
            set => SetField(ref _重量, value);
        }
        public string BvbsString
        {
            get => _BvbsString;
            set => SetField(ref _BvbsString, value);
        }
        public string RebarDataPoint
        {
            get => _RebarDataPoint;
            set => SetField(ref _RebarDataPoint, value);
        }
        public string TypeName
        {
            get => _TypeName;
            set => SetField(ref _TypeName, value);
        }
        //Trong RebarData, ẩn RebarIds khỏi JSON và thêm 1 property “ảo” để(de)serialize dạng int
        //Lưu ý: JsonPropertyName("RebarIds") giúp JSON của bạn vẫn dùng khóa "RebarIds" như cũ, dù trong C# property tên khác (RebarIds_Serialized). RebarIds gốc bị [JsonIgnore] nên không tham gia (de)serialize.
        //Khi ghi JSON: nó ghi mảng int (an toàn).
        //Khi đọc JSON: nó tạo lại List<ElementId> từ các int.
        [JsonIgnore]
        public List<ElementId> RebarIds
        {
            get => _RebarIds;
            set => SetField(ref _RebarIds, value);
        }

        [JsonPropertyName("RebarIds")]
        public List<int> RebarIds_Serialized
        {
            get => RebarIds?.Select(id => id.IntegerValue).ToList() ?? new List<int>();
            set => RebarIds = value?.Select(v => new ElementId(v)).ToList() ?? new List<ElementId>();
        }
        public PointCollection PolylinePoints
        {
            get => _PolylinePoints;
            set => SetField(ref _PolylinePoints, value);
        }
        public List<shiftedTextPoint> ShiftedTextPoints
        {
            get => _ShiftedTextPoints;
            set => SetField(ref _ShiftedTextPoints, value);
        }
        public List<PointCollection> ShiftedArcs
        {
            get => _ShiftedArcs;
            set => SetField(ref _ShiftedArcs, value);
        }
        public List<shiftedAnglePoint> ShiftedAnglePoints
        {
            get => _ShiftedAnglePoints;
            set => SetField(ref _ShiftedAnglePoints, value);
        }

        // Constructor khởi tạo đối tượng với các tham số được truyền vào
        public RebarData(string data, List<Point2D> shiftedPoints, List<shiftedTextPoint> shiftedTextPoints, List<PointCollection> shiftedArcs, List<shiftedAnglePoint> shiftedAnglePoints, string bvbsString, string rebardatapoint, string typeName, List<ElementId> rebarids)
        {
            try
            {
                // Phân tích dữ liệu và gán vào các thuộc tính
                lAndW = ExtractValue(data, "@G", "@w0");
                番号 = "No." + ExtractValue(data, "@p", "@l");
                直径 = "D" + ExtractValue(data, "@d", "@g");
                切寸 = ExtractValue(data, "@l", "@n");
                数量 = ExtractValue(data, "@n", "@e");
                鋼種 = ExtractValue(data, "@g", "@s");
                ピン = ExtractValue(data, "@s", "@v");
                重量 = ExtractValue(data, "@e", "@d");
                BvbsString = bvbsString; // Lưu chuỗi BVBS
                RebarDataPoint = rebardatapoint;
                TypeName = typeName; // Lưu typename
                RebarIds = rebarids; // Lưu group rebarids

                // Chuyển các điểm được dịch sang dạng PointCollection
                PolylinePoints = new PointCollection(shiftedPoints.Select(p => new System.Windows.Point(p.X, p.Y)));
                ShiftedTextPoints = shiftedTextPoints;
                ShiftedAnglePoints = shiftedAnglePoints;
                ShiftedArcs = new List<PointCollection>();

                // Lặp qua các arc và chuyển thành PointCollection
                foreach (var arc in shiftedArcs)
                {
                    PointCollection points = new PointCollection();
                    foreach (var point in arc)
                    {
                        points.Add(new System.Windows.Point(point.X, point.Y));
                    }
                    ShiftedArcs.Add(points);
                }
            }
            catch (Exception ex)
            {
                // Hiển thị thông báo lỗi nếu có vấn đề khi phân tích dữ liệu
                MessageBox.Show($"Lỗi khi phân tích dữ liệu: {ex.Message}", "Lỗi", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        // Phương thức phụ trợ dùng để trích xuất giá trị giữa hai chuỗi bắt đầu và kết thúc
        private string ExtractValue(string data, string start, string end)
        {
            int startIndex = data.IndexOf(start);
            if (startIndex == -1)
            {
                return "";
            }

            startIndex += start.Length;
            int endIndex = data.IndexOf(end, startIndex);

            if (endIndex == -1)
            {
                return data.Substring(startIndex);
            }

            return data.Substring(startIndex, endIndex - startIndex);
        }

        // Sự kiện PropertyChanged để thông báo khi có sự thay đổi giá trị của thuộc tính
        public event PropertyChangedEventHandler PropertyChanged;

        // Phương thức giúp theo dõi sự thay đổi của các thuộc tính và thông báo đến UI
        protected bool SetField<T>(ref T field, T value, [CallerMemberName] string propertyName = "")
        {
            if (Equals(field, value)) return false;
            field = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
            return true;
        }

        // Các thuộc tính mới được thêm vào bảng điều khiển
        private string _diameter;
        private string _steelType;
        private string _quantity;
        private string _bendCount;
        private string _pin;
        private string _level;
        private List<string> _levelValues;
        private List<string> _bendValues;
        private List<string> _X_Values;
        private List<string> _Y_Values;


        // Thuộc tính Diameter
        public string Diameter
        {
            get => _diameter;
            set => SetField(ref _diameter, value);
        }

        // Thuộc tính SteelType
        public string SteelType
        {
            get => _steelType;
            set => SetField(ref _steelType, value);
        }

        // Thuộc tính Quantity
        public string Quantity
        {
            get => _quantity;
            set => SetField(ref _quantity, value);
        }

        // Thuộc tính BendCount
        public string BendCount
        {
            get => _bendCount;
            set => SetField(ref _bendCount, value);
        }

        // Thuộc tính Pin
        public string Pin
        {
            get => _pin;
            set => SetField(ref _pin, value);
        }

        // Thuộc tính Level
        public string Level
        {
            get => _level;
            set => SetField(ref _level, value);
        }

        // Thuộc tính LevelValues
        public List<string> LevelValues
        {
            get => _levelValues;
            set => SetField(ref _levelValues, value);
        }

        // Thuộc tính BendValues
        public List<string> BendValues
        {
            get => _bendValues;
            set => SetField(ref _bendValues, value);
        }

        // Thuộc tính X_Values
        public List<string> X_Values
        {
            get => _X_Values;
            set => SetField(ref _X_Values, value);
        }

        // Thuộc tính Y_Values
        public List<string> Y_Values
        {
            get => _Y_Values;
            set => SetField(ref _Y_Values, value);
        }

        // Constructor khởi tạo đối tượng với các danh sách trống
        public RebarData()
        {
            LevelValues = new List<string>();
            BendValues = new List<string>();
            X_Values = new List<string>();
            Y_Values = new List<string>();
        }
    }
    public class Point2D
    {
        public double X { get; set; }
        public double Y { get; set; }

        public Point2D(double x, double y)
        {
            X = x;
            Y = y;
        }
        public static double Distance(Point2D p1, Point2D p2)
        {
            return Math.Sqrt(Math.Pow(p1.X - p2.X, 2) + Math.Pow(p1.Y - p2.Y, 2));
        }
    }
    public class PointProcessor
    {
        private const int PNG_WIDTH = 110;  // Width of the PNG
        private const int PNG_HEIGHT = 55; // Height of the PNG

        public static List<Point2D> ProcessPointsForPng(string points)
        {
            // Chuyển đổi chuỗi điểm thành danh sách các đối tượng Point2D (double)
            var pointList = points
                .Split(';') // Tách các điểm ra bằng dấu chấm phẩy
                .Select(p =>
                {
                    var coordinates = p.Split(','); // Tách tọa độ x và y
                    double x = double.Parse(coordinates[0]); // Sử dụng double.Parse để giữ nguyên giá trị double
                    double y = double.Parse(coordinates[1]); // Sử dụng double.Parse để giữ nguyên giá trị double
                    return new Point2D(x, y); // Tạo đối tượng Point2D
                })
                .ToList();

            double minX = pointList.Min(p => p.X);
            double maxX = pointList.Max(p => p.X);
            double minY = pointList.Min(p => p.Y);
            double maxY = pointList.Max(p => p.Y);

            double width = maxX - minX;
            double height = maxY - minY;

            // Nếu chiều rộng nhỏ hơn chiều cao, xoay theo trục Y
            if (width < height)
            {
                pointList = pointList.Select(p => new Point2D(p.Y, p.X)).ToList();
            }

            // Đảo ngược trục Y để đồng bộ với hệ tọa độ của PNG
            pointList = pointList.Select(p => new Point2D(p.X, maxY - p.Y)).ToList();

            return pointList;
        }

        public static List<Point2D> TransformedPointsWithMargin(string points)
        {
            List<Point2D> pointsList = ProcessPointsForPng(points);

            double minX = pointsList.Min(p => p.X);
            double maxX = pointsList.Max(p => p.X);
            double minY = pointsList.Min(p => p.Y);
            double maxY = pointsList.Max(p => p.Y);

            double width = maxX - minX;
            double height = maxY - minY;

            // Tính tỷ lệ để thu nhỏ hình ảnh cho vừa với kích thước PNG và giữ nguyên tỷ lệ
            double scale = (width != 0 && height != 0) ? Math.Min(PNG_WIDTH / width, PNG_HEIGHT / height) : 1;

            // Tính lại tọa độ của các điểm sau khi scale
            var transformedPoints = pointsList
                .Select(p => new Point2D((p.X - minX) * scale, (p.Y - minY) * scale))
                .ToList();

            // Tính offset để căn giữa hình ảnh
            double offsetX = (PNG_WIDTH - width * scale) / 2;
            double offsetY = (PNG_HEIGHT - height * scale) / 2;

            // Dịch chuyển điểm vẽ vào trong khung margin và căn giữa
            var transformedPointsWithMargin = transformedPoints
                .Select(p => new Point2D(p.X + offsetX, p.Y + offsetY))
                .ToList();

            return transformedPointsWithMargin;
        }

    }
    public class RebarProcessor
    {
        public static (List<List<Point2D>>, List<List<Point2D>>) ExtractLinesFromPoints(List<Point2D> pointsList)
        {
            int mid1 = pointsList.Count / 2;
            int mid2 = mid1;

            List<Point2D> mid1Points = pointsList.Take(mid1).ToList();
            List<Point2D> mid2Points = pointsList.Skip(mid2).ToList();

            List<List<Point2D>> insideLines = new List<List<Point2D>>();
            List<List<Point2D>> outsideLines = new List<List<Point2D>>();

            for (int i = 0; i < mid1Points.Count - 1; i += 22)
            {
                insideLines.Add(new List<Point2D> { mid1Points[i], mid1Points[i + 1] });
            }

            for (int i = 0; i < mid2Points.Count - 1; i += 22)
            {
                outsideLines.Add(new List<Point2D> { mid2Points[i], mid2Points[i + 1] });
            }

            // Đảo ngược danh sách outside_lines
            outsideLines.Reverse();
            for (int i = 0; i < outsideLines.Count; i++)
            {
                outsideLines[i].Reverse();
            }

            return (insideLines, outsideLines);
        }

        public static (List<Point2D>, List<int>, List<int>) ProcessText(
            List<List<Point2D>> insideLines,
            List<List<Point2D>> outsideLines,
            string lAndW)
        {
            List<Point2D> listText = new List<Point2D>();

            // Chuyển MatchCollection thành IEnumerable<Match> trước khi dùng Select()
            List<int> listL = Regex.Matches(lAndW, @"l(\d+)")
                                   .Cast<Match>()
                                   .Select(m => int.Parse(m.Groups[1].Value))
                                   .ToList();

            List<int> listW = Regex.Matches(lAndW, @"w(-?\d+)")
                                   .Cast<Match>()
                                   .Select(m => int.Parse(m.Groups[1].Value))
                                   .ToList();

            Point2D hook = new Point2D(0, 0);

            for (int idx = 0; idx < insideLines.Count; idx++)
            {
                var lineIn = insideLines[idx];
                var lineOut = outsideLines[idx];

                Point2D p1In = lineIn[0], p2In = lineIn[1];
                Point2D p1Out = lineOut[0], p2Out = lineOut[1];

                double midXIn = Math.Round((p1In.X + p2In.X) / 2, 2);
                double midYIn = Math.Round((p1In.Y + p2In.Y) / 2, 2);
                double midXOut = Math.Round((p1Out.X + p2Out.X) / 2, 2);
                double midYOut = Math.Round((p1Out.Y + p2Out.Y) / 2, 2);

                double textX = 0, textY = 0;

                if (idx == 0)
                {
                    if (midYOut > midYIn)
                    {
                        if (midXOut == midXIn)
                        {
                            textX = midXOut - 12; //sang trai
                            textY = midYOut; //xuong duoi
                        }
                        else if (midXOut > midXIn)
                        {
                            textX = midXOut + 2; //sang phai
                            textY = midYOut; //xuong duoi
                        }
                        else
                        {
                            textX = midXOut - 27; //sang trai
                            textY = midYOut; //xuong duoi
                        }
                    }
                    else if (midYOut < midYIn)
                    {
                        if (midXOut == midXIn)
                        {
                            textX = midXOut - 12; //sang trai
                            textY = midYOut - 18; //len tren
                        }
                        else if (midXOut > midXIn)
                        {
                            textX = midXOut + 2; //sang phai
                            textY = midYOut - 18; //len tren
                        }
                        else
                        {
                            textX = midXOut - 27; //sang trai
                            textY = midYOut - 18; //len tren
                        }
                    }
                    else
                    {
                        if (midXOut > midXIn)
                        {
                            textX = midXOut + 2; //sang phai
                            textY = midYOut - 5; // len tren
                        }
                        else
                        {
                            textX = midXOut - 27; //sang trai
                            textY = midYOut - 5; // len tren
                        }
                    }

                    if (listW.Count == 5 && listW.SequenceEqual(new List<int> { 135, 90, 90, 90, 135 }))
                    {
                        if (p1In.Y >= p2In.Y)//xuong duoi
                        {
                            if (p1In.X >= p2In.X)
                            {
                                textX = p1In.X + 2; //sang phai
                                textY = p1In.Y; //xuong duoi
                            }
                            else
                            {
                                textX = p1In.X - 27; //sang trai
                                textY = p1In.Y; //xuong duoi
                            }
                        }
                        else // len tren
                        {
                            if (p1In.X >= p2In.X)
                            {
                                textX = p1In.X + 2; //sang phai
                                textY = p1In.Y - 18; //len tren
                            }
                            else
                            {
                                textX = p1In.X - 27; //sang trai
                                textY = p1In.Y - 18; //len tren
                            }
                        }
                        hook = new Point2D(textX, textY);
                    }
                }
                else
                {
                    int angle = listW[idx - 1];

                    if (angle < 0)
                    {
                        if (midYOut > midYIn)
                        {
                            if (midXOut == midXIn)
                            {
                                textX = midXOut - 12; //sang trai
                                textY = midYOut - 18; //len tren
                            }
                            else if (midXOut > midXIn)
                            {
                                textX = midXOut - 27; //sang trai
                                textY = midYOut - 18; //len tren
                            }
                            else
                            {
                                textX = midXOut + 2; //sang phai
                                textY = midYOut - 18; //len tren
                            }
                        }
                        else if (midYOut < midYIn)
                        {
                            if (midXOut == midXIn)
                            {
                                textX = midXOut - 12; //sang trai
                                textY = midYOut; //xuong duoi
                            }
                            else if (midXOut > midXIn)
                            {
                                textX = midXOut - 27; //sang trai
                                textY = midYOut; //xuong duoi
                            }
                            else
                            {
                                textX = midXOut + 2; //sang phai
                                textY = midYOut; //xuong duoi
                            }
                        }
                        else
                        {
                            if (midXOut > midXIn)
                            {
                                textX = midXOut - 27; //sang trai
                                textY = midYOut - 5; // len tren
                            }
                            else
                            {
                                textX = midXOut + 2; //sang phai
                                textY = midYOut - 5; // len tren
                            }
                        }
                    }
                    else
                    {
                        if (midYOut > midYIn)
                        {
                            if (midXOut == midXIn)
                            {
                                textX = midXOut - 12; //sang trai
                                textY = midYOut; //xuong duoi
                            }
                            else if (midXOut > midXIn)
                            {
                                textX = midXOut + 2; //sang phai
                                textY = midYOut; //xuong duoi
                            }
                            else
                            {
                                textX = midXOut - 27; //sang trai
                                textY = midYOut; //xuong duoi
                            }
                        }
                        else if (midYOut < midYIn)
                        {
                            if (midXOut == midXIn)
                            {
                                textX = midXOut - 12; //sang trai
                                textY = midYOut - 18; //len tren
                            }
                            else if (midXOut > midXIn)
                            {
                                textX = midXOut + 2; //sang phai
                                textY = midYOut - 18; //len tren
                            }
                            else
                            {
                                textX = midXOut - 27; //sang trai
                                textY = midYOut - 18; //len tren
                            }
                        }
                        else
                        {
                            if (midXOut > midXIn)
                            {
                                textX = midXOut + 2; //sang phai
                                textY = midYOut - 5; // len tren
                            }
                            else
                            {
                                textX = midXOut - 27; //sang trai
                                textY = midYOut - 5; // len tren
                            }
                        }
                    }

                    if (listW.Count == 5 && idx == listL.Count - 1 && listW.SequenceEqual(new List<int> { 135, 90, 90, 90, 135 }))
                    {
                        textX = hook.X;
                        textY = hook.Y;
                    }
                }

                listText.Add(new Point2D(textX, textY));

            }

            return (listText, listL, listW);
        }
    }
    public class shiftedTextPoint
    {
        public double X { get; set; }
        public double Y { get; set; }
        public string Text { get; set; } // Lưu trữ giá trị từ listL
    }
    public class shiftedAnglePoint
    {
        public double X { get; set; }
        public double Y { get; set; }
        public string Text { get; set; } // Lưu trữ giá trị từ newListW
        public string w { get; set; } // 2025/04/17

        public string X_ { get; set; } // Offset X để chỉnh vị trí text
        public string Y_ { get; set; } // Offset Y để chỉnh vị trí text
    }
    public static class StringUtils
    {
        public static string ExtractValue(string data, string start, string end)
        {
            int startIndex = data.IndexOf(start);
            if (startIndex == -1)
            {
                return "";  // Nếu không tìm thấy start, trả về chuỗi rỗng
            }

            startIndex += start.Length;
            int endIndex = data.IndexOf(end, startIndex);

            if (endIndex == -1)
            {
                return data.Substring(startIndex); // Nếu không tìm thấy end, lấy phần còn lại
            }

            return data.Substring(startIndex, endIndex - startIndex);
        }
    }
    public class AngleProcessor
    {
        public static (List<List<Point2D>>, List<Point2D>, List<int>) ExtractAngleLines(List<List<Point2D>> insideLines, List<List<Point2D>> outsideLines, List<int> listW)
        {
            List<List<Point2D>> newAngleArcs = new List<List<Point2D>>();
            List<Point2D> listAngle = new List<Point2D>();
            List<int> newListW = new List<int>(); // Danh sách các góc cần hiển thị
            List<List<List<Point2D>>> newList = new List<List<List<Point2D>>>();
            List<Point2D> intersections = new List<Point2D>();
            List<double> radiusList = new List<double>();
            List<Point2D> BList = new List<Point2D>();
            List<Point2D> CList = new List<Point2D>();

            // Luôn thêm tất cả các góc vào newListW, không lọc
            for (int i = 0; i < listW.Count; i++)
            {
                newList.Add(listW[i] > 0
                    ? new List<List<Point2D>> { insideLines[i], insideLines[i + 1] }
                    : new List<List<Point2D>> { outsideLines[i], outsideLines[i + 1] });

                newListW.Add(listW[i]); // Thêm tất cả các góc vào newListW
            }

            foreach (var sublist in newList)
            {
                var A = sublist[0][0];
                var B = sublist[0][1];
                var C = sublist[1][0];
                var D = sublist[1][1];

                var intersection = LineIntersection(A, B, C, D);
                double radius = Point2D.Distance(intersection, B) + 3;

                intersections.Add(intersection);
                radiusList.Add(radius);
                BList.Add(B);
                CList.Add(C);
            }

            for (int i = 0; i < intersections.Count; i++)
            {
                var center = intersections[i];
                double radius = radiusList[i];
                var B = BList[i];
                var C = CList[i];

                int sweepAngle = 180 - Math.Abs(newListW[i]);

                var vectorCenterB = new Point2D(B.X - center.X, B.Y - center.Y);
                var vectorCenterC = new Point2D(C.X - center.X, C.Y - center.Y);

                double crossProduct = vectorCenterB.X * vectorCenterC.Y - vectorCenterB.Y * vectorCenterC.X;
                double startAngle = Math.Atan2(B.Y - center.Y, B.X - center.X) * (180 / Math.PI);
                double endAngle = startAngle + (crossProduct > 0 ? sweepAngle : -sweepAngle);

                var points = InterpolateArc(center, radius, startAngle, endAngle, 20);
                newAngleArcs.Add(points);

                var textPos = points[10];
                double textX = textPos.X, textY = textPos.Y;

                double vectorX = textX - center.X;
                double vectorY = textY - center.Y;

                if (vectorX < 0 && vectorY < 0) { textX -= 10; textY -= 12; }
                else if (vectorX > 0 && vectorY < 0) { textX -= 2; textY -= 12; }
                else if (vectorX < 0 && vectorY > 0) { textX -= 10; textY += 1; }
                else if (vectorX > 0 && vectorY > 0) { textX -= 2; textY += 1; }

                listAngle.Add(new Point2D(textX, textY));
            }

            return (newAngleArcs, listAngle, newListW);
        }

        private static Point2D LineIntersection(Point2D A, Point2D B, Point2D C, Point2D D)
        {
            double a1 = B.Y - A.Y;
            double b1 = A.X - B.X;
            double c1 = a1 * A.X + b1 * A.Y;

            double a2 = D.Y - C.Y;
            double b2 = C.X - D.X;
            double c2 = a2 * C.X + b2 * C.Y;

            double determinant = a1 * b2 - a2 * b1;
            if (determinant == 0) return new Point2D(0, 0);

            double x = (b2 * c1 - b1 * c2) / determinant;
            double y = (a1 * c2 - a2 * c1) / determinant;

            return new Point2D(x, y);
        }

        private static List<Point2D> InterpolateArc(Point2D center, double radius,
                                                    double startAngle, double endAngle, int numPoints)
        {
            List<Point2D> points = new List<Point2D>();
            double angleStep = (endAngle - startAngle) / numPoints;

            for (int i = 0; i <= numPoints; i++)
            {
                double angle = startAngle + i * angleStep;
                double radian = angle * (Math.PI / 180);
                double x = center.X + radius * Math.Cos(radian);
                double y = center.Y + radius * Math.Sin(radian);
                points.Add(new Point2D(x, y));
            }

            return points;
        }
    }
}
