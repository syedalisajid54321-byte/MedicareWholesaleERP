using MedicareWholesale.Wpf.Models;
using MedicareWholesale.Wpf.Services;
using System.Collections.ObjectModel;
using System.Globalization;

namespace MedicareWholesale.Wpf.ViewModels
{
    /// <summary>
    /// Posting console for opening stock, receipts, issues, transfers, adjustments and
    /// reversals. It never edits stock rows directly; it only builds requests for the
    /// single atomic posting service.
    /// </summary>
    public sealed class InventoryTransactionViewModel : ModuleViewModelBase
    {
        private readonly InventoryTransactionService _transactionService;
        private readonly InventoryService _inventoryService;
        private readonly WarehouseService _warehouseService;
        private readonly BatchService _batchService;

        private readonly List<InventoryStock> _stocks = new();

        private InventoryTransactionType _selectedType = InventoryTransactionType.OpeningStock;
        private Warehouse? _newWarehouse;
        private Batch? _newBatch;
        private Warehouse? _newDestinationWarehouse;
        private InventoryMovementDirection _newDirection = InventoryMovementDirection.In;
        private string _quantityText = string.Empty;
        private string _unitCostText = string.Empty;
        private string _referenceText = string.Empty;
        private string _reasonText = string.Empty;
        private InventoryTransaction? _selectedReversal;

        public InventoryTransactionViewModel(
            InventoryTransactionService transactionService,
            InventoryService inventoryService,
            WarehouseService warehouseService,
            BatchService batchService,
            CurrentUserContext userContext,
            PermissionService permissionService)
            : base(userContext, permissionService)
        {
            _transactionService = transactionService;
            _inventoryService = inventoryService;
            _warehouseService = warehouseService;
            _batchService = batchService;

            Warehouses = new ObservableCollection<Warehouse>();
            Batches = new ObservableCollection<Batch>();
            Reversals = new ObservableCollection<InventoryTransaction>();
            Lines = new ObservableCollection<InventoryPostingLineViewModel>();
            TransactionTypes = Enum.GetValues<InventoryTransactionType>().ToList();
            MovementDirections = Enum.GetValues<InventoryMovementDirection>().ToList();

            Lines.CollectionChanged += (_, _) =>
            {
                OnPropertyChanged(nameof(LineCount));
                RaiseCommandStates();
            };

            RefreshCommand = new AsyncRelayCommand(_ => LoadAsync(), _ => !IsBusy);
            AddLineCommand = new RelayCommand(_ => AddLine(), _ => CanAddLine);
            RemoveLineCommand = new RelayCommand(
                parameter => RemoveLine(parameter as InventoryPostingLineViewModel),
                parameter => !IsBusy && parameter is InventoryPostingLineViewModel);
            ClearLinesCommand = new RelayCommand(
                _ => Lines.Clear(),
                _ => !IsBusy && Lines.Count > 0 && SelectedType != InventoryTransactionType.Reversal);
            PostCommand = new AsyncRelayCommand(_ => PostAsync(), _ => CanPost);
        }

        public event EventHandler<InventoryPostingResult>? TransactionPosted;

        public ObservableCollection<Warehouse> Warehouses { get; }
        public ObservableCollection<Batch> Batches { get; }
        public ObservableCollection<InventoryTransaction> Reversals { get; }
        public ObservableCollection<InventoryPostingLineViewModel> Lines { get; }
        public IReadOnlyList<InventoryTransactionType> TransactionTypes { get; }
        public IReadOnlyList<InventoryMovementDirection> MovementDirections { get; }

        public int LineCount => Lines.Count;
        public bool IsTransfer => SelectedType == InventoryTransactionType.Transfer;
        public bool IsAdjustment => SelectedType == InventoryTransactionType.Adjustment;
        public bool IsReversal => SelectedType == InventoryTransactionType.Reversal;
        public bool IsDraftEditable => SelectedType != InventoryTransactionType.Reversal && !IsBusy;
        public bool ShowDirectionSelector => SelectedType == InventoryTransactionType.Adjustment;
        public bool CanViewTransactions => PermissionService.Can("inventory.transactions.view");
        public bool CanPostSelectedType => PermissionService.Can(RequiredPermission);

        public string RequiredPermissionName => RequiredPermission;

        public bool CanAddLine =>
            !IsBusy &&
            SelectedType != InventoryTransactionType.Reversal &&
            CanPostSelectedType;

        public bool CanPost =>
            !IsBusy &&
            CanPostSelectedType &&
            Lines.Count > 0 &&
            (SelectedType != InventoryTransactionType.Reversal || SelectedReversal is not null);

