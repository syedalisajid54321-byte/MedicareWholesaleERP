using MedicareWholesale.Wpf.Data;
using MedicareWholesale.Wpf.Models;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using System.Data;

namespace MedicareWholesale.Wpf.Services
{
    public sealed class InventoryPostingLineRequest
    {
        public int WarehouseId { get; init; }

        public int MedicineId { get; init; }

        public int BatchId { get; init; }

        public InventoryMovementDirection Direction { get; init; }

        public int Quantity { get; init; }

        public decimal? UnitCost { get; init; }

        public int? DestinationWarehouseId { get; init; }

        public byte[]? RowVersion { get; init; }

        public byte[]? DestinationRowVersion { get; init; }
    }

    public sealed class InventoryPostingRequest
    {
        public InventoryTransactionType TransactionType { get; init; }

        public string Reference { get; init; } = string.Empty;

        public string Reason { get; init; } = string.Empty;

        public DateTime? TransactionDateUtc { get; init; }

        public long? ReversalOfTransactionId { get; init; }

        public IReadOnlyList<InventoryPostingLineRequest> Lines { get; init; } = Array.Empty<InventoryPostingLineRequest>();
    }

    public sealed class InventoryPostingResult
    {
        public long TransactionId { get; init; }

        public string TransactionNumber { get; init; } = string.Empty;

        public int LineCount { get; init; }
    }

    public sealed class InventoryTransactionFilter
    {
        public DateTime? FromUtc { get; init; }

        public DateTime? ToUtc { get; init; }

        public InventoryTransactionType? TransactionType { get; init; }

        public int? WarehouseId { get; init; }

        public int? MedicineId { get; init; }

        public int? BatchId { get; init; }

        public int? UserId { get; init; }

        public string? TransactionNumber { get; init; }
    }

    /// <summary>
    /// Allocates a unique per-company, per-day transaction number. The production allocator
    /// locks a counter row inside the posting transaction; tests can substitute a provider-safe
    /// allocator without changing business logic.
    /// </summary>
    public interface ITransactionNumberAllocator
    {
        Task<string> AllocateAsync(
            AppDbContext db,
            int companyId,
            DateTime transactionDateUtc,
            CancellationToken cancellationToken = default);
    }

    public sealed class SqlTransactionNumberAllocator : ITransactionNumberAllocator
    {
        public static void EnsureAuthorizedDatabase(string serverName, string databaseName)
        {
            if (!string.Equals(
                    serverName,
                    AppDbContext.AuthorizedRehearsalServerName,
                    StringComparison.OrdinalIgnoreCase) ||
                !string.Equals(
                    databaseName,
                    AppDbContext.AuthorizedRehearsalDatabaseName,
                    StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException(
                    "Inventory postings are blocked: the connected server or database is not the authorized rehearsal target.");
            }
        }

        public async Task<string> AllocateAsync(
            AppDbContext db,
            int companyId,
            DateTime transactionDateUtc,
            CancellationToken cancellationToken = default)
        {
            string dateKey = transactionDateUtc.ToUniversalTime().ToString("yyyyMMdd");
            var transaction = db.Database.CurrentTransaction;

            if (transaction is null || db.Database.GetDbConnection() is not SqlConnection connection)
            {
                throw new InvalidOperationException(
                    "Transaction numbers must be allocated inside a SQL Server posting transaction.");
            }

            if (connection.State != ConnectionState.Open)
            {
                await connection.OpenAsync(cancellationToken);
            }

            await using SqlCommand verify = connection.CreateCommand();
            verify.Transaction = (SqlTransaction)transaction.GetDbTransaction();
            verify.CommandText = "SELECT @@SERVERNAME AS ServerName, DB_NAME() AS DatabaseName;";

            await using (SqlDataReader reader = await verify.ExecuteReaderAsync(cancellationToken))
            {
                if (!await reader.ReadAsync(cancellationToken))
                {
                    throw new InvalidOperationException("Database identity could not be verified.");
                }

                EnsureAuthorizedDatabase(reader.GetString(0), reader.GetString(1));
            }

            await using SqlCommand command = connection.CreateCommand();
            command.Transaction = (SqlTransaction)transaction.GetDbTransaction();
            command.CommandText = @"
SET NOCOUNT ON;
IF NOT EXISTS (SELECT 1 FROM dbo.InventoryTransactionCounters WITH (UPDLOCK, HOLDLOCK)
               WHERE CompanyId = @CompanyId AND DateKey = @DateKey)
BEGIN
    INSERT INTO dbo.InventoryTransactionCounters (CompanyId, DateKey, NextValue)
    VALUES (@CompanyId, @DateKey, 1);
END;

UPDATE dbo.InventoryTransactionCounters WITH (UPDLOCK, HOLDLOCK)
SET NextValue = NextValue + 1
OUTPUT INSERTED.NextValue
WHERE CompanyId = @CompanyId AND DateKey = @DateKey;";

            command.Parameters.AddWithValue("@CompanyId", companyId);
            command.Parameters.AddWithValue("@DateKey", dateKey);

            object? value = await command.ExecuteScalarAsync(cancellationToken);
            if (value is null)
            {
                throw new InvalidOperationException("A transaction number could not be allocated.");
            }

            int sequence = Convert.ToInt32(value);
            return $"TXN-{dateKey}-{companyId:D3}-{sequence:D7}";
        }
    }

