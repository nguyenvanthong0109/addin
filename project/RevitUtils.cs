using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Structure;
using Autodesk.Revit.UI;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using Rebar = Autodesk.Revit.DB.Structure.Rebar;

namespace RevitProjectDataAddin
{
    public static class RevitUtils
    {
        public static List<string> GetRebarData(UIDocument uidoc,Document doc, View currentView, FilterType filterType, out List<ElementId> rebarIDs, out List<string> typeNames,out List<List<ElementId>> groupedRebarIDs)
        {
            rebarIDs = new List<ElementId>();
            groupedRebarIDs = new List<List<ElementId>>(); // Danh sách chứa các nhóm rebar IDs
            typeNames = new List<string>(); // <-- khởi tạo danh sách
            FilteredElementCollector collector;

            switch (filterType)
            {
                case FilterType.プロジェクト内の全ての鉄筋を取得する:
                    collector = new FilteredElementCollector(doc)
                        .OfCategory(BuiltInCategory.OST_Rebar)
                        .WhereElementIsNotElementType();
                    break;

                case FilterType.現在のビュー内の全ての鉄筋を取得する:
                    collector = new FilteredElementCollector(doc, currentView.Id)
                        .OfCategory(BuiltInCategory.OST_Rebar)
                        .WhereElementIsNotElementType();
                    break;

                case FilterType.選択中の鉄筋を取得する:
                    if (uidoc != null)
                    {
                        var selected = uidoc.Selection.GetElementIds();
                        if (selected == null || selected.Count == 0)
                        {
                            MessageBox.Show("選択されている鉄筋はありません。", "お知らせ", MessageBoxButton.OK, MessageBoxImage.Information);
                            return new List<string>(); // trả về danh sách rỗng
                        }
                        collector = new FilteredElementCollector(doc, selected)
                            .OfCategory(BuiltInCategory.OST_Rebar)
                            .WhereElementIsNotElementType();
                    }
                    else
                    {
                        collector = new FilteredElementCollector(doc, currentView.Id)
                            .OfCategory(BuiltInCategory.OST_Rebar)
                            .WhereElementIsNotElementType();
                    }
                    break;

                case FilterType.フィルターに基づいて鉄筋を取得する:
                    {
                        // Tạo ParameterValueProvider cho parameter "Comments"
                        var paramProvider = new ParameterValueProvider(new ElementId(BuiltInParameter.ALL_MODEL_INSTANCE_COMMENTS));

                        // Tạo FilterRule: Comments == "bvbs"
                        var rule = new FilterStringRule(
                            paramProvider,
                            new FilterStringEquals(),
                            "bvbs"
                        );

                        // Tạo ElementParameterFilter từ rule
                        var commentFilter = new ElementParameterFilter(rule);

                        // Áp dụng filter vào collector
                        collector = new FilteredElementCollector(doc)
                            .OfCategory(BuiltInCategory.OST_Rebar)
                            .WhereElementIsNotElementType()
                            .WherePasses(commentFilter);
                        if (!collector.Any())
                        {
                            MessageBox.Show("「Comments = bvbs」に一致する結果が見つかりませんでした。", "お知らせ", MessageBoxButton.OK, MessageBoxImage.Information);
                            return new List<string>(); // trả về danh sách rỗng
                        }
                    }
                    break;

                default:
                    // fallback: current view
                    collector = new FilteredElementCollector(doc, currentView.Id)
                        .OfCategory(BuiltInCategory.OST_Rebar)
                        .WhereElementIsNotElementType();
                    break;
            }

            List<(Rebar rebar, double BarNominalDiameter, string rebarLine, string barTypeName, int quantity, double Length, string PrivateBlock)> rebarData = new List<(Rebar, double, string, string, int, double, string)>();

            foreach (Element elem in collector)
            {
                Rebar rebar = elem as Rebar;
                if (rebar == null) continue;

                List<double> lengths = new List<double>();
                List<double> lengths_arc = new List<double>();
                List<int> angles = new List<int>();

                bool hasArc = false;
                bool has3D = false;
                bool isUMAsameDirection = false;
                bool isUMAOppositeDirection = false;
                bool isUMA = false;
                XYZ normal = null;
                XYZ unit_normal = null;
                double length_arc = 0;
                double epsilon = 1e-10; // Giá trị rất nhỏ để kiểm tra gần bằng 0

                // Lấy đường kính thanh thép
                RebarBarType barType = doc.GetElement(rebar.GetTypeId()) as RebarBarType;
                string barTypeName = barType.Name;
                double BarModelDiameter = (barType.BarModelDiameter) * 304.8;
                double BarNominalDiameter = (barType.BarNominalDiameter) * 304.8;
                double offset = (BarModelDiameter / 2);
                double pin = (barType.StandardBendDiameter) * 304.8;

                // Lấy đường cong trung tâm của thanh thép
                IList<Curve> centerCurves = rebar.GetCenterlineCurves(false, false, false, MultiplanarOption.IncludeOnlyPlanarCurves, 0);
                Curve firstCurve = centerCurves[0];
                Line first_line = firstCurve as Line;

                if (first_line == null)
                {
                    TaskDialog.Show("Lỗi", "Đoạn đầu tiên không phải là một đường thẳng.");
                    continue;
                }

                foreach (Curve curve in centerCurves)
                {
                    if (curve is Arc) hasArc = true;
                }

                XYZ origin = first_line.GetEndPoint(0);

                if (!hasArc)
                {
                    XYZ direction = (first_line.GetEndPoint(1) - origin).Normalize();
                    unit_normal = Math.Abs(direction.Z) > 0.0001 ? direction.CrossProduct(XYZ.BasisX).Normalize() : direction.CrossProduct(XYZ.BasisZ).Normalize();
                    pin = 0;
                }
                else
                {
                    Arc arc = centerCurves.OfType<Arc>().First();
                    normal = arc.Normal;
                    unit_normal = normal.Normalize();

                    foreach (Arc otherArc in centerCurves.OfType<Arc>().Skip(1)) // Bỏ qua cung đầu tiên
                    {
                        // Tính góc giữa vector pháp tuyến của cung hiện tại và cung khác
                        double dotProduct = unit_normal.DotProduct(otherArc.Normal.Normalize());
                        dotProduct = Math.Max(-1, Math.Min(1, dotProduct));
                        double angleRadians = Math.Acos(dotProduct);  // Góc tính bằng radian
                        double angleDegrees = angleRadians * (180.0 / Math.PI);  // Chuyển đổi sang độ
                        //TaskDialog.Show("has3D", $"{angleDegrees}");

                        if (angleDegrees != 0 && angleDegrees != 180)
                        {
                            has3D = true;
                            break; // Dừng lại khi đã tìm thấy 2 vector pháp tuyến không cùng phương
                        }
                    }
                }

                if (has3D) //kiem tra neu co phai la loai thep UMA hay khong
                {
                    if (centerCurves.Count == 9)
                    {
                        // Kiểm tra nếu các Curve thứ 2, 4, 6, 8 đều là Arc
                        if (centerCurves[1] is Arc arc2 && centerCurves[3] is Arc arc4 &&
                            centerCurves[5] is Arc arc6 && centerCurves[7] is Arc arc8)
                        {
                            // Lấy vector pháp tuyến của các Arc 2, 4, 6, 8
                            XYZ normal2 = arc2.Normal.Normalize();
                            XYZ normal4 = arc4.Normal.Normalize();
                            XYZ normal6 = arc6.Normal.Normalize();
                            XYZ normal8 = arc8.Normal.Normalize();

                            // Bước 4: Kiểm tra nếu normal2 và normal8 có cùng phương (cùng chiều hoặc ngược chiều)
                            double dotProduct28 = normal2.DotProduct(normal8);
                            bool isSameDirection28 = Math.Abs(dotProduct28 - 1) < 1e-5;  // Cùng chiều
                            bool isOppositeDirection28 = Math.Abs(dotProduct28 + 1) < 1e-5;  // Ngược chiều

                            // Bước 5: Kiểm tra nếu normal4 và normal6 có cùng phương cùng chiều
                            double dotProduct46 = normal4.DotProduct(normal6);
                            bool isSameDirection46 = Math.Abs(dotProduct46 - 1) < 1e-5; // Cùng chiều

                            // Kiểm tra xem normal2 vuông góc với cả normal4 và normal6
                            bool isPerpendicularTo4 = Math.Abs(normal2.DotProduct(normal4)) < 1e-5;
                            bool isPerpendicularTo6 = Math.Abs(normal2.DotProduct(normal6)) < 1e-5;

                            // Kiểm tra các điều kiện và gán giá trị tương ứng
                            if (isOppositeDirection28 && isPerpendicularTo4 && isPerpendicularTo6 && isSameDirection46)
                            {
                                isUMAsameDirection = true; //vector 2 va vector 8 nguoc chieu nhau la cung phia
                            }

                            if (isSameDirection28 && isPerpendicularTo4 && isPerpendicularTo6 && isSameDirection46)
                            {
                                isUMAOppositeDirection = true; //vector 2 va vector 8 cung chieu nhau la nguoc phia
                            }
                            // Nếu một trong hai điều kiện trên đúng, thì isUMA = true
                            if (isUMAsameDirection || isUMAOppositeDirection)
                            {
                                isUMA = true;
                            }
                        }
                    }
                }

                if (has3D && (!isUMAsameDirection && !isUMAOppositeDirection)) // Nếu có 3D nhưng không phải thép UMA thì bỏ qua
                {
                    // Zoom vào thanh thép để người dùng có thể thấy
                    uidoc.ShowElements(rebar);

                    // Chọn thanh thép để dễ phân biệt
                    uidoc.Selection.SetElementIds(new List<ElementId> { rebar.Id });

                    // Hiển thị cảnh báo cho người dùng
                    TaskDialog.Show("Cảnh báo", $"Thanh thép với ID {rebar.Id} không được hỗ trợ và sẽ không được liệt kê.");
                    continue;
                }

                foreach (Curve curve in centerCurves)
                {
                    if (curve is Line line)
                    {
                        double distance = line.GetEndPoint(0).DistanceTo(line.GetEndPoint(1));
                        lengths.Add(distance * 304.8);  // Tính length theo inch
                    }
                    else if (curve is Arc arc)
                    {
                        XYZ center = arc.Center;
                        XYZ startArc = arc.GetEndPoint(0);
                        XYZ endArc = arc.GetEndPoint(1);
                        XYZ Normal = arc.Normal;
                        double radius = (arc.Radius) * 304.8;

                        XYZ startVector = (startArc - center).Normalize();
                        XYZ endVector = (endArc - center).Normalize();
                        double dotProduct = startVector.DotProduct(endVector);
                        dotProduct = Math.Max(-1, Math.Min(1, dotProduct));
                        double angleRadians = Math.Acos(dotProduct);
                        int angle = (int)Math.Round(angleRadians * (180.0 / Math.PI));
                        XYZ crossProduct = startVector.CrossProduct(endVector);
                        bool isSameWay = Normal.DotProduct(normal) > 0;
                        bool isSameDirection = Normal.DotProduct(normal) == 1;
                        bool PerpendicularWay = Normal.DotProduct(normal) == 0;
                        if (crossProduct.IsZeroLength())
                        {
                            if (dotProduct > 0)
                            {
                                angleRadians = 0;
                            }
                            else
                            {
                                angleRadians = Math.PI;
                            }
                        }

                        if ((Math.PI - angleRadians) <= Math.PI / 2)
                        {
                            length_arc = radius + offset;
                        }
                        else
                        {
                            double length_arc_0 = radius + offset;
                            // Tính toán giá trị của tangens
                            double tanValue = Math.Tan(Math.PI / 180 * (90 - angleRadians * 180 / Math.PI / 2));
                            if (Math.Abs(tanValue) < epsilon)
                            {
                                // Nếu gần 0, xử lý đặc biệt
                                tanValue = 1; // Ví dụ: đặt giá trị Tangen = 1
                            }
                            length_arc = length_arc_0 / tanValue;
                        }

                        lengths_arc.Add(length_arc);
                        if (isUMAOppositeDirection)//neu la UMA nguoc phia ( vector 2 va vector 8 cung chieu), nhung ma angle thi can nguoc nhau
                        {
                            // Tìm arc cuối cùng trong danh sách
                            Arc lastArc = centerCurves.OfType<Arc>().LastOrDefault();

                            if (isSameDirection && arc == lastArc)
                            {
                                angle = -angle;
                            }
                            //if (PerpendicularWay) //neu uon theo 3D thi thiet dat angle la so duong
                            //{
                            //    angle = Math.Abs(angle);
                            //}
                        }
                        else if (isUMAsameDirection)
                        {
                            //neu la UMAsameDirection thi giu nguyen tat ca angle la so duong nhu mac dinh
                        }
                        else //khong phai UMA ma la 2D thi tinh nhu thuong
                        {
                            if (!isSameWay)
                            {
                                angle = -angle;
                            }
                        }
                        angles.Add(angle);
                    }
                }

                // Tính toán danh sách l_and_w
                List<string> L_and_W = GenerateRebarList(angles, lengths, lengths_arc);
                string l_and_w = string.Join("@", L_and_W);

                // Cấu trúc chuỗi kết quả theo mẫu BVBS
                string rebarLine = CreateRebarLine(rebar, BarNominalDiameter, pin, l_and_w);
                int quantity = rebar.Quantity;
                double totalLength = (rebar.TotalLength) * 304.8;
                double Length = Math.Round((totalLength / quantity), MidpointRounding.AwayFromZero);
                string PrivateBlock = "";
                if (isUMA)
                {
                    PrivateBlock = "@PtSEGOPT;o0;o1;o1;o0;o0";
                }

                rebarData.Add((rebar, BarNominalDiameter, rebarLine, barTypeName, quantity, Length, PrivateBlock));
            }

            // Sắp xếp theo đường kính, sau đó nhóm theo l_and_w
            var groupedRebars = rebarData
                .OrderBy(r => r.BarNominalDiameter)
                .ThenBy(r => r.Length)
                .GroupBy(r => (r.rebarLine, r.barTypeName))
                .ToList();

            List<string> sortedRebars = new List<string>();
            int numbering = 1;

            foreach (var group in groupedRebars)
            {
                // Nhóm lại số lượng thép và tính toán lại giá trị e
                int totalQuantity = group.Sum(r => r.quantity);
                int Length = (int)group.First().Length;
                int BarNominalDiameter = (int)group.First().BarNominalDiameter;
                ElementId rebarID = group.First().rebar.Id;
                ElementId typeId = group.First().rebar.GetTypeId();
                RebarBarType rebarType = doc.GetElement(typeId) as RebarBarType;
                string typeName = rebarType.Name;

                // Tính toán lại giá trị e sau khi tổng hợp số lượng
                double e = CalculateWeight(totalQuantity, Length, BarNominalDiameter);

                // Tạo chuỗi cho nhóm và thêm vào danh sách sortedRebars
                string groupLine = $"BF2D@Hj@r@i@p{numbering}@l{Length}@n{totalQuantity}@e{e:F2}";

                // Lấy rebarLine đầu tiên trong nhóm
                string rebarLine = group.First().rebarLine;

                // Thêm phần thông tin còn lại từ rebarLine của nhóm
                string checkLine = groupLine + rebarLine + "@w0@C";

                int ip = CalculateIP(checkLine);

                // Thêm phần thông tin còn lại từ IP
                string bvbsLine = checkLine + $"{ip}@";


                sortedRebars.Add(bvbsLine); // Thêm một dòng duy nhất cho cả nhóm
                rebarIDs.Add(rebarID);
                typeNames.Add(typeName); // <-- thêm tên type vào danh sách
                numbering++; // Sau mỗi nhóm, tăng số thứ tự lên
                // Lấy danh sách tất cả các ElementId trong nhóm và thêm vào danh sách chính
                List<ElementId> groupIds = group.Select(r => r.rebar.Id).ToList();
                groupedRebarIDs.Add(groupIds);
            }

            return sortedRebars;
        }

