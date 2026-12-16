using MedicareWholesale.Wpf.Models;
using MedicareWholesale.Wpf.Services;
using System;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Threading.Tasks;

namespace MedicareWholesale.Wpf.ViewModels
{
    public sealed class BatchViewModel : ModuleViewModelBase
    {
        private readonly BatchService _batchService;
        private readonly MedicineService _medicineService;

        private Batch? _selectedBatch;
        private Medicine? _selectedMedicine;
        private string _batchNumber = string.Empty;
        private DateTime? _manufacturingDate;
        private DateTime? _expiryDate;
        private string _purchasePriceText = "0.00";
        private string _searchText = string.Empty;
        private bool _includeInactive;

        public BatchViewModel(
            BatchService batchService,
            MedicineService medicineService,
            CurrentUserContext userContext,
            PermissionService permissionService)
            : base(userContext, permissionService)
        {
            _batchService = batchService;
            _medicineService = medicineService;

            Batches = new ObservableCollection<Batch>();
            Medicines = new ObservableCollection<Medicine>();

            RefreshCommand = new AsyncRelayCommand(_ => LoadAsync(), _ => !IsBusy);
            SearchCommand = new AsyncRelayCommand(_ => LoadAsync(), _ => !IsBusy);
            ClearFiltersCommand = new RelayCommand(_ => ClearFilters(), _ => !IsBusy);
            NewCommand = new RelayCommand(_ => StartNew(), _ => CanManage && !IsBusy);
            SaveCommand = new AsyncRelayCommand(_ => SaveAsync(), _ => CanManage && !IsBusy);
            ActivateCommand = new AsyncRelayCommand(
                _ => SetActiveAsync(true),
                _ => CanManage && !IsBusy && SelectedBatch is { IsActive: false });
            DeactivateCommand = new AsyncRelayCommand(
                _ => SetActiveAsync(false),
                _ => CanManage && !IsBusy && SelectedBatch is { IsActive: true });
        }

        public ObservableCollection<Batch> Batches { get; }

        public ObservableCollection<Medicine> Medicines { get; }

        public bool CanManage => PermissionService.Can("inventory.manage");

        public bool IsEditing => SelectedBatch is not null;

        public Batch? SelectedBatch
        {
            get => _selectedBatch;
            set
            {
                if (SetProperty(ref _selectedBatch, value))
                {
                    LoadFormFromSelection();
                    OnPropertyChanged(nameof(IsEditing));
                    RaiseCommandStates();
                }
            }
        }

        public Medicine? SelectedMedicine
        {
            get => _selectedMedicine;
            set => SetProperty(ref _selectedMedicine, value);
        }

        public string BatchNumber
        {
            get => _batchNumber;
            set => SetProperty(ref _batchNumber, value ?? string.Empty);
        }

        public DateTime? ManufacturingDate
        {
            get => _manufacturingDate;
            set => SetProperty(ref _manufacturingDate, value);
        }

        public DateTime? ExpiryDate
        {
            get => _expiryDate;
            set => SetProperty(ref _expiryDate, value);
        }

