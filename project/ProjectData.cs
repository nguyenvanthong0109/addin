using Autodesk.Revit.DB;
using PdfSharp.Pdf.Filters;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;

namespace RevitProjectDataAddin
{
    public class ProjectData : INotifyPropertyChanged
    {
        private string _id;
        private string _projectName;
        private BVBS _bvbs;
        private BVBS1 _bvbs1;

        public string Id
        {
            get => _id;
            set => SetField(ref _id, value);
        }

        public string ProjectName
        {
            get => _projectName;
            set => SetField(ref _projectName, value);
        }

        public BVBS Bvbs
        {
            get => _bvbs;
            set => SetField(ref _bvbs, value);
        }
        public BVBS1 Bvbs1
        {
            get => _bvbs1;
            set => SetField(ref _bvbs1, value);
        }

        public event PropertyChangedEventHandler PropertyChanged;

        protected bool SetField<T>(ref T field, T value, [CallerMemberName] string propName = "")
        {
            if (Equals(field, value)) return false;
            field = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propName));
            return true;
        }
    }

    public class BVBS : INotifyPropertyChanged
    {
        private string _id;
        private string _settingName;

        private FilterType _revitfilter = FilterType.現在のビュー内の全ての鉄筋を取得する;


        private ManualType _manual = ManualType.外外寸法で鉄筋長さを入力する;

        public BVBS()
        {
            Id = Guid.NewGuid().ToString(); // hoặc một logic sinh ID riêng
            SettingName = "samplesetting";
            Revitfilter = FilterType.現在のビュー内の全ての鉄筋を取得する;
            ManualInput = ManualType.外外寸法で鉄筋長さを入力する;
        }

        public string Id
        {
            get => _id;
            set => SetField(ref _id, value);
        }

        public string SettingName
        {
            get => _settingName;
            set => SetField(ref _settingName, value);
        }

        public FilterType Revitfilter
        {
            get => _revitfilter;
            set
            {
                if (SetField(ref _revitfilter, value))
                {
                    // Cập nhật lại các thuộc tính IsXXX khi thay đổi
                    PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(AllInProject)));
                    PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(AllInCurrentView)));
                    PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(SelectedOnly)));
                    PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ByParameter)));
                }
            }
        }

        public ManualType ManualInput
        {
            get => _manual;
            set
            {
                if (SetField(ref _manual, value))
                {
                    PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(OuterToOuter)));
                    PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(BySegments)));
                }
            }
        }

        public bool AllInProject
        {
            get => Revitfilter == FilterType.プロジェクト内の全ての鉄筋を取得する;
            set { if (value) Revitfilter = FilterType.プロジェクト内の全ての鉄筋を取得する; }
        }

        public bool AllInCurrentView
        {
            get => Revitfilter == FilterType.現在のビュー内の全ての鉄筋を取得する;
            set { if (value) Revitfilter = FilterType.現在のビュー内の全ての鉄筋を取得する; }
        }

        public bool SelectedOnly
        {
            get => Revitfilter == FilterType.選択中の鉄筋を取得する;
            set { if (value) Revitfilter = FilterType.選択中の鉄筋を取得する; }
        }

        public bool ByParameter
        {
            get => Revitfilter == FilterType.フィルターに基づいて鉄筋を取得する;
            set { if (value) Revitfilter = FilterType.フィルターに基づいて鉄筋を取得する; }
        }

        public bool OuterToOuter
        {
            get => ManualInput == ManualType.外外寸法で鉄筋長さを入力する;
            set { if (value) ManualInput = ManualType.外外寸法で鉄筋長さを入力する; }
        }

        public bool BySegments
        {
            get => ManualInput == ManualType.直線寸法で鉄筋長さを入力する;
            set { if (value) ManualInput = ManualType.直線寸法で鉄筋長さを入力する; }
        }

        public event PropertyChangedEventHandler PropertyChanged;

        protected bool SetField<T>(ref T field, T value, [CallerMemberName] string propName = "")
        {
            if (Equals(field, value)) return false;
            field = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propName));
            return true;
        }
    }

    public class BVBS1 : INotifyPropertyChanged
    {
        private List<Kakoucho_Eifu> _listkakoucho_eifu;

        public List<Kakoucho_Eifu> ListKakoucho_Eifu
        {
            get => _listkakoucho_eifu;
            set => SetField(ref _listkakoucho_eifu, value);
        }

        public event PropertyChangedEventHandler PropertyChanged;

        protected bool SetField<T>(ref T field, T value, [CallerMemberName] string propName = "")
        {
            if (Equals(field, value)) return false;
            field = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propName));
            return true;
        }

    }

    public class Kakoucho_Eifu : INotifyPropertyChanged
    {
        private string _id;
        private string _kakoucho_eifuName;
        private string _createdBy;
        private string _lastupdatedBy;
        private DateTime _updatedAt;
        private ObservableCollection<RebarData> _storagerebardatalist;
        private KakouMetadata _kakoumetadata;
        private ManualType _usedinputtype = ManualType.外外寸法で鉄筋長さを入力する;
        private FilterType _usedFilter;

        public Kakoucho_Eifu()
        {
            // Khởi tạo để tránh lỗi null
            KakouMetadata = new KakouMetadata();
            StorageRebarDataList = new ObservableCollection<RebarData>();
        }

        public Kakoucho_Eifu(Document _doc, ManualType manualInput, FilterType usedfilter) : this()
        {
            Id = Guid.NewGuid().ToString();
            Kakoucho_EifuName = "新しい加工帳・絵符";
            CreatedBy = _doc.Application.Username;
            LastUpdatedBy = _doc.Application.Username;
            UpdatedAt = DateTime.Now;
            UsedInputType = manualInput;
            UsedFilter = usedfilter;
        }

        public string Id
        {
            get => _id;
            set => SetField(ref _id, value);
        }

        public string Kakoucho_EifuName
        {
            get => _kakoucho_eifuName;
            set => SetField(ref _kakoucho_eifuName, value);
        }

        public string CreatedBy
        {
            get => _createdBy;
            set => SetField(ref _createdBy, value);
        }

        public string LastUpdatedBy
        {
            get => _lastupdatedBy;
            set => SetField(ref _lastupdatedBy, value);
        }

        public DateTime UpdatedAt
        {
            get => _updatedAt;
            set => SetField(ref _updatedAt, value);
        }

        public ObservableCollection<RebarData> StorageRebarDataList
        {
            get => _storagerebardatalist;
            set
            {
                if (SetField(ref _storagerebardatalist, value))
                {
                    // Nghe sự kiện khi List mới được gán
                    ListenNestedList(_storagerebardatalist);
                }
            }
        }

        public KakouMetadata KakouMetadata
        {
            get => _kakoumetadata;
            set
            {
                if (SetField(ref _kakoumetadata, value))
                {
                    // Nghe sự kiện khi Metadata mới được gán
                    ListenNestedObject(_kakoumetadata);
                }
            }
        }

        public ManualType UsedInputType
        {
            get => _usedinputtype;
            set => SetField(ref _usedinputtype, value);
        }

        public FilterType UsedFilter
        {
            get => _usedFilter;
            set => SetField(ref _usedFilter, value);
        }

        public event PropertyChangedEventHandler PropertyChanged;

        protected bool SetField<T>(ref T field, T value, [CallerMemberName] string propName = "")
        {
            if (Equals(field, value)) return false;
            field = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propName));
            return true;
        }

        protected void OnPropertyChanged(string propName)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propName));
        }

        // --- 📌 Deep Tracking ---

        /// <summary>
        /// Nghe sự kiện PropertyChanged của object con.
        /// Khi object con thay đổi, raise lại PropertyChanged ở cấp cha (Kakoucho_Eifu).
        /// </summary>
        private void ListenNestedObject(INotifyPropertyChanged nestedObject)
        {
            if (nestedObject == null) return;
            nestedObject.PropertyChanged += (s, e) =>
            {
                // Khi object con thay đổi bất kỳ property nào, thông báo rằng object cha cũng thay đổi
                OnPropertyChanged(nameof(KakouMetadata));
            };
        }

        /// <summary>
        /// Nghe tất cả các phần tử trong list nếu chúng hỗ trợ INotifyPropertyChanged.
        /// </summary>
        private void ListenNestedList(ObservableCollection<RebarData> list)
        {
            if (list == null) return;

            // Lắng nghe sự kiện PropertyChanged cho các phần tử trong danh sách
            foreach (var item in list)
            {
                if (item is INotifyPropertyChanged notifyItem)
                {
                    notifyItem.PropertyChanged += (s, e) =>
                    {
                        // Khi bất kỳ RebarData thay đổi, fire lại sự kiện PropertyChanged của StorageRebarDataList
                        OnPropertyChanged(nameof(StorageRebarDataList));
                    };
                }
            }

            // Lắng nghe sự kiện CollectionChanged cho ObservableCollection để theo dõi khi thay đổi danh sách
            list.CollectionChanged += (sender, e) =>
            {
                // Kiểm tra nếu có phần tử mới hoặc phần tử bị xóa
                if (e.NewItems != null)
                {
                    foreach (RebarData newItem in e.NewItems)
                    {
                        if (newItem is INotifyPropertyChanged notifyItem)
                        {
                            notifyItem.PropertyChanged += (s, args) =>
                            {
                                // Khi bất kỳ RebarData mới được thêm vào thay đổi, fire lại sự kiện PropertyChanged của StorageRebarDataList
                                OnPropertyChanged(nameof(StorageRebarDataList));
                            };
                        }
                    }
                }

                if (e.OldItems != null)
                {
                    foreach (RebarData oldItem in e.OldItems)
                    {
                        if (oldItem is INotifyPropertyChanged notifyItem)
                        {
                            notifyItem.PropertyChanged -= (s, args) =>
                            {
                                // Khi bất kỳ RebarData bị xóa thay đổi, fire lại sự kiện PropertyChanged của StorageRebarDataList
                                OnPropertyChanged(nameof(StorageRebarDataList));
                            };
                        }
                    }
                }

                // Cập nhật danh sách khi có sự thay đổi trong chính ObservableCollection
                OnPropertyChanged(nameof(StorageRebarDataList));
            };
        }

    }

    public class KakouMetadata : INotifyPropertyChanged
    {
        private string _projectName;
        private string _location;
        private string _company;
        private string _rebarManufacturer;
        private string _rebarMemo;
        private string _creationDate;
        private string _transportDate;

        public string ProjectName
        {
            get => _projectName;
            set => SetField(ref _projectName, value);
        }

        public string Location
        {
            get => _location;
            set => SetField(ref _location, value);
        }

        public string Company
        {
            get => _company;
            set => SetField(ref _company, value);
        }

        public string RebarManufacturer
        {
            get => _rebarManufacturer;
            set => SetField(ref _rebarManufacturer, value);
        }

        public string RebarMemo
        {
            get => _rebarMemo;
            set => SetField(ref _rebarMemo, value);
        }

        public string CreationDate
        {
            get => _creationDate;
            set => SetField(ref _creationDate, value);
        }

        public string TransportDate
        {
            get => _transportDate;
            set => SetField(ref _transportDate, value);
        }

        public event PropertyChangedEventHandler PropertyChanged;

        protected bool SetField<T>(ref T field, T value, [CallerMemberName] string propertyName = "")
        {
            if (Equals(field, value)) return false;
            field = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
            return true;
        }

        // Constructor default để set giá trị mặc định
        public KakouMetadata()
        {
            ProjectName = "某工事名";
            Location = "Y1-X1 柱";
            Company = "株式会社ABC";
            RebarManufacturer = "某会社";
            RebarMemo = "";
            CreationDate = DateTime.Now.ToString("yyyy/MM/dd");
            TransportDate = DateTime.Now.ToString("yyyy-MM-dd") + " AM";
        }
    }

    public enum FilterType
    {
        プロジェクト内の全ての鉄筋を取得する,
        現在のビュー内の全ての鉄筋を取得する,
        選択中の鉄筋を取得する,
        フィルターに基づいて鉄筋を取得する,
    }

    public enum ManualType
    {
        外外寸法で鉄筋長さを入力する,
        直線寸法で鉄筋長さを入力する
    }
    public enum SaveSource
    {
        FromOpen,
        FromLoad,
        FromManual
    }
}