        internal static (List<string>, List<bool>, List<bool>, List<bool>) GetRebarDataPoints(Document doc, List<ElementId> rebarIDs)
        {
            // Lọc các Rebar có Id thuộc danh sách rebarIDs
            FilteredElementCollector collector = new FilteredElementCollector(doc)
                .OfCategory(BuiltInCategory.OST_Rebar)
                .WhereElementIsNotElementType();

            // Chuyển đổi collector thành danh sách và lọc theo danh sách rebarIDs
            List<Element> filteredRebars = collector.ToList()
                .Where(e => rebarIDs.Contains(e.Id))
                .OrderBy(e => rebarIDs.IndexOf(e.Id)) // Sắp xếp theo thứ tự của rebarIDs
                .ToList();

            // Tạo danh sách kết quả để lưu trữ dữ liệu các điểm 2D của các Rebar
            List<string> rebarDataPoints = new List<string>();
            List<bool> checkUMA = new List<bool>();
            List<bool> checkUMAOppositeDirection = new List<bool>();
            List<bool> checkRightLegAtFront = new List<bool>();

            foreach (Element elem in filteredRebars)
            {
                Rebar rebar = elem as Rebar;
                if (rebar == null) continue;

                // Lấy hình học của Rebar
                GeometryElement geometryElement = rebar.get_Geometry(new Options());

                // Tạo danh sách các điểm (để truyền vào Python)
                List<string> points3D = new List<string>();
                List<string> points3D_left = new List<string>();
                List<string> points3D_right = new List<string>();
                List<string> points2D = new List<string>();
                Line first_line = null;
                bool hasArc = false; // Biến kiểm tra xem có Arc hay không
                                     // Khai bao vector pháp tuyến (normal)
                bool has3D = false;
                bool isUMAsameDirection = false;
                bool isUMAOppositeDirection = false;
                bool isUMA = false;
                bool RightLegAtBehind = false;
                XYZ normal = null;
                XYZ unit_normal = null;
                XYZ help = null;
                // Tìm đoạn line có chiều dài dài nhất trong các đường thẳng của thanh thép
                double maxLength = 0;
                Line longestLine = null;

                // Lấy đường kính thanh thép
                RebarBarType barType = doc.GetElement(rebar.GetTypeId()) as RebarBarType;
                double barDiameter = barType.BarModelDiameter; // feet
                double offset = (barDiameter / 2); // feet

                // Lấy đường cong trung tâm của thanh thép
                IList<Curve> centerCurves = rebar.GetCenterlineCurves(false, false, false, MultiplanarOption.IncludeOnlyPlanarCurves, 0);

                // Lấy đường cong đầu tiên (line)
                Curve firstCurve = centerCurves[0];

                if (firstCurve is Line firstline)
                {
                    first_line = firstline;
                    // Xử lý tiếp với first_line
                }
                else
                {
                    TaskDialog.Show("Lỗi", "Đoạn đầu tiên không phải là một đường thẳng.");
                }

                //Xac dinh trong centerCurves co ton tai Arc hay khong
                foreach (Curve curve in centerCurves)
                {
                    if (curve is Arc arc)
                    {
                        hasArc = true;
                    }
                    else if (curve is Line line)
                    {
                        double length = line.Length;  // Lấy chiều dài của đoạn line
                        if (length > maxLength)
                        {
                            maxLength = length;
                            longestLine = line;  // Lưu lại đoạn line có chiều dài dài nhất
                        }
                    }
                }

                // Xác định mặt phẳng tham chiếu
                XYZ origin = first_line.GetEndPoint(0);  // Điểm gốc tọa độ cục bộ
                XYZ xAxis, yAxis;

                if (hasArc == false)
                {
                    // Lấy điểm đầu và điểm cuối của first_line
                    XYZ endPoint = first_line.GetEndPoint(1);
                    XYZ direction = (endPoint - origin).Normalize(); // Hướng của first_line


                    if (Math.Abs(direction.Z) > 0.0001)
                    {
                        unit_normal = direction.CrossProduct(XYZ.BasisX).Normalize();
                    }
                    else
                    {
                        unit_normal = direction.CrossProduct(XYZ.BasisZ).Normalize();
                    }

                }
                else
                {
                    // Nếu có Arc, dùng mặt phẳng chứa Arc
                    Arc arc = centerCurves.OfType<Arc>().First();  // Lấy cung đầu tiên
                    XYZ center = arc.Center;
                    XYZ startArc = arc.GetEndPoint(0);
                    XYZ endArc = arc.GetEndPoint(1);
                    normal = arc.Normal;
                    unit_normal = normal.Normalize();

                    foreach (Arc otherArc in centerCurves.OfType<Arc>().Skip(1)) // Bỏ qua cung đầu tiên
                    {
                        // Tính góc giữa vector pháp tuyến của cung hiện tại và cung khác
                        double dotProduct = unit_normal.DotProduct(otherArc.Normal.Normalize());
                        dotProduct = Math.Max(-1, Math.Min(1, dotProduct));
                        double angleRadians = Math.Acos(dotProduct);  // Góc tính bằng radian
                        double angleDegrees = angleRadians * (180.0 / Math.PI);  // Chuyển đổi sang độ
                        //TaskDialog.Show("has3D", $"{angleDegrees}");

                        if (angleDegrees != 0 && angleDegrees != 180)
                        {
                            has3D = true;
                            break; // Dừng lại khi đã tìm thấy 2 vector pháp tuyến không cùng phương
                        }
                    }

                }

                if (has3D) //kiem tra neu co phai la loai thep UMA hay khong
                {
                    if (centerCurves.Count == 9)
                    {
                        // Kiểm tra nếu các Curve thứ 2, 4, 6, 8 đều là Arc
                        if (centerCurves[1] is Arc arc2 && centerCurves[3] is Arc arc4 &&
                            centerCurves[5] is Arc arc6 && centerCurves[7] is Arc arc8)
                        {
                            // Lấy vector pháp tuyến của các Arc 2, 4, 6, 8
                            XYZ normal2 = arc2.Normal.Normalize();
                            XYZ normal4 = arc4.Normal.Normalize();
                            XYZ normal6 = arc6.Normal.Normalize();
                            XYZ normal8 = arc8.Normal.Normalize();

                            // Lấy direction của centerCurves[4] (Giả sử centerCurves[4] là Line hoặc Curve)
                            XYZ direction4 = (centerCurves[4] as Curve)?.GetEndPoint(1) - (centerCurves[4] as Curve)?.GetEndPoint(0);
                            direction4 = direction4.Normalize();

                            // Kiểm tra nếu normal2 có ngược chiều với direction của centerCurves[4]
                            double dotProduct2_4 = normal2.DotProduct(direction4);
                            bool isSameDirection2_4 = Math.Abs(dotProduct2_4 + 1) < 1e-5;  // Ngược chiều

                            // Bước 4: Kiểm tra nếu normal2 và normal8 có cùng phương (cùng chiều hoặc ngược chiều)
                            double dotProduct28 = normal2.DotProduct(normal8);
                            bool isSameDirection28 = Math.Abs(dotProduct28 - 1) < 1e-5;  // Cùng chiều
                            bool isOppositeDirection28 = Math.Abs(dotProduct28 + 1) < 1e-5;  // Ngược chiều

                            // Bước 5: Kiểm tra nếu normal4 và normal6 có cùng phương cùng chiều
                            double dotProduct46 = normal4.DotProduct(normal6);
                            bool isSameDirection46 = Math.Abs(dotProduct46 - 1) < 1e-5; // Cùng chiều

                            // Kiểm tra xem normal2 vuông góc với cả normal4 và normal6
                            bool isPerpendicularTo4 = Math.Abs(normal2.DotProduct(normal4)) < 1e-5;
                            bool isPerpendicularTo6 = Math.Abs(normal2.DotProduct(normal6)) < 1e-5;

                            // Kiểm tra các điều kiện và gán giá trị tương ứng
                            if (isSameDirection28 && isPerpendicularTo4 && isPerpendicularTo6 && isSameDirection46)
                            {
                                isUMAsameDirection = true;
                            }

                            if (isOppositeDirection28 && isPerpendicularTo4 && isPerpendicularTo6 && isSameDirection46)
                            {
                                isUMAOppositeDirection = true;
                            }
                            // Nếu một trong hai điều kiện trên đúng, thì isUMA = true
                            if (isUMAsameDirection || isUMAOppositeDirection)
                            {
                                isUMA = true;
                            }
                            // Kiểm tra nếu normal2 có ngược chiều với direction của centerCurves[4]
                            if (isSameDirection2_4)
                            {
                                // Nếu có ngược chiều, chan phai cua UMA nam phia truoc
                                RightLegAtBehind = true;
                            }
                        }
                    }
                }

                if (has3D && (!isUMAsameDirection && !isUMAOppositeDirection)) //neu la has3D ma khong phai la loai thep uma thi bo qua rebar element
                {
                    continue;
                }


                if (isUMAsameDirection)
                {
                    // Lấy danh sách điểm 2D của UMAsameDirection
                    var points2d = RightLegAtBehind ? UMA2dpoints.rightUMAcungchieunguocphiaPoints : UMA2dpoints.UMAcungchieunguocphiaPoints;

                    // Chuyển danh sách points2d thành chuỗi với các điểm được phân cách bằng dấu ";"
                    string pointsstr = string.Join(";", points2d);

                    // Thêm chuỗi điểm 2D vào rebarDataPoints
                    rebarDataPoints.Add(pointsstr);
                    checkUMA.Add(isUMA);
                    checkUMAOppositeDirection.Add(isUMAOppositeDirection);
                    checkRightLegAtFront.Add(RightLegAtBehind);
                    continue;
                }
                else if (isUMAOppositeDirection)
                {
                    // Lấy danh sách điểm 2D của UMAOppositeDirection
                    var points2d = RightLegAtBehind ? UMA2dpoints.rightUMAnguocchieucungphiaPoints : UMA2dpoints.UMAnguocchieucungphiaPoints;

                    // Chuyển danh sách points2d thành chuỗi với các điểm được phân cách bằng dấu ";"
                    string pointsstr = string.Join(";", points2d);

                    // Thêm chuỗi điểm 2D vào rebarDataPoints
                    rebarDataPoints.Add(pointsstr);
                    checkUMA.Add(isUMA);
                    checkUMAOppositeDirection.Add(isUMAOppositeDirection);
                    checkRightLegAtFront.Add(RightLegAtBehind);

                    continue;
                }
                else //la 2d binh thuong thi them cho co gia tri
                {
                    checkUMA.Add(false);
                    checkUMAOppositeDirection.Add(false);
                    checkRightLegAtFront.Add(false);
                }


                // Xác định xAxis và yAxis theo mặt phẳng chuẩn
                xAxis = longestLine.Direction.Normalize();  // Trục X theo hướng của Line đầu tiên
                yAxis = unit_normal.CrossProduct(xAxis).Normalize(); // Trục Y vuông góc với X

                foreach (Curve curve in centerCurves)
                {
                    if (curve is Line line)
                    {
                        XYZ start = line.GetEndPoint(0);
                        XYZ end = line.GetEndPoint(1);
                        help = start;

                        // Lấy hướng của Line
                        XYZ lineDirection = (end - start).Normalize();

                        // Tính tích có hướng giữa unit_normal của Arc và hướng của Line để có offset_normal chính xác
                        XYZ offset_normal = unit_normal.CrossProduct(lineDirection).Normalize();

                        // Tính toán các điểm mép ngoài và trong bằng cách cộng/trừ offset với vector pháp tuyến
                        XYZ startLeft = start + offset_normal * offset;
                        XYZ endLeft = end + offset_normal * offset;

                        XYZ startRight = start - offset_normal * offset;
                        XYZ endRight = end - offset_normal * offset;

                        // Chuyển tọa độ từ feet sang mm và thêm vào danh sách
                        points3D_left.Add($"{startLeft.X * 304.8},{startLeft.Y * 304.8},{startLeft.Z * 304.8}");
                        points3D_left.Add($"{endLeft.X * 304.8},{endLeft.Y * 304.8},{endLeft.Z * 304.8}");
                        points3D_right.Add($"{startRight.X * 304.8},{startRight.Y * 304.8},{startRight.Z * 304.8}");
                        points3D_right.Add($"{endRight.X * 304.8},{endRight.Y * 304.8},{endRight.Z * 304.8}");
                    }
                    else if (curve is Arc arc)
                    {
                        // Lấy thông tin cung tròn
                        XYZ center = arc.Center;
                        XYZ startArc = arc.GetEndPoint(0);
                        XYZ endArc = arc.GetEndPoint(1);
                        XYZ Normal = arc.Normal;
                        double radius = arc.Radius; // feet

                        // Tính vector từ center đến start và end trong không gian 3D
                        XYZ startVector = (startArc - center).Normalize();
                        XYZ endVector = (endArc - center).Normalize();

                        // Tính cosine của góc giữa startVector và endVector
                        double dotProduct = startVector.DotProduct(endVector);
                        dotProduct = Math.Max(-1, Math.Min(1, dotProduct));
                        double angleRadians = Math.Acos(dotProduct); // Góc trong không gian 3D (theo radian)

                        // Xác định chiều quay (ngược chiều kim đồng hồ hay chiều kim đồng hồ) bằng tích có hướng
                        XYZ crossProduct = startVector.CrossProduct(endVector);
                        bool isSameWay = Normal.DotProduct(normal) > 0; //chi ap dung cho hinh dang thep 2D

                        if (crossProduct.IsZeroLength())
                        {
                            XYZ helpVector = (help - startArc).Normalize();
                            XYZ helpcrossProduct = helpVector.CrossProduct(startVector);
                            if (dotProduct > 0)
                            {
                                angleRadians = 0;
                            }
                            else
                            {
                                if (helpcrossProduct.DotProduct(Normal) > 0)
                                {
                                    angleRadians = Math.PI;
                                }
                                else
                                {
                                    angleRadians = -Math.PI;
                                }
                            }

                        }
                        else
                        {
                            if (crossProduct.DotProduct(Normal) < 0)
                            {
                                angleRadians = -angleRadians; // Điều chỉnh góc nếu quay theo chiều kim đồng hồ
                            }
                        }

                        // Sử dụng phép quay quanh pháp tuyến để nội suy
                        int numPoints = 20; // Số lượng điểm trên cung tròn
                        for (int i = 0; i < numPoints; i++)
                        {
                            // Tính tỉ lệ nội suy giữa start và end
                            double t = (i + 0.5) / (double)(numPoints);

                            // Tính góc nội suy dựa trên tỷ lệ t
                            double angle = t * angleRadians;  // Nội suy góc giữa start và end

                            // Tạo ma trận quay quanh vector pháp tuyến
                            Transform rotation = Transform.CreateRotation(Normal, angle);

                            // Xoay vector startVector để nội suy điểm trên cung tròn
                            XYZ interpolatedVector = rotation.OfVector(startVector);

                            // Áp dụng quy tắc cho left và right tùy vào chiều quay
                            XYZ leftPoint, rightPoint;
                            if (isSameWay)
                            {
                                // Ngược chiều kim đồng hồ
                                leftPoint = center + interpolatedVector * (radius - offset);  // left - offset
                                rightPoint = center + interpolatedVector * (radius + offset);  // right + offset
                            }
                            else
                            {
                                // Theo chiều kim đồng hồ
                                leftPoint = center + interpolatedVector * (radius + offset);  // left + offset
                                rightPoint = center + interpolatedVector * (radius - offset);  // right - offset
                            }

                            // Chuyển tọa độ từ feet sang mm và thêm vào danh sách
                            points3D_left.Add($"{leftPoint.X * 304.8},{leftPoint.Y * 304.8},{leftPoint.Z * 304.8}");
                            points3D_right.Add($"{rightPoint.X * 304.8},{rightPoint.Y * 304.8},{rightPoint.Z * 304.8}");
                        }

                    }
                }

                // Đảo ngược thứ tự của danh sách điểm mép trong trước khi tổng hợp de hinh ve polyline thanh thep lien mach
                points3D_right.Reverse();

                // Tổng hợp lại vào danh sách chung
                points3D.AddRange(points3D_left);
                points3D.AddRange(points3D_right);


                foreach (string pointStr in points3D)
                {
                    // Chuyển chuỗi "x,y,z" thành XYZ
                    string[] coords = pointStr.Split(',');
                    if (coords.Length != 3) continue;

                    double x = double.Parse(coords[0]) / 304.8;  // Chuyển mm → feet
                    double y = double.Parse(coords[1]) / 304.8;
                    double z = double.Parse(coords[2]) / 304.8;

                    XYZ point = new XYZ(x, y, z);

                    // Chuyển sang hệ tọa độ cục bộ
                    XYZ relative = point - origin;
                    double localX = relative.DotProduct(xAxis);
                    double localY = relative.DotProduct(yAxis);

                    // Thêm điểm 2D vào danh sách (đổi feet → mm)
                    points2D.Add($"{localX * 304.8},{localY * 304.8}");
                }
                string pointsStr = string.Join(";", points2D);
                // Thêm danh sách điểm 2D của từng rebar vào danh sách kết quả
                rebarDataPoints.Add(pointsStr);

            }

            return (rebarDataPoints, checkUMA, checkUMAOppositeDirection, checkRightLegAtFront);
        }