    /// <summary>
    /// Single write boundary for inventory balances. Stock rows are changed only here, together
    /// with immutable transaction header and movement lines in one atomic database transaction.
    /// </summary>
    public sealed class InventoryTransactionService
    {
        private const string PostPermission = "inventory.transactions.post";
        private const string AdjustPermission = "inventory.transactions.adjust";
        private const string ReversePermission = "inventory.transactions.reverse";
        private const string ViewPermission = "inventory.transactions.view";
        private const string ReportPermission = "inventory.reports.view";
        private const string AccessDeniedMessage = "You do not have access to this company.";
        private const string ConcurrencyMessage =
            "The stock changed while this transaction was open. Reload the ledger and try again.";
        private const string MissingRowVersionMessage =
            "One or more selected stock rows are missing a concurrency token. Reload the ledger and try again.";
        private const string DatabaseSaveMessage =
            "The inventory transaction could not be completed because the database rejected the change.";

        private readonly PermissionService _permissions;
        private readonly CompanyAccessService _access;
        private readonly ITransactionNumberAllocator _allocator;
        private readonly Func<AppDbContext> _contextFactory;

        public InventoryTransactionService(
            PermissionService permissions,
            CompanyAccessService access,
            ITransactionNumberAllocator allocator,
            Func<AppDbContext>? contextFactory = null)
        {
            _permissions = permissions;
            _access = access;
            _allocator = allocator;
            _contextFactory = contextFactory ?? (() => new AppDbContext());
        }

        public async Task<ServiceResult<InventoryPostingResult>> PostAsync(
            int companyId,
            InventoryPostingRequest request,
            CancellationToken cancellationToken = default)
        {
            _permissions.EnsurePermission(PermissionFor(request?.TransactionType ?? InventoryTransactionType.OpeningStock));

            if (request is null)
            {
                return ServiceResult<InventoryPostingResult>.Fail("Transaction details are required.");
            }

            string? validationError = ValidateRequest(request);
            if (validationError is not null)
            {
                return ServiceResult<InventoryPostingResult>.Fail(validationError);
            }

            for (int attempt = 0; attempt < 3; attempt++)
            {
                using AppDbContext db = _contextFactory();

                if (!await _access.HasAccessAsync(db, companyId, CompanyAccessLevel.Edit, cancellationToken))
                {
                    return ServiceResult<InventoryPostingResult>.Fail(AccessDeniedMessage);
                }

                bool relational = db.Database.IsRelational();
                await using IDbContextTransaction? transaction = relational
                    ? await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken)
                    : null;

                try
                {
                    InventoryPostingResult posted = await PostInCurrentTransactionAsync(
                        db, companyId, request, cancellationToken);

                    if (transaction is not null)
                    {
                        await transaction.CommitAsync(cancellationToken);
                    }

                    return ServiceResult<InventoryPostingResult>.Ok(
                        $"{Describe(request.TransactionType)} posted as {posted.TransactionNumber}.",
                        posted);
                }
                catch (PostingException ex)
                {
                    return ServiceResult<InventoryPostingResult>.Fail(ex.Message);
                }
                catch (DbUpdateConcurrencyException)
                {
                    return ServiceResult<InventoryPostingResult>.Fail(ConcurrencyMessage);
                }
                catch (InvalidOperationException ex) when (ex.Message == MissingRowVersionMessage)
                {
                    return ServiceResult<InventoryPostingResult>.Fail(MissingRowVersionMessage);
                }
                catch (DbUpdateException ex) when (InventoryService.IsUniqueViolation(ex))
                {
                    return ServiceResult<InventoryPostingResult>.Fail(
                        "A duplicate transaction number or opening stock record was detected.");
                }
                catch (DbUpdateException ex) when (IsDeadlock(ex))
                {
                    if (attempt < 2)
                    {
                        continue;
                    }

                    return ServiceResult<InventoryPostingResult>.Fail(
                        "The transaction was retried after a database deadlock and still could not be posted.");
                }
                catch (DbUpdateException)
                {
                    return ServiceResult<InventoryPostingResult>.Fail(DatabaseSaveMessage);
                }
            }