        public InventoryTransactionType SelectedType
        {
            get => _selectedType;
            set
            {
                if (!SetProperty(ref _selectedType, value))
                {
                    return;
                }

                if (value != InventoryTransactionType.Reversal)
                {
                    _selectedReversal = null;
                    OnPropertyChanged(nameof(SelectedReversal));
                }

                Lines.Clear();
                OnPropertyChanged(nameof(IsTransfer));
                OnPropertyChanged(nameof(IsAdjustment));
                OnPropertyChanged(nameof(IsReversal));
                OnPropertyChanged(nameof(IsDraftEditable));
                OnPropertyChanged(nameof(ShowDirectionSelector));
                OnPropertyChanged(nameof(CanViewTransactions));
                OnPropertyChanged(nameof(CanPostSelectedType));
                OnPropertyChanged(nameof(RequiredPermissionName));
                RaiseCommandStates();
            }
        }

        public Warehouse? NewWarehouse
        {
            get => _newWarehouse;
            set => SetProperty(ref _newWarehouse, value);
        }

        public Batch? NewBatch
        {
            get => _newBatch;
            set => SetProperty(ref _newBatch, value);
        }

        public Warehouse? NewDestinationWarehouse
        {
            get => _newDestinationWarehouse;
            set => SetProperty(ref _newDestinationWarehouse, value);
        }

        public InventoryMovementDirection NewDirection
        {
            get => _newDirection;
            set => SetProperty(ref _newDirection, value);
        }

        public string QuantityText
        {
            get => _quantityText;
            set => SetProperty(ref _quantityText, value ?? string.Empty);
        }

        public string UnitCostText
        {
            get => _unitCostText;
            set => SetProperty(ref _unitCostText, value ?? string.Empty);
        }

        public string ReferenceText
        {
            get => _referenceText;
            set => SetProperty(ref _referenceText, value ?? string.Empty);
        }

        public string ReasonText
        {
            get => _reasonText;
            set => SetProperty(ref _reasonText, value ?? string.Empty);
        }

        public InventoryTransaction? SelectedReversal
        {
            get => _selectedReversal;
            set
            {
                if (SetProperty(ref _selectedReversal, value) && SelectedType == InventoryTransactionType.Reversal)
                {
                    BuildReversalLines();
                }

                RaiseCommandStates();
            }
        }

        public AsyncRelayCommand RefreshCommand { get; }
        public RelayCommand AddLineCommand { get; }
        public RelayCommand RemoveLineCommand { get; }
        public RelayCommand ClearLinesCommand { get; }
        public AsyncRelayCommand PostCommand { get; }