        // Phương thức GenerateRebarList để tạo danh sách l_and_w
        private static List<string> GenerateRebarList(List<int> angles, List<double> lengths, List<double> lengths_arc)
        {
            List<string> L_and_W = new List<string>();

            for (int i = 0; i < lengths.Count; i++)
            {
                double length_arc1 = (i == 0) ? 0 : lengths_arc[i - 1];
                double length_arc2 = (i >= lengths_arc.Count) ? 0 : lengths_arc[i];
                double total_length = length_arc1 + lengths[i] + length_arc2;
                L_and_W.Add($"l{Math.Round(total_length, MidpointRounding.AwayFromZero)}");

                if (i < angles.Count)
                {
                    L_and_W.Add($"w{angles[i]}");
                }
            }

            return L_and_W;
        }

        // Các phương thức phụ trợ như CreateRebarLine, CalculateWeight, CalculateIP vẫn giữ nguyên
        // Cũng có thể thêm những phương thức bạn cần vào đây
        internal static int CalculateIP(string checkLine)
        {
            // Tính tổng giá trị ASCII của từng ký tự trong checkLine
            int sum = checkLine.Sum(c => (int)c);

            // Tính IP theo công thức
            int ip = 96 - (sum % 32);

            return ip;

        }

        private static string CreateRebarLine(Rebar rebar, double BarNominalDiameter, double pin, string l_and_w)
        {
            string material = GetMaterial(BarNominalDiameter);
            string pinString = pin == 0 ? "" : pin.ToString();


            return $"@d{(int)BarNominalDiameter}@g{material}@s{pinString}@v@a@G{l_and_w}";
        }