            return ServiceResult<InventoryPostingResult>.Fail(DatabaseSaveMessage);
        }

        /// <summary>
        /// Posts the inventory document using an already-open context/transaction. This is an
        /// additive boundary for Phase 9 receipts: the caller owns the transaction, so an
        /// inventory failure rolls back the purchase document and supplier balance together.
        /// Permission and company access are checked by the caller before this method runs.
        /// </summary>
        internal async Task<InventoryPostingResult> PostInCurrentTransactionAsync(
            AppDbContext db,
            int companyId,
            InventoryPostingRequest request,
            CancellationToken cancellationToken = default)
        {
            DateTime postedAt = DateTime.UtcNow;
            DateTime transactionDate = request.TransactionDateUtc?.ToUniversalTime() ?? postedAt;
            string number = await _allocator.AllocateAsync(db, companyId, transactionDate, cancellationToken);

            int? userId = _access.CurrentUserId;
            var header = new InventoryTransaction
            {
                CompanyId = companyId,
                TransactionNumber = number,
                TransactionType = request.TransactionType,
                Status = InventoryTransactionStatus.Posted,
                TransactionDateUtc = transactionDate,
                Reference = TextRules.Clean(request.Reference),
                Reason = TextRules.Clean(request.Reason),
                CreatedByUserId = userId,
                CreatedAtUtc = postedAt,
                PostedByUserId = userId,
                PostedAtUtc = postedAt
            };

            db.InventoryTransactions.Add(header);

            int lineNumber = 1;
            if (request.TransactionType == InventoryTransactionType.Reversal)
            {
                lineNumber = await PostReversalAsync(
                    db, companyId, request, header, lineNumber, cancellationToken);
            }
            else
            {
                foreach (InventoryPostingLineRequest line in request.Lines)
                {
                    if (request.TransactionType == InventoryTransactionType.Transfer)
                    {
                        lineNumber = await PostTransferLineAsync(
                            db, companyId, header, line, lineNumber, cancellationToken);
                    }
                    else
                    {
                        lineNumber = await PostSingleLineAsync(
                            db,
                            companyId,
                            header,
                            line,
                            ResolveDirection(request.TransactionType, line.Direction),
                            lineNumber,
                            isOpening: request.TransactionType == InventoryTransactionType.OpeningStock,
                            unitCostOverride: null,
                            cancellationToken);
                    }
                }
            }

            await db.SaveChangesAsync(cancellationToken);

            return new InventoryPostingResult
            {
                TransactionId = header.Id,
                TransactionNumber = number,
                LineCount = lineNumber - 1
            };
        }

        public async Task<List<InventoryTransaction>> GetTransactionsAsync(
            int companyId,
            InventoryTransactionFilter filter,
            CancellationToken cancellationToken = default)
        {
            _permissions.EnsurePermission(ViewPermission);

            using AppDbContext db = _contextFactory();

            if (!await _access.HasAccessAsync(db, companyId, CompanyAccessLevel.View, cancellationToken))
            {
                throw new InvalidOperationException(AccessDeniedMessage);
            }

            IQueryable<InventoryTransaction> query = db.InventoryTransactions
                .AsNoTracking()
                .Include(t => t.Lines)
                .Where(t => t.CompanyId == companyId);

            if (filter.FromUtc is DateTime from)
            {
                query = query.Where(t => t.TransactionDateUtc >= from.ToUniversalTime());
            }

            if (filter.ToUtc is DateTime to)
            {
                DateTime exclusiveTo = to.ToUniversalTime().Date.AddDays(1);
                query = query.Where(t => t.TransactionDateUtc < exclusiveTo);
            }

            if (filter.TransactionType is InventoryTransactionType type)
            {
                query = query.Where(t => t.TransactionType == type);
            }

            if (filter.WarehouseId is int warehouseId)
            {
                query = query.Where(t => t.Lines.Any(l => l.WarehouseId == warehouseId));
            }

            if (filter.MedicineId is int medicineId)
            {
                query = query.Where(t => t.Lines.Any(l => l.MedicineId == medicineId));
            }

            if (filter.BatchId is int batchId)
            {
                query = query.Where(t => t.Lines.Any(l => l.BatchId == batchId));
            }

            if (filter.UserId is int userId)
            {
                query = query.Where(t => t.CreatedByUserId == userId || t.PostedByUserId == userId);
            }

            string number = TextRules.Clean(filter.TransactionNumber);
            if (number.Length > 0)
            {
                query = query.Where(t => t.TransactionNumber.Contains(number));
            }

            var transactions = await query
                .OrderByDescending(t => t.TransactionDateUtc)
                .ThenByDescending(t => t.Id)
                .Take(500)
                .ToListAsync(cancellationToken);

            await AttachDisplayFieldsAsync(db, transactions, cancellationToken);
            return transactions;
        }

