using MedicareWholesale.Wpf.Models;
using MedicareWholesale.Wpf.Services;
using System.Collections.ObjectModel;

namespace MedicareWholesale.Wpf.ViewModels
{
    /// <summary>
    /// Inventory dashboard. Current balances are read-only; every change is posted through
    /// the auditable transaction engine in a separate screen.
    /// </summary>
    public sealed class InventoryViewModel : ModuleViewModelBase
    {
        private readonly InventoryService _inventoryService;
        private readonly WarehouseService _warehouseService;
        private readonly BatchService _batchService;

        private string _searchText = string.Empty;
        private Warehouse? _selectedWarehouseFilter;
        private StockFilter _selectedStockFilter = StockFilter.All;
        private int _expiryWarningDays = 90;
        private InventoryStock? _selectedStock;
        private readonly Action _openPosting;
        private readonly Action _openHistory;

        public InventoryViewModel(
            InventoryService inventoryService,
            WarehouseService warehouseService,
            BatchService batchService,
            CurrentUserContext userContext,
            PermissionService permissionService,
            Action openPosting,
            Action openHistory)
            : base(userContext, permissionService)
        {
            _inventoryService = inventoryService;
            _warehouseService = warehouseService;
            _batchService = batchService;
            _openPosting = openPosting ?? throw new ArgumentNullException(nameof(openPosting));
            _openHistory = openHistory ?? throw new ArgumentNullException(nameof(openHistory));

            Stocks = new ObservableCollection<InventoryStock>();
            Warehouses = new ObservableCollection<Warehouse>();
            Batches = new ObservableCollection<Batch>();
            StockFilters = Enum.GetValues<StockFilter>().ToList();

            RefreshCommand = new AsyncRelayCommand(_ => LoadAsync(), _ => !IsBusy);
            SearchCommand = new AsyncRelayCommand(_ => LoadAsync(), _ => !IsBusy);
            ClearFiltersCommand = new RelayCommand(_ => ClearFilters(), _ => !IsBusy);
            OpenPostingCommand = new RelayCommand(
                _ => _openPosting(),
                _ => !IsBusy && CanPostInventory);
            OpenHistoryCommand = new RelayCommand(
                _ => _openHistory(),
                _ => !IsBusy && CanViewTransactions);
        }

        public ObservableCollection<InventoryStock> Stocks { get; }
        public ObservableCollection<Warehouse> Warehouses { get; }
        public ObservableCollection<Batch> Batches { get; }
        public IReadOnlyList<StockFilter> StockFilters { get; }

        public string SearchText
        {
            get => _searchText;
            set => SetProperty(ref _searchText, value ?? string.Empty);
        }

        public Warehouse? SelectedWarehouseFilter
        {
            get => _selectedWarehouseFilter;
            set => SetProperty(ref _selectedWarehouseFilter, value);
        }

        public StockFilter SelectedStockFilter
        {
            get => _selectedStockFilter;
            set => SetProperty(ref _selectedStockFilter, value);
        }

        public int ExpiryWarningDays
        {
            get => _expiryWarningDays;
            set => SetProperty(ref _expiryWarningDays, Math.Clamp(value, 1, 365));
        }

        public int LowStockCount => Stocks.Count(s => s.IsLowStock && !s.IsExpired);
        public int ExpiryWatchCount => Stocks.Count(s => s.IsExpiringSoon || s.IsExpired);
        public int OutOfStockCount => Stocks.Count(s => s.Quantity <= 0);
        public int TotalAvailable => Stocks.Sum(s => s.AvailableQuantity);

        public InventoryStock? SelectedStock
        {
            get => _selectedStock;
            set => SetProperty(ref _selectedStock, value);
        }

        public bool CanViewTransactions => PermissionService.Can("inventory.transactions.view");

        public bool CanPostInventory =>
            PermissionService.Can("inventory.transactions.post") ||
            PermissionService.Can("inventory.transactions.adjust") ||
            PermissionService.Can("inventory.transactions.reverse");

        public AsyncRelayCommand RefreshCommand { get; }
        public AsyncRelayCommand SearchCommand { get; }
        public RelayCommand ClearFiltersCommand { get; }
        public RelayCommand OpenPostingCommand { get; }
        public RelayCommand OpenHistoryCommand { get; }

        public async Task LoadAsync()
        {
            if (!ResolveActiveCompany())
            {
                SetStatus("Select an active company in the main window to view inventory.", isError: true);
                return;
            }

            try
            {
                IsLoading = true;
                SetStatus("Loading inventory dashboard...");

                var warehouses = await _warehouseService.GetAllAsync(CompanyId, includeInactive: true);
                var batches = await _batchService.GetAllAsync(CompanyId, includeInactive: true);
                var stocks = await _inventoryService.GetOverviewAsync(
                    CompanyId,
                    SearchText,
                    SelectedWarehouseFilter?.Id,
                    SelectedStockFilter,
                    ExpiryWarningDays);

                Replace(Warehouses, warehouses);
                Replace(Batches, batches);
                Replace(Stocks, stocks);

                OnPropertyChanged(nameof(LowStockCount));
                OnPropertyChanged(nameof(ExpiryWatchCount));
                OnPropertyChanged(nameof(OutOfStockCount));
                OnPropertyChanged(nameof(TotalAvailable));

                SetStatus($"{Stocks.Count} stock row(s), {LowStockCount} low-stock alert(s), " +
                          $"{ExpiryWatchCount} expiry alert(s).");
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
            SelectedWarehouseFilter = null;
            SelectedStockFilter = StockFilter.All;
            _ = LoadAsync();
        }

        private static void Replace<T>(ObservableCollection<T> target, IEnumerable<T> source)
        {
            target.Clear();
            foreach (T item in source)
            {
                target.Add(item);
            }
        }

        protected override void RaiseCommandStates()
        {
            RefreshCommand.RaiseCanExecuteChanged();
            SearchCommand.RaiseCanExecuteChanged();
            ClearFiltersCommand.RaiseCanExecuteChanged();
            OpenPostingCommand.RaiseCanExecuteChanged();
            OpenHistoryCommand.RaiseCanExecuteChanged();
        }
    }
}