        internal static double CalculateWeight(int quantity, double Length, double BarNominalDiameter)
        {
            var densityFactors = new Dictionary<int, double>
        {
        { 10, 0.56 },
        { 13, 0.995 },
        { 16, 1.56 },
        { 19, 2.25 },
        { 22, 3.04 },
        { 25, 3.98 },
        { 29, 5.04 },
        { 32, 6.23 },
        { 35, 7.51 },
        { 38, 8.95 },
        { 41, 10.5 },
        { 51, 15.9 }
        };

            // Lấy giá trị từ dictionary, nếu không tìm thấy thì mặc định là 1.0
            double densityFactor = densityFactors.ContainsKey((int)BarNominalDiameter)
                ? densityFactors[(int)BarNominalDiameter]
                : 1.0;
            return quantity * Length * densityFactor / 1000;
        }

        internal static string GetMaterial(double BarNominalDiameter)
        {
            int diameter = (int)BarNominalDiameter;
            if (diameter == 10 || diameter == 13 || diameter == 16)
                return "SD295";
            else if (diameter == 19 || diameter == 22 || diameter == 25)
                return "SD345";
            else if (diameter == 29 || diameter == 32 || diameter == 35 || diameter == 38)
                return "SD390";
            else
                return "";
        }

        public static (List<string>, double) manualExtractor(List<double> LevelValues, List<double> BendValues, double diameter_, double pin_, ManualType manualinputtype_)
        {
            var diameterToModelDiameter = new Dictionary<double, double>
            {
                { 10, 11 },
                { 13, 14 },
                { 16, 18 },
                { 19, 21 },
                { 22, 25 },
                { 25, 28 },
                { 29, 33 },
                { 32, 36 },
                { 35, 40 },
                { 38, 43 }
            };

            // Dữ liệu đầu vào (nhập tay)
            List<double> lineLengths = LevelValues;  // Đơn vị mm
            List<double> arcAngles = BendValues;  // Độ
            double diameter = diameter_;  // Đường kính thép (mm)
            double pin = pin_;
            double modelDiameter = diameterToModelDiameter.ContainsKey(diameter)
                ? diameterToModelDiameter[diameter]
                : diameter; // fallback nếu không có trong dictionary

            double offsetValue = modelDiameter / 2;
            double radius = pin / 2 + offsetValue;   // Bán kính arc
            ManualType manualinputtype = manualinputtype_;

            List<XYZ> points2D, points2D_left, points2D_right;

            // Tạo danh sách kết quả để lưu trữ dữ liệu các điểm 2D của các Rebar
            List<string> rebarDataPoints = new List<string>();

            // Hàm sinh lại hình dạng thép với giá trị lineLengths mới
            void GenerateRebarGeometry(List<double> inputLineLengths)
            {
                XYZ startPoint = new XYZ(0, 0, 0);
                XYZ currentDirection = new XYZ(1, 0, 0);
                XYZ lastPoint = startPoint;

                points2D = new List<XYZ> { startPoint };
                points2D_left = new List<XYZ> { OffsetPoint(startPoint, currentDirection, offsetValue) };
                points2D_right = new List<XYZ> { OffsetPoint(startPoint, currentDirection, -offsetValue) };

                for (int i = 0; i < inputLineLengths.Count; i++)
                {
                    double lineLength = inputLineLengths[i];
                    XYZ newLineEnd = lastPoint + currentDirection * lineLength;
                    points2D.Add(newLineEnd);
                    points2D_left.Add(OffsetPoint(newLineEnd, currentDirection, offsetValue));
                    points2D_right.Add(OffsetPoint(newLineEnd, currentDirection, -offsetValue));
                    lastPoint = newLineEnd;

                    if (i < arcAngles.Count)
                    {
                        double angle = arcAngles[i] * (Math.PI / 180);
                        XYZ center = lastPoint + (angle > 0 ? 1 : -1) * (XYZ.BasisZ).CrossProduct(currentDirection) * radius;
                        XYZ vectorToEndLastLine = (lastPoint - center).Normalize();

                        int numPoints = 20;
                        List<XYZ> arcPoints = new List<XYZ>();
                        List<XYZ> arcPoints_left = new List<XYZ>();
                        List<XYZ> arcPoints_right = new List<XYZ>();

                        for (int j = 0; j < numPoints; j++)
                        {
                            double t = (j + 0.5) / numPoints;
                            double arcAngle = t * angle;
                            Transform rotation = Transform.CreateRotation(XYZ.BasisZ, arcAngle);
                            XYZ rotatedVector = rotation.OfVector(vectorToEndLastLine.Normalize());
                            XYZ arcPoint = center + rotatedVector * radius;
                            arcPoints.Add(arcPoint);

                            XYZ leftArcPoint, rightArcPoint;
                            if (angle > 0)
                            {
                                leftArcPoint = center + rotatedVector * (radius - offsetValue);
                                rightArcPoint = center + rotatedVector * (radius + offsetValue);
                            }
                            else
                            {
                                leftArcPoint = center + rotatedVector * (radius + offsetValue);
                                rightArcPoint = center + rotatedVector * (radius - offsetValue);
                            }
                            arcPoints_left.Add(leftArcPoint);
                            arcPoints_right.Add(rightArcPoint);
                        }

                        points2D.AddRange(arcPoints);
                        points2D_left.AddRange(arcPoints_left);
                        points2D_right.AddRange(arcPoints_right);

                        Transform finalRotation = Transform.CreateRotation(XYZ.BasisZ, angle);
                        XYZ rotatedFinalVector = finalRotation.OfVector(vectorToEndLastLine.Normalize());
                        XYZ newLineStart = center + rotatedFinalVector * radius;

                        points2D.Add(newLineStart);
                        if (angle > 0)
                        {
                            points2D_left.Add(center + rotatedFinalVector * (radius - offsetValue));
                            points2D_right.Add(center + rotatedFinalVector * (radius + offsetValue));
                        }
                        else
                        {
                            points2D_left.Add(center + rotatedFinalVector * (radius + offsetValue));
                            points2D_right.Add(center + rotatedFinalVector * (radius - offsetValue));
                        }

                        XYZ vectorToStartNewLine = (newLineStart - center).Normalize();
                        XYZ crossProduct = vectorToEndLastLine.CrossProduct(vectorToStartNewLine).Normalize();

                        currentDirection = crossProduct.IsZeroLength() ? -currentDirection : crossProduct.CrossProduct(vectorToStartNewLine).Normalize();
                        lastPoint = newLineStart;
                    }
                }
            }

            // 1. Sinh dữ liệu lần đầu
            GenerateRebarGeometry(lineLengths);

            // 2. Cập nhật lại `lineLengths` nếu ManualType.外外寸法で鉄筋長さを入力する
            if (manualinputtype == ManualType.外外寸法で鉄筋長さを入力する)
            {
                List<double> newLineLengths = new List<double>();
                List<List<XYZ>> points2D_left_line = new List<List<XYZ>>();
                List<List<XYZ>> points2D_right_line = new List<List<XYZ>>();

                for (int i = 0; i < lineLengths.Count; i++)
                {
                    int startIndex = i * 22;
                    int endIndex = i * 22 + 1;

                    points2D_left_line.Add(new List<XYZ> { points2D_left[startIndex], points2D_left[endIndex] });
                    points2D_right_line.Add(new List<XYZ> { points2D_right[startIndex], points2D_right[endIndex] });
                }

                for (int i = 0; i < lineLengths.Count; i++)
                {
                    double offsetBefore = 0;
                    double offsetAfter = 0;

                    if (i > 0)
                    {
                        double prevAngle = arcAngles[i - 1];
                        bool useRight = prevAngle > 0;

                        // Tính giao điểm cho bên trái
                        XYZ intersectionBeforeLeft = FindIntersection(
                            points2D_left_line[i - 1][0], points2D_left_line[i - 1][1],  // AB
                            points2D_left_line[i][0], points2D_left_line[i][1]           // CD
                        );

                        // Tính giao điểm cho bên phải
                        XYZ intersectionBeforeRight = FindIntersection(
                            points2D_right_line[i - 1][0], points2D_right_line[i - 1][1],  // AB
                            points2D_right_line[i][0], points2D_right_line[i][1]           // CD
                        );

                        // Chọn giao điểm dựa trên useRight
                        XYZ intersectionBefore = useRight ? intersectionBeforeRight : intersectionBeforeLeft;

                        // Tính offset nếu góc trước nhỏ hơn 90 độ
                        if (prevAngle < 90 && prevAngle > -90)
                        {
                            offsetBefore = (useRight ? points2D_right_line[i][0] : points2D_left_line[i][0])
                                .DistanceTo(intersectionBefore);
                        }
                        else
                        {
                            offsetBefore = radius + offsetValue;
                        }
                    }

                    if (i < lineLengths.Count - 1)
                    {
                        double nextAngle = arcAngles[i];
                        bool useRight = nextAngle > 0;

                        // Tính giao điểm cho bên trái
                        XYZ intersectionAfterLeft = FindIntersection(
                            points2D_left_line[i][0], points2D_left_line[i][1],           // CD
                            points2D_left_line[i + 1][0], points2D_left_line[i + 1][1]    // FG
                        );

                        // Tính giao điểm cho bên phải
                        XYZ intersectionAfterRight = FindIntersection(
                            points2D_right_line[i][0], points2D_right_line[i][1],         // CD
                            points2D_right_line[i + 1][0], points2D_right_line[i + 1][1]  // FG
                        );

                        // Chọn giao điểm dựa trên useRight
                        XYZ intersectionAfter = useRight ? intersectionAfterRight : intersectionAfterLeft;

                        // Tính offset nếu góc sau nhỏ hơn 90 độ
                        if (nextAngle < 90 && nextAngle > -90)
                        {
                            offsetAfter = (useRight ? points2D_right_line[i][1] : points2D_left_line[i][1])
                                .DistanceTo(intersectionAfter);
                        }

                        else
                        {
                            offsetAfter = radius + offsetValue;
                        }
                    }

                    newLineLengths.Add(lineLengths[i] - offsetBefore - offsetAfter);
                }

                // Cập nhật lại lineLengths với giá trị mới
                lineLengths = newLineLengths;

                // 3. Chạy lại quá trình sinh điểm với lineLengths mới
                GenerateRebarGeometry(lineLengths);
            }

            // Đảo ngược điểm phải sau khi xử lý
            points2D_right.Reverse();
            List<XYZ> points2d = new List<XYZ>();
            points2d.AddRange(points2D_left);
            points2d.AddRange(points2D_right);

            // Tìm đoạn dài nhất
            int longestIndex = FindLongestIndex(lineLengths);
            XYZ startPointNew = points2D_left[longestIndex * 22];
            XYZ endPointNew = points2D_left[longestIndex * 22 + 1];

            // Thiết lập hệ tọa độ mới
            XYZ xAxis = (endPointNew - startPointNew).Normalize();
            XYZ yAxis = XYZ.BasisZ.CrossProduct(xAxis).Normalize();

            // Chuyển đổi tọa độ về hệ tọa độ mới
            List<XYZ> transformedPoints = TransformPointsToNewAxis(points2d, XYZ.Zero, xAxis, yAxis);

            //Chiều dài thực tế của rebar
            double totalRebarLength = CalculateRebarLength(lineLengths, arcAngles, radius);

            // Chuyển đổi danh sách XYZ thành danh sách string
            List<string> transformedPointsStr = transformedPoints.Select(p => $"{p.X},{p.Y}").ToList();
            string pointsStr = string.Join(";", transformedPointsStr);
            // Thêm danh sách điểm 2D của từng rebar vào danh sách kết quả
            rebarDataPoints.Add(pointsStr);

            return (rebarDataPoints, totalRebarLength);
        }