        public async Task<InventoryTransaction?> GetTransactionDetailAsync(
            int companyId,
            long transactionId,
            CancellationToken cancellationToken = default)
        {
            _permissions.EnsurePermission(ViewPermission);

            using AppDbContext db = _contextFactory();

            if (!await _access.HasAccessAsync(db, companyId, CompanyAccessLevel.View, cancellationToken))
            {
                throw new InvalidOperationException(AccessDeniedMessage);
            }

            var transaction = await db.InventoryTransactions
                .AsNoTracking()
                .Include(t => t.Lines)
                .SingleOrDefaultAsync(
                    t => t.CompanyId == companyId && t.Id == transactionId,
                    cancellationToken);

            if (transaction is not null)
            {
                await AttachDisplayFieldsAsync(db, new[] { transaction }, cancellationToken);
            }

            return transaction;
        }

        public async Task<List<InventoryTransaction>> GetReportRowsAsync(
            int companyId,
            InventoryTransactionFilter filter,
            CancellationToken cancellationToken = default)
        {
            _permissions.EnsurePermission(ReportPermission);
            return await GetTransactionsCoreAsync(companyId, filter, cancellationToken);
        }

        private async Task<List<InventoryTransaction>> GetTransactionsCoreAsync(
            int companyId,
            InventoryTransactionFilter filter,
            CancellationToken cancellationToken)
        {
            using AppDbContext db = _contextFactory();

            if (!await _access.HasAccessAsync(db, companyId, CompanyAccessLevel.View, cancellationToken))
            {
                throw new InvalidOperationException(AccessDeniedMessage);
            }

            IQueryable<InventoryTransaction> query = db.InventoryTransactions
                .AsNoTracking()
                .Include(t => t.Lines)
                .Where(t => t.CompanyId == companyId && t.Status == InventoryTransactionStatus.Posted);

            if (filter.FromUtc is DateTime from)
            {
                query = query.Where(t => t.TransactionDateUtc >= from.ToUniversalTime());
            }

            if (filter.ToUtc is DateTime to)
            {
                DateTime exclusiveTo = to.ToUniversalTime().Date.AddDays(1);
                query = query.Where(t => t.TransactionDateUtc < exclusiveTo);
            }

            var rows = await query
                .OrderByDescending(t => t.TransactionDateUtc)
                .ThenByDescending(t => t.Id)
                .Take(1000)
                .ToListAsync(cancellationToken);

            await AttachDisplayFieldsAsync(db, rows, cancellationToken);
            return rows;
        }

        private static string PermissionFor(InventoryTransactionType type) => type switch
        {
            InventoryTransactionType.Adjustment => AdjustPermission,
            InventoryTransactionType.Reversal => ReversePermission,
            _ => PostPermission
        };

        private static InventoryMovementDirection ResolveDirection(
            InventoryTransactionType type,
            InventoryMovementDirection requested)
            => type switch
            {
                InventoryTransactionType.OpeningStock => InventoryMovementDirection.In,
                InventoryTransactionType.StockIn => InventoryMovementDirection.In,
                InventoryTransactionType.StockOut => InventoryMovementDirection.Out,
                _ => requested
            };

        private static string? ValidateRequest(InventoryPostingRequest request)
        {
            if (request.Lines.Count == 0 && request.TransactionType != InventoryTransactionType.Reversal)
            {
                return "At least one transaction line is required.";
            }

            if (request.TransactionType == InventoryTransactionType.StockOut &&
                string.IsNullOrWhiteSpace(request.Reason) &&
                string.IsNullOrWhiteSpace(request.Reference))
            {
                return "Stock out requires a reason or reference number.";
            }

            if (request.TransactionType is InventoryTransactionType.Adjustment or InventoryTransactionType.Reversal &&
                string.IsNullOrWhiteSpace(request.Reason))
            {
                return "A reason is required for this transaction type.";
            }

            if (request.Reference is { Length: > 200 })
            {
                return "Reference cannot exceed 200 characters.";
            }

            if (request.Reason is { Length: > 1000 })
            {
                return "Reason cannot exceed 1000 characters.";
            }

            foreach (InventoryPostingLineRequest line in request.Lines)
            {
                if (line.WarehouseId <= 0 || line.MedicineId <= 0 || line.BatchId <= 0)
                {
                    return "Every line requires a warehouse, medicine and batch.";
                }

                if (line.Quantity <= 0)
                {
                    return "Every line quantity must be greater than zero.";
                }

                if (line.UnitCost is < 0)
                {
                    return "Unit cost cannot be negative.";
                }

                if (request.TransactionType == InventoryTransactionType.Transfer)
                {
                    if (line.DestinationWarehouseId is null || line.DestinationWarehouseId <= 0)
                    {
                        return "Every transfer line requires a destination warehouse.";
                    }

                    if (line.DestinationWarehouseId == line.WarehouseId)
                    {
                        return "Source and destination warehouses must be different.";
                    }
                }
            }

            return null;
        }

