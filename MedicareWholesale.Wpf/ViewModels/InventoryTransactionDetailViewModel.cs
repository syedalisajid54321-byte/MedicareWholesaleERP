using MedicareWholesale.Wpf.Models;
using MedicareWholesale.Wpf.Services;
using System.Collections.ObjectModel;

namespace MedicareWholesale.Wpf.ViewModels
{
    /// <summary>
    /// Immutable document view. The posted transaction and its lines are displayed exactly
    /// as stored; corrections are made only by posting a separate reversal.
    /// </summary>
    public sealed class InventoryTransactionDetailViewModel : ModuleViewModelBase
    {
        private readonly InventoryTransactionService _transactionService;
        private readonly InventoryTransaction _initial;
        private InventoryTransaction? _transaction;

        public InventoryTransactionDetailViewModel(
            InventoryTransaction transaction,
            InventoryTransactionService transactionService,
            CurrentUserContext userContext,
            PermissionService permissionService)
            : base(userContext, permissionService)
        {
            _initial = transaction ?? throw new ArgumentNullException(nameof(transaction));
            _transactionService = transactionService;
            Lines = new ObservableCollection<InventoryTransactionLine>();

            RefreshCommand = new AsyncRelayCommand(_ => LoadAsync(), _ => !IsBusy);
        }

        public ObservableCollection<InventoryTransactionLine> Lines { get; }

        public InventoryTransaction? Transaction
        {
            get => _transaction;
            private set => SetProperty(ref _transaction, value);
        }

        public int TotalIn => Lines.Where(l => l.Direction == InventoryMovementDirection.In).Sum(l => l.Quantity);
        public int TotalOut => Lines.Where(l => l.Direction == InventoryMovementDirection.Out).Sum(l => l.Quantity);
        public decimal TotalValue => Lines.Sum(l => l.LineCost);
        public bool IsReversalDocument => Transaction?.TransactionType == InventoryTransactionType.Reversal;

        public AsyncRelayCommand RefreshCommand { get; }

        public async Task LoadAsync()
        {
            if (!ResolveActiveCompany())
            {
                SetStatus("Select an active company in the main window to view this document.", isError: true);
                return;
            }

            try
            {
                IsLoading = true;
                SetStatus("Loading transaction detail...");

                InventoryTransaction? fresh = await _transactionService.GetTransactionDetailAsync(
                    CompanyId,
                    _initial.Id);

                Transaction = fresh ?? _initial;

                Lines.Clear();
                foreach (InventoryTransactionLine line in Transaction.Lines.OrderBy(l => l.LineNumber))
                {
                    Lines.Add(line);
                }

                OnPropertyChanged(nameof(TotalIn));
                OnPropertyChanged(nameof(TotalOut));
                OnPropertyChanged(nameof(TotalValue));
                OnPropertyChanged(nameof(IsReversalDocument));
                SetStatus($"Showing {Transaction.TransactionNumber}. Posted documents are read-only.");
            }
            catch (Exception ex)
            {
                Transaction = _initial;
                Lines.Clear();
                foreach (InventoryTransactionLine line in _initial.Lines.OrderBy(l => l.LineNumber))
                {
                    Lines.Add(line);
                }

                HandleException(ex);
            }
            finally
            {
                IsLoading = false;
                RefreshCommand.RaiseCanExecuteChanged();
            }
        }

        protected override void RaiseCommandStates()
            => RefreshCommand.RaiseCanExecuteChanged();
    }
}