        public string PurchasePriceText
        {
            get => _purchasePriceText;
            set => SetProperty(ref _purchasePriceText, value ?? string.Empty);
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

        public AsyncRelayCommand RefreshCommand { get; }
        public AsyncRelayCommand SearchCommand { get; }
        public RelayCommand ClearFiltersCommand { get; }
        public RelayCommand NewCommand { get; }
        public AsyncRelayCommand SaveCommand { get; }
        public AsyncRelayCommand ActivateCommand { get; }
        public AsyncRelayCommand DeactivateCommand { get; }

        public async Task LoadAsync()
        {
            if (!ResolveActiveCompany())
            {
                SetStatus("Select an active company in the main window to manage batches.", isError: true);
                return;
            }

            try
            {
                IsLoading = true;
                SetStatus("Loading batches...");

                var medicines = await _medicineService.GetAllAsync(CompanyId, includeInactive: true);
                var batches = await _batchService.SearchAsync(
                    CompanyId, SearchText, IncludeInactive);

                Medicines.Clear();
                foreach (Medicine medicine in medicines)
                {
                    Medicines.Add(medicine);
                }

                Batches.Clear();
                foreach (Batch batch in batches)
                {
                    Batches.Add(batch);
                }

                StartNew();
                SetStatus($"{Batches.Count} batch{(Batches.Count == 1 ? "" : "es")} loaded for {CompanyName}.");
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

        private void ClearFilters()
        {
            SearchText = string.Empty;
            IncludeInactive = false;
            _ = LoadAsync();
        }

        private void StartNew()
        {
            SelectedBatch = null;
            SelectedMedicine = null;
            BatchNumber = string.Empty;
            ManufacturingDate = null;
            ExpiryDate = null;
            PurchasePriceText = "0.00";
            SetStatus("Enter batch details and save.");
        }

        private async Task SaveAsync()
        {
            if (!HasActiveCompany)
            {
                SetStatus("Select an active company first.", isError: true);
                return;
            }

            if (SelectedMedicine is null)
            {
                SetStatus("Select the medicine this batch belongs to.", isError: true);
                return;
            }

            if (string.IsNullOrWhiteSpace(BatchNumber))
            {
                SetStatus("Batch number is required.", isError: true);
                return;
            }

            if (ExpiryDate is null)
            {
                SetStatus("Expiry date is required.", isError: true);
                return;
            }

            if (!decimal.TryParse(
                    PurchasePriceText,
                    NumberStyles.Number,
                    CultureInfo.CurrentCulture,
                    out decimal purchasePrice))
            {
                SetStatus("Enter a valid purchase price.", isError: true);
                return;
            }

            try
            {
                IsSaving = true;

                var input = new Batch
                {
                    Id = SelectedBatch?.Id ?? 0,
                    RowVersion = SelectedBatch?.RowVersion,
                    MedicineId = SelectedMedicine.MedicineId,
                    BatchNumber = BatchNumber,
                    ManufacturingDate = ManufacturingDate is DateTime manufactured
                        ? DateOnly.FromDateTime(manufactured)
                        : null,
                    ExpiryDate = DateOnly.FromDateTime(ExpiryDate.Value),
                    PurchasePrice = purchasePrice
                };

                ServiceResult<Batch> result = SelectedBatch is null
                    ? await _batchService.CreateAsync(CompanyId, input)
                    : await _batchService.UpdateAsync(CompanyId, input);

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
            if (SelectedBatch is null)
            {
                return;
            }

            try
            {
                IsSaving = true;
                ServiceResult<Batch> result =
                    await _batchService.SetActiveAsync(CompanyId, SelectedBatch.Id, isActive);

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
            if (SelectedBatch is null)
            {
                return;
            }

            SelectedMedicine = null;
            foreach (Medicine medicine in Medicines)
            {
                if (medicine.MedicineId == SelectedBatch.MedicineId)
                {
                    SelectedMedicine = medicine;
                    break;
                }
            }

            BatchNumber = SelectedBatch.BatchNumber;
            ManufacturingDate = SelectedBatch.ManufacturingDate?.ToDateTime(TimeOnly.MinValue);
            ExpiryDate = SelectedBatch.ExpiryDate.ToDateTime(TimeOnly.MinValue);
            PurchasePriceText = SelectedBatch.PurchasePrice.ToString("0.00", CultureInfo.CurrentCulture);
        }

        protected override void RaiseCommandStates()
        {
            RefreshCommand.RaiseCanExecuteChanged();
            SearchCommand.RaiseCanExecuteChanged();
            ClearFiltersCommand.RaiseCanExecuteChanged();
            NewCommand.RaiseCanExecuteChanged();
            SaveCommand.RaiseCanExecuteChanged();
            ActivateCommand.RaiseCanExecuteChanged();
            DeactivateCommand.RaiseCanExecuteChanged();
        }
    }
}