        private async Task<int> PostReversalAsync(
            AppDbContext db,
            int companyId,
            InventoryPostingRequest request,
            InventoryTransaction header,
            int lineNumber,
            CancellationToken cancellationToken)
        {
            long? originalId = request.ReversalOfTransactionId;
            if (originalId is null || originalId.Value <= 0)
            {
                throw new PostingException("Select the posted transaction to reverse.");
            }

            bool alreadyReversed = await db.InventoryTransactions.AnyAsync(
                t => t.CompanyId == companyId && t.ReversalOfTransactionId == originalId.Value,
                cancellationToken);

            if (alreadyReversed)
            {
                throw new PostingException("This transaction has already been reversed.");
            }

            var original = await db.InventoryTransactions
                .Include(t => t.Lines)
                .SingleOrDefaultAsync(
                    t => t.CompanyId == companyId &&
                         t.Id == originalId.Value &&
                         t.Status == InventoryTransactionStatus.Posted,
                    cancellationToken);

            if (original is null || original.TransactionType == InventoryTransactionType.Reversal)
            {
                throw new PostingException("The original posted transaction could not be found.");
            }

            if (request.Lines.Count != original.Lines.Count)
            {
                throw new PostingException("Reload the transaction before reversing it; its lines changed.");
            }

            header.ReversalOfCompanyId = companyId;
            header.ReversalOfTransactionId = original.Id;
            header.Reference = TextRules.Clean(request.Reference.Length > 0
                ? request.Reference
                : $"Reversal of {original.TransactionNumber}");

            for (int index = 0; index < original.Lines.Count; index++)
            {
                InventoryTransactionLine originalLine = original.Lines
                    .OrderBy(l => l.LineNumber)
                    .ElementAt(index);
                InventoryPostingLineRequest input = request.Lines[index];

                if (input.WarehouseId != originalLine.WarehouseId ||
                    input.MedicineId != originalLine.MedicineId ||
                    input.BatchId != originalLine.BatchId ||
                    input.Quantity != originalLine.Quantity)
                {
                    throw new PostingException("Reversal lines must match the original transaction lines.");
                }

                InventoryMovementDirection reverseDirection = originalLine.Direction == InventoryMovementDirection.In
                    ? InventoryMovementDirection.Out
                    : InventoryMovementDirection.In;

                lineNumber = await PostSingleLineAsync(
                    db,
                    companyId,
                    header,
                    input,
                    reverseDirection,
                    lineNumber,
                    isOpening: false,
                    unitCostOverride: originalLine.UnitCost,
                    cancellationToken);
            }

            return lineNumber;
        }

