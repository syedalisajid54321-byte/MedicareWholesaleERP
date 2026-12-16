using MedicareWholesale.Wpf.Models;
using MedicareWholesale.Wpf.Services;
using System;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Threading.Tasks;

namespace MedicareWholesale.Wpf.ViewModels
{
    public sealed class MedicineViewModel : ModuleViewModelBase
    {
        private readonly MedicineService _medicineService;
        private readonly CategoryService _categoryService;

        private Medicine? _selectedMedicine;
        private Category? _selectedCategory;
        private Category? _filterCategory;
        private string _searchText = string.Empty;
        private bool _includeInactive;

        private string _medicineName = string.Empty;
        private string _brandName = string.Empty;
        private string _genericName = string.Empty;
        private string _strength = string.Empty;
        private string _dosageForm = string.Empty;
        private string _barcode = string.Empty;
        private string _unit = string.Empty;
        private string _reorderLevelText = "0";
        private string _purchasePriceText = "0.00";
        private string _sellingPriceText = "0.00";

        public MedicineViewModel(
            MedicineService medicineService,
            CategoryService categoryService,
            CurrentUserContext userContext,
            PermissionService permissionService)
            : base(userContext, permissionService)
        {
            _medicineService = medicineService;
            _categoryService = categoryService;

            Medicines = new ObservableCollection<Medicine>();
            Categories = new ObservableCollection<Category>();

            RefreshCommand = new AsyncRelayCommand(_ => LoadAsync(), _ => !IsBusy);
            SearchCommand = new AsyncRelayCommand(_ => LoadAsync(), _ => !IsBusy);
            NewCommand = new RelayCommand(_ => StartNew(), _ => CanCreate && !IsBusy);
            SaveCommand = new AsyncRelayCommand(_ => SaveAsync(), _ => CanSave);
            ActivateCommand = new AsyncRelayCommand(
                _ => SetActiveAsync(true),
                _ => CanEdit && !IsBusy && SelectedMedicine is { IsActive: false });
            DeactivateCommand = new AsyncRelayCommand(
                _ => SetActiveAsync(false),
                _ => CanEdit && !IsBusy && SelectedMedicine is { IsActive: true });
        }

        public ObservableCollection<Medicine> Medicines { get; }

        public ObservableCollection<Category> Categories { get; }

        public bool CanCreate => PermissionService.Can("medicines.create");

        public bool CanEdit => PermissionService.Can("medicines.edit");

        public bool IsEditing => SelectedMedicine is not null;

        public bool CanSave => !IsBusy && (IsEditing ? CanEdit : CanCreate);

        public bool CanEditForm => IsEditing ? CanEdit : CanCreate;

        public Medicine? SelectedMedicine
        {
            get => _selectedMedicine;
            set
            {
                if (SetProperty(ref _selectedMedicine, value))
                {
                    LoadFormFromSelection();
                    OnPropertyChanged(nameof(IsEditing));
                    OnPropertyChanged(nameof(CanSave));
                    OnPropertyChanged(nameof(CanEditForm));
                    RaiseCommandStates();
                }
            }
        }

        public Category? SelectedCategory
        {
            get => _selectedCategory;
            set => SetProperty(ref _selectedCategory, value);
        }

        public Category? FilterCategory
        {
            get => _filterCategory;
            set => SetProperty(ref _filterCategory, value);
        }

        public string SearchText
        {
            get => _searchText;
            set => SetProperty(ref _searchText, value ?? string.Empty);
        }

        public bool IncludeInactive
        {
            get => _includeInactive;
            set => SetProperty(ref _includeInactive, value);
        }

        public string MedicineName
        {
            get => _medicineName;
            set => SetProperty(ref _medicineName, value ?? string.Empty);
        }

        public string BrandName
        {
            get => _brandName;
            set => SetProperty(ref _brandName, value ?? string.Empty);
        }

        public string GenericName
        {
            get => _genericName;
            set => SetProperty(ref _genericName, value ?? string.Empty);
        }

        public string Strength
        {
            get => _strength;
            set => SetProperty(ref _strength, value ?? string.Empty);
        }

        public string DosageForm
        {
            get => _dosageForm;
            set => SetProperty(ref _dosageForm, value ?? string.Empty);
        }

        public string Barcode
        {
            get => _barcode;
            set => SetProperty(ref _barcode, value ?? string.Empty);
        }

        public string Unit
        {
            get => _unit;
            set => SetProperty(ref _unit, value ?? string.Empty);
        }

        public string ReorderLevelText
        {
            get => _reorderLevelText;
            set => SetProperty(ref _reorderLevelText, value ?? string.Empty);
        }

        public string PurchasePriceText
        {
            get => _purchasePriceText;
            set => SetProperty(ref _purchasePriceText, value ?? string.Empty);
        }

        public string SellingPriceText
        {
            get => _sellingPriceText;
            set => SetProperty(ref _sellingPriceText, value ?? string.Empty);
        }

        public AsyncRelayCommand RefreshCommand { get; }
        public AsyncRelayCommand SearchCommand { get; }
        public RelayCommand NewCommand { get; }
        public AsyncRelayCommand SaveCommand { get; }
        public AsyncRelayCommand ActivateCommand { get; }
        public AsyncRelayCommand DeactivateCommand { get; }