        private static int FindLongestIndex(List<double> lineLengths)
        {
            double maxLength = double.MinValue;
            int longestIndex = -1;
            for (int i = 0; i < lineLengths.Count; i++)
            {
                if (lineLengths[i] > maxLength)
                {
                    maxLength = lineLengths[i];
                    longestIndex = i;
                }
            }
            return longestIndex;
        }

        private static List<XYZ> TransformPointsToNewAxis(List<XYZ> points, XYZ origin, XYZ xAxis, XYZ yAxis)
        {
            List<XYZ> transformedPoints = new List<XYZ>();
            foreach (XYZ point in points)
            {
                XYZ relative = point - origin;
                double xNew = relative.DotProduct(xAxis);
                double yNew = relative.DotProduct(yAxis);
                transformedPoints.Add(new XYZ(xNew, yNew, 0));
            }
            return transformedPoints;
        }

        private static void ExportToDXF(string filePath, List<XYZ> points2D)
        {
            using (StreamWriter sw = new StreamWriter(filePath))
            {
                sw.WriteLine("0\nSECTION\n2\nHEADER\n0\nENDSEC");
                sw.WriteLine("0\nSECTION\n2\nTABLES\n0\nENDSEC");
                sw.WriteLine("0\nSECTION\n2\nBLOCKS\n0\nENDSEC");
                sw.WriteLine("0\nSECTION\n2\nENTITIES");

                sw.WriteLine("0\nPOLYLINE\n8\n0\n66\n1");
                foreach (var point in points2D)
                {
                    sw.WriteLine("0\nVERTEX\n8\n0\n10\n" + (point.X) + "\n20\n" + (point.Y) + "\n30\n0.0");
                }
                sw.WriteLine("0\nSEQEND\n0\nENDSEC\n0\nEOF");
            }
        }