        private async Task<int> PostTransferLineAsync(
            AppDbContext db,
            int companyId,
            InventoryTransaction header,
            InventoryPostingLineRequest input,
            int lineNumber,
            CancellationToken cancellationToken)
        {
            int destinationId = input.DestinationWarehouseId!.Value;

            InventoryStock source = await RequireStockAsync(
                db,
                companyId,
                input.WarehouseId,
                input.BatchId,
                input.RowVersion,
                cancellationToken);

            int available = source.Quantity - source.ReservedQuantity;
            if (available < input.Quantity)
            {
                throw new PostingException(
                    "Not enough available quantity to transfer. Reserved stock cannot be moved.");
            }

            int sourceBefore = source.Quantity;
            int sourceReservedBefore = source.ReservedQuantity;
            int destinationBefore = 0;
            int destinationReservedBefore = 0;

            Batch batch = await RequireEligibleBatchAsync(
                db, companyId, input.BatchId, input.MedicineId, cancellationToken);
            await RequireActiveWarehouseAsync(db, companyId, input.WarehouseId, cancellationToken);
            await RequireActiveWarehouseAsync(db, companyId, destinationId, cancellationToken);

            source.Quantity -= input.Quantity;
            source.UpdatedAt = DateTime.UtcNow;

            InventoryStock? destination = await FindStockAsync(
                db, companyId, destinationId, input.BatchId, cancellationToken);

            decimal unitCost = input.UnitCost ?? batch.PurchasePrice;

            if (destination is null)
            {
                destination = new InventoryStock
                {
                    CompanyId = companyId,
                    WarehouseId = destinationId,
                    BatchId = input.BatchId,
                    Quantity = input.Quantity,
                    ReservedQuantity = 0,
                    CreatedAt = DateTime.UtcNow
                };

                db.InventoryStocks.Add(destination);
            }
            else
            {
                RequireMatchingRowVersion(destination, input.DestinationRowVersion);
                ApplyRowVersion(db, destination, input.DestinationRowVersion);
                destinationBefore = destination.Quantity;
                destinationReservedBefore = destination.ReservedQuantity;
                destination.Quantity = checked(destination.Quantity + input.Quantity);
                destination.UpdatedAt = DateTime.UtcNow;
            }

            db.InventoryTransactionLines.Add(CreateLine(
                companyId,
                header,
                lineNumber++,
                input,
                InventoryMovementDirection.Out,
                input.WarehouseId,
                unitCost,
                sourceBefore,
                source.Quantity,
                sourceReservedBefore,
                sourceReservedBefore));

            db.InventoryTransactionLines.Add(CreateLine(
                companyId,
                header,
                lineNumber++,
                input,
                InventoryMovementDirection.In,
                destinationId,
                unitCost,
                destinationBefore,
                destination.Quantity,
                destinationReservedBefore,
                destination.ReservedQuantity));

            return lineNumber;
        }

        private async Task<int> PostSingleLineAsync(
            AppDbContext db,
            int companyId,
            InventoryTransaction header,
            InventoryPostingLineRequest input,
            InventoryMovementDirection direction,
            int lineNumber,
            bool isOpening,
            CancellationToken cancellationToken)
            => await PostSingleLineAsync(
                db,
                companyId,
                header,
                input,
                direction,
                lineNumber,
                isOpening,
                input.UnitCost,
                cancellationToken);

        private async Task<int> PostSingleLineAsync(
            AppDbContext db,
            int companyId,
            InventoryTransaction header,
            InventoryPostingLineRequest input,
            InventoryMovementDirection direction,
            int lineNumber,
            bool isOpening,
            decimal? unitCostOverride,
            CancellationToken cancellationToken)
        {
            Batch batch = await RequireEligibleBatchAsync(
                db, companyId, input.BatchId, input.MedicineId, cancellationToken);
            await RequireActiveWarehouseAsync(db, companyId, input.WarehouseId, cancellationToken);

            InventoryStock? stock = await FindStockAsync(
                db, companyId, input.WarehouseId, input.BatchId, cancellationToken);

            if (isOpening && stock is not null)
            {
                throw new PostingException(
                    "Opening stock already exists for this warehouse and batch. Use a stock receipt instead.");
            }

            int before = stock?.Quantity ?? 0;
            int reservedBefore = stock?.ReservedQuantity ?? 0;

            if (stock is null)
            {
                if (direction == InventoryMovementDirection.Out)
                {
                    throw new PostingException(
                        "No stock record exists for this warehouse and batch.");
                }

                stock = new InventoryStock
                {
                    CompanyId = companyId,
                    WarehouseId = input.WarehouseId,
                    BatchId = input.BatchId,
                    Quantity = input.Quantity,
                    ReservedQuantity = 0,
                    CreatedAt = DateTime.UtcNow
                };

                db.InventoryStocks.Add(stock);
            }
            else
            {
                RequireMatchingRowVersion(stock, input.RowVersion);
                ApplyRowVersion(db, stock, input.RowVersion);

                if (direction == InventoryMovementDirection.In)
                {
                    stock.Quantity = checked(stock.Quantity + input.Quantity);
                }
                else
                {
                    int available = stock.Quantity - stock.ReservedQuantity;
                    if (available < input.Quantity)
                    {
                        throw new PostingException(
                            "Not enough available quantity for this movement. Reserved stock cannot be moved.");
                    }

                    stock.Quantity -= input.Quantity;
                }

                stock.UpdatedAt = DateTime.UtcNow;
            }

            decimal unitCost = unitCostOverride ?? input.UnitCost ?? batch.PurchasePrice;

            db.InventoryTransactionLines.Add(CreateLine(
                companyId,
                header,
                lineNumber,
                input,
                direction,
                input.WarehouseId,
                unitCost,
                before,
                stock.Quantity,
                reservedBefore,
                stock.ReservedQuantity));

            return lineNumber + 1;
        }