        public async Task LoadAsync()
        {
            if (!ResolveActiveCompany())
            {
                SetStatus("Select an active company in the main window to manage medicines.", isError: true);
                return;
            }

            try
            {
                IsLoading = true;
                SetStatus("Loading medicines...");

                var categories = await _categoryService.GetAllAsync(CompanyId, includeInactive: true);
                var medicines = await _medicineService.SearchAsync(
                    CompanyId,
                    SearchText,
                    IncludeInactive,
                    FilterCategory?.Id);

                Categories.Clear();
                foreach (Category category in categories)
                {
                    Categories.Add(category);
                }

                Medicines.Clear();
                foreach (Medicine medicine in medicines)
                {
                    Medicines.Add(medicine);
                }

                SelectedMedicine = null;
                ResetForm();

                SetStatus($"{Medicines.Count} medicine{(Medicines.Count == 1 ? "" : "s")} loaded for {CompanyName}.");
            }
            catch (Exception ex)
            {
                HandleException(ex);
            }
            finally
            {
                IsLoading = false;
                RaiseCommandStates();
            }
        }

        private void StartNew()
        {
            SelectedMedicine = null;
            ResetForm();
            SetStatus("Enter medicine details and save.");
        }

        private async Task SaveAsync()
        {
            if (!HasActiveCompany)
            {
                SetStatus("Select an active company first.", isError: true);
                return;
            }

            if (string.IsNullOrWhiteSpace(MedicineName))
            {
                SetStatus("Medicine name is required.", isError: true);
                return;
            }

            if (!int.TryParse(ReorderLevelText, NumberStyles.Integer, CultureInfo.CurrentCulture, out int reorderLevel) ||
                reorderLevel < 0)
            {
                SetStatus("Reorder level must be a whole number of zero or more.", isError: true);
                return;
            }

            if (!decimal.TryParse(
                    PurchasePriceText, NumberStyles.Number, CultureInfo.CurrentCulture, out decimal purchasePrice))
            {
                SetStatus("Enter a valid purchase price.", isError: true);
                return;
            }

            if (!decimal.TryParse(
                    SellingPriceText, NumberStyles.Number, CultureInfo.CurrentCulture, out decimal sellingPrice))
            {
                SetStatus("Enter a valid selling price.", isError: true);
                return;
            }

            try
            {
                IsSaving = true;

                var input = new Medicine
                {
                    MedicineId = SelectedMedicine?.MedicineId ?? 0,
                    RowVersion = SelectedMedicine?.RowVersion,
                    MedicineName = MedicineName,
                    BrandName = BrandName,
                    GenericName = GenericName,
                    CategoryId = SelectedCategory?.Id,
                    Category = SelectedCategory?.Name ?? SelectedMedicine?.Category ?? string.Empty,
                    Strength = Strength,
                    DosageForm = DosageForm,
                    Barcode = Barcode,
                    Unit = Unit,
                    ReorderLevel = reorderLevel,
                    PurchasePrice = purchasePrice,
                    SellingPrice = sellingPrice
                };

                ServiceResult<Medicine> result = SelectedMedicine is null
                    ? await _medicineService.CreateAsync(CompanyId, input)
                    : await _medicineService.UpdateAsync(CompanyId, input);

                if (!result.Success)
                {
                    SetStatus(result.Message, isError: true);
                    return;
                }

                StartNew();
                await LoadAsync();
                SetStatus(result.Message);
            }
            catch (Exception ex)
            {
                HandleException(ex);
            }
            finally
            {
                IsSaving = false;
                RaiseCommandStates();
            }
        }

        private async Task SetActiveAsync(bool isActive)
        {
            if (SelectedMedicine is null)
            {
                return;
            }

            try
            {
                IsSaving = true;
                ServiceResult<Medicine> result =
                    await _medicineService.SetActiveAsync(CompanyId, SelectedMedicine.MedicineId, isActive);

                if (!result.Success)
                {
                    SetStatus(result.Message, isError: true);
                    return;
                }

                await LoadAsync();
                SetStatus(result.Message);
            }
            catch (Exception ex)
            {
                HandleException(ex);
            }
            finally
            {
                IsSaving = false;
                RaiseCommandStates();
            }
        }

        private void LoadFormFromSelection()
        {
            if (SelectedMedicine is null)
            {
                return;
            }

            Medicine medicine = SelectedMedicine;

            MedicineName = medicine.MedicineName;
            BrandName = medicine.BrandName;
            GenericName = medicine.GenericName;
            Strength = medicine.Strength;
            DosageForm = medicine.DosageForm;
            Barcode = medicine.Barcode;
            Unit = medicine.Unit ?? string.Empty;
            ReorderLevelText = medicine.ReorderLevel.ToString(CultureInfo.CurrentCulture);
            PurchasePriceText = medicine.PurchasePrice.ToString("0.00", CultureInfo.CurrentCulture);
            SellingPriceText = medicine.SellingPrice.ToString("0.00", CultureInfo.CurrentCulture);

            SelectedCategory = null;
            foreach (Category category in Categories)
            {
                if (medicine.CategoryId is int id && category.Id == id)
                {
                    SelectedCategory = category;
                    break;
                }
            }
        }

        private void ResetForm()
        {
            MedicineName = string.Empty;
            BrandName = string.Empty;
            GenericName = string.Empty;
            Strength = string.Empty;
            DosageForm = string.Empty;
            Barcode = string.Empty;
            Unit = string.Empty;
            SelectedCategory = null;
            ReorderLevelText = "0";
            PurchasePriceText = "0.00";
            SellingPriceText = "0.00";
        }

        protected override void RaiseCommandStates()
        {
            RefreshCommand.RaiseCanExecuteChanged();
            SearchCommand.RaiseCanExecuteChanged();
            NewCommand.RaiseCanExecuteChanged();
            SaveCommand.RaiseCanExecuteChanged();
            ActivateCommand.RaiseCanExecuteChanged();
            DeactivateCommand.RaiseCanExecuteChanged();

            OnPropertyChanged(nameof(CanSave));
            OnPropertyChanged(nameof(CanEditForm));
        }
    }
}