        public async Task LoadAsync()
        {
            if (!ResolveActiveCompany())
            {
                SetStatus("Select an active company in the main window before posting inventory.", isError: true);
                return;
            }

            if (!CanPostSelectedType)
            {
                SetStatus($"This operation requires '{RequiredPermissionName}'.", isError: true);
                return;
            }

            try
            {
                IsLoading = true;
                SetStatus("Loading posting references...");

                var warehouses = await _warehouseService.GetAllAsync(CompanyId, includeInactive: false);
                var batches = await _batchService.GetAllAsync(CompanyId, includeInactive: false);
                var stocks = await _inventoryService.GetAllAsync(CompanyId, cancellationToken: default);

                _stocks.Clear();
                _stocks.AddRange(stocks);

                Replace(Warehouses, warehouses);
                Replace(Batches, batches);

                Reversals.Clear();
                if (CanViewTransactions && PermissionService.Can("inventory.transactions.reverse"))
                {
                    var transactions = await _transactionService.GetTransactionsAsync(
                        CompanyId,
                        new InventoryTransactionFilter());

                    foreach (InventoryTransaction transaction in transactions
                        .Where(t => t.Status == InventoryTransactionStatus.Posted &&
                                    !t.HasReversal &&
                                    t.TransactionType != InventoryTransactionType.Reversal))
                    {
                        Reversals.Add(transaction);
                    }
                }

                SetStatus($"{Warehouses.Count} active warehouse(s), {Batches.Count} active batch(es), " +
                          $"{_stocks.Count} stock row(s) loaded.");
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

        private void AddLine()
        {
            if (!CanAddLine)
            {
                return;
            }

            if (NewWarehouse is null || NewBatch is null)
            {
                SetStatus("Select a source warehouse and batch for the line.", isError: true);
                return;
            }

            if (!TryParsePositiveInt(QuantityText, out int quantity))
            {
                SetStatus("Enter a whole-number quantity greater than zero.", isError: true);
                return;
            }

            decimal unitCost;
            if (string.IsNullOrWhiteSpace(UnitCostText))
            {
                unitCost = NewBatch.PurchasePrice;
            }
            else if (!decimal.TryParse(UnitCostText, NumberStyles.Number, CultureInfo.InvariantCulture, out unitCost) ||
                     unitCost < 0)
            {
                SetStatus("Enter a non-negative unit cost or leave it blank to use the batch cost.", isError: true);
                return;
            }

            Warehouse? destination = null;
            if (SelectedType == InventoryTransactionType.Transfer)
            {
                destination = NewDestinationWarehouse;
                if (destination is null)
                {
                    SetStatus("Select a destination warehouse for every transfer line.", isError: true);
                    return;
                }

                if (destination.Id == NewWarehouse.Id)
                {
                    SetStatus("Source and destination warehouses must be different.", isError: true);
                    return;
                }
            }

            InventoryMovementDirection direction = SelectedType switch
            {
                InventoryTransactionType.OpeningStock => InventoryMovementDirection.In,
                InventoryTransactionType.StockIn => InventoryMovementDirection.In,
                InventoryTransactionType.StockOut => InventoryMovementDirection.Out,
                InventoryTransactionType.Transfer => InventoryMovementDirection.Out,
                _ => NewDirection
            };

            InventoryStock? sourceStock = FindStock(NewWarehouse.Id, NewBatch.Id);
            InventoryStock? destinationStock = destination is null
                ? null
                : FindStock(destination.Id, NewBatch.Id);

            Lines.Add(new InventoryPostingLineViewModel
            {
                WarehouseId = NewWarehouse.Id,
                MedicineId = NewBatch.MedicineId,
                BatchId = NewBatch.Id,
                Direction = direction,
                Quantity = quantity,
                UnitCost = unitCost,
                DestinationWarehouseId = destination?.Id,
                SourceRowVersion = sourceStock?.RowVersion,
                DestinationRowVersion = destinationStock?.RowVersion,
                SourceWarehouseName = NewWarehouse.Name,
                MedicineName = NewBatch.MedicineName ?? NewBatch.BatchNumber,
                BatchNumber = NewBatch.BatchNumber,
                DestinationWarehouseName = destination?.Name ?? string.Empty
            });

            QuantityText = string.Empty;
            SetStatus($"Line {Lines.Count} added to the draft.");
        }

        private void RemoveLine(InventoryPostingLineViewModel? line)
        {
            if (line is not null && IsDraftEditable)
            {
                Lines.Remove(line);
                SetStatus("Draft line removed.");
            }
        }

        private void BuildReversalLines()
        {
            Lines.Clear();

            if (_selectedReversal is null)
            {
                return;
            }

            foreach (InventoryTransactionLine original in _selectedReversal.Lines.OrderBy(l => l.LineNumber))
            {
                InventoryMovementDirection reverse = original.Direction == InventoryMovementDirection.In
                    ? InventoryMovementDirection.Out
                    : InventoryMovementDirection.In;

                Lines.Add(new InventoryPostingLineViewModel
                {
                    WarehouseId = original.WarehouseId,
                    MedicineId = original.MedicineId,
                    BatchId = original.BatchId,
                    Direction = reverse,
                    Quantity = original.Quantity,
                    UnitCost = original.UnitCost,
                    SourceRowVersion = FindStock(original.WarehouseId, original.BatchId)?.RowVersion,
                    SourceWarehouseName = LookupWarehouse(original.WarehouseId),
                    MedicineName = original.MedicineName ?? $"Medicine {original.MedicineId}",
                    BatchNumber = original.BatchNumber ?? $"Batch {original.BatchId}"
                });
            }

            if (Lines.Count > 0)
            {
                SetStatus($"Reversal draft loaded for {_selectedReversal.TransactionNumber}. " +
                          "A reason is required; the original transaction is not changed.");
            }
        }

        private async Task PostAsync()
        {
            if (!CanPost)
            {
                return;
            }

            try
            {
                IsSaving = true;
                SetStatus("Posting inventory transaction...");

                var request = new InventoryPostingRequest
                {
                    TransactionType = SelectedType,
                    Reference = ReferenceText,
                    Reason = ReasonText,
                    ReversalOfTransactionId = SelectedType == InventoryTransactionType.Reversal
                        ? SelectedReversal?.Id
                        : null,
                    Lines = Lines.Select(l => l.ToRequest()).ToList()
                };

                ServiceResult<InventoryPostingResult> result =
                    await _transactionService.PostAsync(CompanyId, request);

                SetStatus(result.Message, isError: !result.Success);
                if (result.Success && result.Value is not null)
                {
                    TransactionPosted?.Invoke(this, result.Value);
                }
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

        private string RequiredPermission => SelectedType switch
        {
            InventoryTransactionType.Adjustment => "inventory.transactions.adjust",
            InventoryTransactionType.Reversal => "inventory.transactions.reverse",
            _ => "inventory.transactions.post"
        };

        private InventoryStock? FindStock(int warehouseId, int batchId)
            => _stocks.FirstOrDefault(s => s.WarehouseId == warehouseId && s.BatchId == batchId);

        private string LookupWarehouse(int warehouseId)
            => Warehouses.FirstOrDefault(w => w.Id == warehouseId)?.Name ?? $"Warehouse {warehouseId}";

        private static bool TryParsePositiveInt(string? text, out int value)
            => int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out value) && value > 0;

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
            AddLineCommand.RaiseCanExecuteChanged();
            RemoveLineCommand.RaiseCanExecuteChanged();
            ClearLinesCommand.RaiseCanExecuteChanged();
            PostCommand.RaiseCanExecuteChanged();
            OnPropertyChanged(nameof(CanAddLine));
            OnPropertyChanged(nameof(CanPost));
            OnPropertyChanged(nameof(IsDraftEditable));
        }
    }
}