        private static InventoryTransactionLine CreateLine(
            int companyId,
            InventoryTransaction header,
            int lineNumber,
            InventoryPostingLineRequest input,
            InventoryMovementDirection direction,
            int warehouseId,
            decimal unitCost,
            int before,
            int after,
            int reservedBefore,
            int reservedAfter)
            => new()
            {
                CompanyId = companyId,
                Transaction = header,
                LineNumber = lineNumber,
                WarehouseId = warehouseId,
                MedicineId = input.MedicineId,
                BatchId = input.BatchId,
                Direction = direction,
                Quantity = input.Quantity,
                UnitCost = unitCost,
                QuantityBefore = before,
                QuantityAfter = after,
                ReservedQuantityBefore = reservedBefore,
                ReservedQuantityAfter = reservedAfter,
                Reference = TextRules.CleanOrNull(header.Reference),
                Reason = TextRules.CleanOrNull(header.Reason)
            };

        private static async Task<Batch> RequireEligibleBatchAsync(
            AppDbContext db,
            int companyId,
            int batchId,
            int medicineId,
            CancellationToken cancellationToken)
        {
            Batch? batch = await db.Batches
                .AsNoTracking()
                .SingleOrDefaultAsync(
                    b => b.CompanyId == companyId && b.Id == batchId,
                    cancellationToken);

            if (batch is null || batch.MedicineId != medicineId)
            {
                throw new PostingException("The selected batch does not belong to the selected medicine and company.");
            }

            if (!batch.IsActive)
            {
                throw new PostingException("The selected batch is inactive.");
            }

            if (batch.ExpiryDate < DateOnly.FromDateTime(DateTime.UtcNow))
            {
                throw new PostingException("Expired batches cannot receive stock movements.");
            }

            return batch;
        }

        private static async Task RequireActiveWarehouseAsync(
            AppDbContext db,
            int companyId,
            int warehouseId,
            CancellationToken cancellationToken)
        {
            bool active = await db.Warehouses
                .AsNoTracking()
                .AnyAsync(
                    w => w.CompanyId == companyId && w.Id == warehouseId && w.IsActive,
                    cancellationToken);

            if (!active)
            {
                throw new PostingException("The selected warehouse is not active for this company.");
            }
        }

        private static Task<InventoryStock?> FindStockAsync(
            AppDbContext db,
            int companyId,
            int warehouseId,
            int batchId,
            CancellationToken cancellationToken)
            => db.InventoryStocks.SingleOrDefaultAsync(
                s => s.CompanyId == companyId &&
                     s.WarehouseId == warehouseId &&
                     s.BatchId == batchId,
                cancellationToken);

        private static async Task<InventoryStock> RequireStockAsync(
            AppDbContext db,
            int companyId,
            int warehouseId,
            int batchId,
            byte[]? rowVersion,
            CancellationToken cancellationToken)
        {
            InventoryStock? stock = await FindStockAsync(
                db, companyId, warehouseId, batchId, cancellationToken);

            if (stock is null)
            {
                throw new PostingException("No stock record exists for this warehouse and batch.");
            }

            RequireMatchingRowVersion(stock, rowVersion);
            ApplyRowVersion(db, stock, rowVersion);
            return stock;
        }

        private static void RequireMatchingRowVersion(InventoryStock stock, byte[]? expected)
        {
            if (stock.RowVersion is not { Length: > 0 })
            {
                throw new InvalidOperationException(MissingRowVersionMessage);
            }

            if (expected is not { Length: > 0 } || !stock.RowVersion.AsSpan().SequenceEqual(expected))
            {
                throw new DbUpdateConcurrencyException(ConcurrencyMessage);
            }
        }

        private static void ApplyRowVersion(
            AppDbContext db,
            InventoryStock stock,
            byte[]? expected)
        {
            if (expected is { Length: > 0 })
            {
                db.Entry(stock).Property(s => s.RowVersion).OriginalValue = expected;
            }
        }