        private static XYZ OffsetPoint(XYZ point, XYZ direction, double offset)
        {
            XYZ perpendicular = XYZ.BasisZ.CrossProduct(direction).Normalize();
            return point + perpendicular * offset;
        }

        private static XYZ FindIntersection(XYZ A, XYZ B, XYZ C, XYZ D)
        {
            double a1 = B.Y - A.Y;
            double b1 = A.X - B.X;
            double c1 = a1 * A.X + b1 * A.Y;

            double a2 = D.Y - C.Y;
            double b2 = C.X - D.X;
            double c2 = a2 * C.X + b2 * C.Y;

            double determinant = a1 * b2 - a2 * b1;

            // Kiểm tra nếu hai đường thẳng song song (determinant gần bằng 0)
            if (Math.Abs(determinant) < 1e-6)
            {
                return null; // Không có giao điểm
            }
            else
            {
                double x = (b2 * c1 - b1 * c2) / determinant;
                double y = (a1 * c2 - a2 * c1) / determinant;
                return new XYZ(x, y, 0);
            }
        }
        private static double CalculateRebarLength(List<double> lineLengths, List<double> arcAngles, double radius)
        {
            double totalLength = 0;

            // Cộng tổng chiều dài các đoạn thẳng
            foreach (double length in lineLengths)
            {
                totalLength += length;
            }

            // Cộng tổng chiều dài các cung tròn
            for (int i = 0; i < arcAngles.Count; i++)
            {
                double angleRad = arcAngles[i] * (Math.PI / 180);
                double arcLength = radius * Math.Abs(angleRad); // Độ dài cung = R * góc (radian)
                totalLength += arcLength;
            }
            double roundedtotalLength = Math.Round(totalLength, 0);
            return roundedtotalLength;
        }

    }
}
