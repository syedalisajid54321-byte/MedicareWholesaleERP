using MedicareWholesale.Wpf.Models;
using MedicareWholesale.Wpf.Services;
using System.Collections.ObjectModel;

namespace MedicareWholesale.Wpf.ViewModels
{
    /// <summary>
    /// Read-only movement history with company-scoped filters and optional report mode.
    /// Posted documents cannot be edited from this screen.
    /// </summary>
    public sealed class InventoryHistoryViewModel : ModuleViewModelBase
    {
        private readonly InventoryTransactionService _transactionService;
        private readonly Action<InventoryTransaction> _openDetail;

        private string _numberText = string.Empty;
        private DateTime? _fromDate;
        private DateTime? _toDate;
        private InventoryTransactionType? _selectedType;
        private bool _reportMode;
        private InventoryTransaction? _selectedTransaction;

        public InventoryHistoryViewModel(
            InventoryTransactionService transactionService,
            CurrentUserContext userContext,
            PermissionService permissionService,
            Action<InventoryTransaction> openDetail)
            : base(userContext, permissionService)
        {
            _transactionService = transactionService;
            _openDetail = openDetail ?? throw new ArgumentNullException(nameof(openDetail));

            Transactions = new ObservableCollection<InventoryTransaction>();
            var typeOptions = new List<InventoryTransactionType?> { null };
            typeOptions.AddRange(Enum.GetValues<InventoryTransactionType>().Select(t => (InventoryTransactionType?)t));
            TransactionTypes = typeOptions;

            RefreshCommand = new AsyncRelayCommand(_ => LoadAsync(), _ => !IsBusy);
            SearchCommand = new AsyncRelayCommand(_ => LoadAsync(), _ => !IsBusy);
            ClearFiltersCommand = new RelayCommand(_ => ClearFilters(), _ => !IsBusy);
            ViewDetailCommand = new RelayCommand(
                _ => ViewDetail(),
                _ => !IsBusy && SelectedTransaction is not null);
        }

        public ObservableCollection<InventoryTransaction> Transactions { get; }
        public IReadOnlyList<InventoryTransactionType?> TransactionTypes { get; }

        public string NumberText
        {
            get => _numberText;
            set => SetProperty(ref _numberText, value ?? string.Empty);
        }

        public DateTime? FromDate
        {
            get => _fromDate;
            set => SetProperty(ref _fromDate, value);
        }

        public DateTime? ToDate
        {
            get => _toDate;
            set => SetProperty(ref _toDate, value);
        }

        public InventoryTransactionType? SelectedType
        {
            get => _selectedType;
            set => SetProperty(ref _selectedType, value);
        }

        public bool ReportMode
        {
            get => _reportMode;
            set
            {
                if (SetProperty(ref _reportMode, value))
                {
                    RaiseCommandStates();
                }
            }
        }

        public InventoryTransaction? SelectedTransaction
        {
            get => _selectedTransaction;
            set
            {
                if (SetProperty(ref _selectedTransaction, value))
                {
                    ViewDetailCommand.RaiseCanExecuteChanged();
                }
            }
        }

        public bool CanViewReports => PermissionService.Can("inventory.reports.view");

        public AsyncRelayCommand RefreshCommand { get; }
        public AsyncRelayCommand SearchCommand { get; }
        public RelayCommand ClearFiltersCommand { get; }
        public RelayCommand ViewDetailCommand { get; }

        public async Task LoadAsync()
        {
            if (!ResolveActiveCompany())
            {
                SetStatus("Select an active company in the main window to view movement history.", isError: true);
                return;
            }

            if (ReportMode && !CanViewReports)
            {
                SetStatus("This view requires 'inventory.reports.view'.", isError: true);
                return;
            }

            try
            {
                IsLoading = true;
                SetStatus(ReportMode ? "Loading inventory report..." : "Loading movement history...");

                var filter = new InventoryTransactionFilter
                {
                    FromUtc = FromDate,
                    ToUtc = ToDate,
                    TransactionType = SelectedType,
                    TransactionNumber = NumberText
                };

                var rows = ReportMode
                    ? await _transactionService.GetReportRowsAsync(CompanyId, filter)
                    : await _transactionService.GetTransactionsAsync(CompanyId, filter);

                Transactions.Clear();
                foreach (InventoryTransaction row in rows)
                {
                    Transactions.Add(row);
                }

                SetStatus($"{Transactions.Count} transaction(s) loaded" +
                          (ReportMode ? " in report mode (posted documents only)." : "."));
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
            NumberText = string.Empty;
            FromDate = null;
            ToDate = null;
            SelectedType = null;
            ReportMode = false;
            _ = LoadAsync();
        }

        private void ViewDetail()
        {
            if (SelectedTransaction is not null)
            {
                _openDetail(SelectedTransaction);
            }
        }

        protected override void RaiseCommandStates()
        {
            RefreshCommand.RaiseCanExecuteChanged();
            SearchCommand.RaiseCanExecuteChanged();
            ClearFiltersCommand.RaiseCanExecuteChanged();
            ViewDetailCommand.RaiseCanExecuteChanged();
        }
    }
}