        private static async Task AttachDisplayFieldsAsync(
            AppDbContext db,
            IEnumerable<InventoryTransaction> transactions,
            CancellationToken cancellationToken)
        {
            var rows = transactions.ToList();
            if (rows.Count == 0)
            {
                return;
            }

            var headers = rows.Select(t => t.Id).ToHashSet();
            var lineRows = await db.InventoryTransactionLines
                .AsNoTracking()
                .Where(l => headers.Contains(l.TransactionId))
                .ToListAsync(cancellationToken);

            var warehouseIds = lineRows.Select(l => l.WarehouseId).Distinct().ToList();
            var medicineIds = lineRows.Select(l => l.MedicineId).Distinct().ToList();
            var batchIds = lineRows.Select(l => l.BatchId).Distinct().ToList();
            int headerCompanyId = rows[0].CompanyId;

            var reversedOriginalIds = (await db.InventoryTransactions
                .AsNoTracking()
                .Where(t => t.CompanyId == headerCompanyId && t.ReversalOfTransactionId != null)
                .Select(t => t.ReversalOfTransactionId!.Value)
                .ToListAsync(cancellationToken))
                .ToHashSet();

            var warehouses = await db.Warehouses
                .AsNoTracking()
                .Where(w => warehouseIds.Contains(w.Id))
                .Select(w => new { w.Id, w.Name })
                .ToDictionaryAsync(w => w.Id, w => w.Name, cancellationToken);

            var medicines = await db.Medicines
                .AsNoTracking()
                .Where(m => medicineIds.Contains(m.MedicineId))
                .Select(m => new { m.MedicineId, m.MedicineName })
                .ToDictionaryAsync(m => m.MedicineId, m => m.MedicineName, cancellationToken);

            var batches = await db.Batches
                .AsNoTracking()
                .Where(b => batchIds.Contains(b.Id))
                .Select(b => new { b.Id, b.BatchNumber })
                .ToDictionaryAsync(b => b.Id, b => b.BatchNumber, cancellationToken);

            var users = await db.Users
                .AsNoTracking()
                .Select(u => new { u.Id, u.Username })
                .ToDictionaryAsync(u => u.Id, u => u.Username, cancellationToken);

            var reversalSources = reversedOriginalIds.Count == 0
                ? new Dictionary<long, string>()
                : await db.InventoryTransactions
                    .AsNoTracking()
                    .Where(t => t.CompanyId == headerCompanyId && reversedOriginalIds.Contains(t.Id))
                    .Select(t => new { t.Id, t.TransactionNumber })
                    .ToDictionaryAsync(t => t.Id, t => t.TransactionNumber, cancellationToken);

            var linesByTransaction = lineRows
                .GroupBy(l => l.TransactionId)
                .ToDictionary(g => g.Key, g => g.OrderBy(l => l.LineNumber).ToList());

            foreach (InventoryTransaction row in rows)
            {
                row.CreatedByUsername = userLookup(users, row.CreatedByUserId);
                row.PostedByUsername = userLookup(users, row.PostedByUserId);
                row.HasReversal = reversedOriginalIds.Contains(row.Id);

                if (row.ReversalOfTransactionId is long originalId &&
                    reversalSources.TryGetValue(originalId, out string? originalNumber))
                {
                    row.ReversalSourceNumber = originalNumber;
                }

                if (!linesByTransaction.TryGetValue(row.Id, out List<InventoryTransactionLine>? lines))
                {
                    continue;
                }

                row.Lines = lines;

                foreach (InventoryTransactionLine line in lines)
                {
                    if (warehouses.TryGetValue(line.WarehouseId, out string? warehouse))
                    {
                        line.WarehouseName = warehouse;
                    }

                    if (medicines.TryGetValue(line.MedicineId, out string? medicine))
                    {
                        line.MedicineName = medicine;
                    }

                    if (batches.TryGetValue(line.BatchId, out string? batch))
                    {
                        line.BatchNumber = batch;
                    }
                }

                row.WarehouseNames = string.Join(", ", lines
                    .Select(l => l.WarehouseName)
                    .Where(n => !string.IsNullOrWhiteSpace(n))
                    .Distinct());
                row.MedicineNames = string.Join(", ", lines
                    .Select(l => l.MedicineName)
                    .Where(n => !string.IsNullOrWhiteSpace(n))
                    .Distinct());
                row.BatchNumbers = string.Join(", ", lines
                    .Select(l => l.BatchNumber)
                    .Where(n => !string.IsNullOrWhiteSpace(n))
                    .Distinct());
            }

            static string userLookup(Dictionary<int, string> source, int? id)
                => id is int userId && source.TryGetValue(userId, out string? name)
                    ? name
                    : "system";
        }

        private static bool IsDeadlock(DbUpdateException ex)
            => ex.InnerException is SqlException sql && (sql.Number == 1205 || sql.Number == 1222);

        private static string Describe(InventoryTransactionType type) => type switch
        {
            InventoryTransactionType.OpeningStock => "Opening stock",
            InventoryTransactionType.StockIn => "Stock in",
            InventoryTransactionType.StockOut => "Stock out",
            InventoryTransactionType.Transfer => "Transfer",
            InventoryTransactionType.Adjustment => "Adjustment",
            InventoryTransactionType.Reversal => "Reversal",
            _ => "Inventory transaction"
        };

        internal sealed class PostingException : Exception
        {
            public PostingException(string message)
                : base(message)
            {
            }
        }
    }
}
