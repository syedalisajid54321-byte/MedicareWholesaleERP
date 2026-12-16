using MedicareWholesale.Wpf.Models;
using MedicareWholesale.Wpf.Services;
using System.Collections.ObjectModel;
using System.Threading.Tasks;

namespace MedicareWholesale.Wpf.ViewModels
{
    public sealed class WarehouseViewModel : ModuleViewModelBase
    {
        private readonly WarehouseService _service;
        private Warehouse? _selectedWarehouse;
        private string _name = string.Empty;
        private string _code = string.Empty;
        private string _address = string.Empty;
        private string _searchText = string.Empty;
        private bool _includeInactive;

        public WarehouseViewModel(
            WarehouseService service,
            CurrentUserContext userContext,
            PermissionService permissionService)
            : base(userContext, permissionService)
        {
            _service = service;
            Warehouses = new ObservableCollection<Warehouse>();

            RefreshCommand = new AsyncRelayCommand(_ => LoadAsync(), _ => !IsBusy);
            SearchCommand = new AsyncRelayCommand(_ => LoadAsync(), _ => !IsBusy);
            ClearFiltersCommand = new RelayCommand(_ => ClearFilters(), _ => !IsBusy);
            NewCommand = new RelayCommand(_ => StartNew(), _ => CanManage && !IsBusy);
            SaveCommand = new AsyncRelayCommand(_ => SaveAsync(), _ => CanManage && !IsBusy);
            ActivateCommand = new AsyncRelayCommand(
                _ => SetActiveAsync(true),
                _ => CanManage && !IsBusy && SelectedWarehouse is { IsActive: false });
            DeactivateCommand = new AsyncRelayCommand(
                _ => SetActiveAsync(false),
                _ => CanManage && !IsBusy && SelectedWarehouse is { IsActive: true });
        }

        public ObservableCollection<Warehouse> Warehouses { get; }

        public bool CanManage => PermissionService.Can("inventory.manage");

        public bool IsEditing => SelectedWarehouse is not null;

        public Warehouse? SelectedWarehouse
        {
            get => _selectedWarehouse;
            set
            {
                if (SetProperty(ref _selectedWarehouse, value))
                {
                    LoadFormFromSelection();
                    OnPropertyChanged(nameof(IsEditing));
                    RaiseCommandStates();
                }
            }
        }

        public string Name
        {
            get => _name;
            set => SetProperty(ref _name, value ?? string.Empty);
        }

        public string Code
        {
            get => _code;
            set => SetProperty(ref _code, value ?? string.Empty);
        }

        public string Address
        {
            get => _address;
            set => SetProperty(ref _address, value ?? string.Empty);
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
                SetStatus("Select an active company in the main window to manage warehouses.", isError: true);
                return;
            }

            try
            {
                IsLoading = true;
                SetStatus("Loading warehouses...");

                var items = await _service.SearchAsync(
                    CompanyId, SearchText, IncludeInactive);

                Warehouses.Clear();
                foreach (Warehouse item in items)
                {
                    Warehouses.Add(item);
                }

                StartNew();
                SetStatus($"{Warehouses.Count} warehouse{(Warehouses.Count == 1 ? "" : "s")} loaded for {CompanyName}.");
            }
            catch (System.Exception ex)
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
            SelectedWarehouse = null;
            Name = string.Empty;
            Code = string.Empty;
            Address = string.Empty;
            SetStatus("Enter warehouse details and save.");
        }

        private async Task SaveAsync()
        {
            if (!HasActiveCompany)
            {
                SetStatus("Select an active company first.", isError: true);
                return;
            }

            if (string.IsNullOrWhiteSpace(Name))
            {
                SetStatus("Warehouse name is required.", isError: true);
                return;
            }

            try
            {
                IsSaving = true;

                var input = new Warehouse
                {
                    Id = SelectedWarehouse?.Id ?? 0,
                    RowVersion = SelectedWarehouse?.RowVersion,
                    Name = Name,
                    Code = Code,
                    Address = Address
                };

                ServiceResult<Warehouse> result = SelectedWarehouse is null
                    ? await _service.CreateAsync(CompanyId, input)
                    : await _service.UpdateAsync(CompanyId, input);

                if (!result.Success)
                {
                    SetStatus(result.Message, isError: true);
                    return;
                }

                StartNew();
                await LoadAsync();
                SetStatus(result.Message);
            }
            catch (System.Exception ex)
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
            if (SelectedWarehouse is null)
            {
                return;
            }

            try
            {
                IsSaving = true;
                ServiceResult<Warehouse> result =
                    await _service.SetActiveAsync(CompanyId, SelectedWarehouse.Id, isActive);

                if (!result.Success)
                {
                    SetStatus(result.Message, isError: true);
                    return;
                }

                await LoadAsync();
                SetStatus(result.Message);
            }
            catch (System.Exception ex)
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
            if (SelectedWarehouse is null)
            {
                return;
            }

            Name = SelectedWarehouse.Name;
            Code = SelectedWarehouse.Code ?? string.Empty;
            Address = SelectedWarehouse.Address ?? string.Empty;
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
