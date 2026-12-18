using MedicareWholesale.Wpf.Data;
using MedicareWholesale.Wpf.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using System.Data;
using System.Security.Cryptography;
using System.Text;

namespace MedicareWholesale.Wpf.Services
{
    public sealed class GoodsReceiptLineRequest
    {
        /// <summary>Existing purchase order line to receive against.</summary>
        public long PurchaseOrderLineId { get; init; }

        /// <summary>Concurrency token from the purchase order line shown to the user.</summary>
        public byte[]? RowVersion { get; init; }

        public int WarehouseId { get; init; }

        public int QuantityReceived { get; init; }

        /// <summary>Existing batch id, or 0 to create/reuse a batch from the fields below.</summary>
        public int BatchId { get; init; }

        public string BatchNumber { get; init; } = string.Empty;

        public DateOnly? ManufacturingDate { get; init; }

        public DateOnly? ExpiryDate { get; init; }

        /// <summary>Required when a stock row already exists for this warehouse and batch.</summary>
        public byte[]? StockRowVersion { get; init; }
    }

    public sealed class GoodsReceiptRequest
    {
        public long PurchaseOrderId { get; init; }

        /// <summary>Stable client-generated key; posting the same key twice returns the same receipt.</summary>
        public string IdempotencyKey { get; init; } = string.Empty;

        public DateTime? ReceivedDateUtc { get; init; }

        public string Reference { get; init; } = string.Empty;

        public string Notes { get; init; } = string.Empty;

        public IReadOnlyList<GoodsReceiptLineRequest> Lines { get; init; } = Array.Empty<GoodsReceiptLineRequest>();
    }

    public sealed class GoodsReceiptFilter
    {
        public string? ReceiptNumber { get; init; }

        public long? PurchaseOrderId { get; init; }

        public int? SupplierId { get; init; }

        public DateTime? FromUtc { get; init; }

        public DateTime? ToUtc { get; init; }
    }

    /// <summary>
    /// Goods receiving write boundary. One receipt atomically: (1) validates the approved
    /// purchase order, (2) creates or reuses batches, (3) posts Phase 7 stock-in lines,
    /// (4) updates received quantities, (5) increases only the supplier's system-owned
    /// TransactionBalance, and (6) writes audit rows. Any failure rolls all of it back.
    /// </summary>
    public sealed class GoodsReceiptService
    {
        private const string ViewPermission = "purchases.view";
        private const string ReceivePermission = "purchases.receive";
        private const string InventoryPostPermission = "inventory.transactions.post";

        private const int ReferenceMaxLength = 200;
        private const int NotesMaxLength = 1000;
        private const int IdempotencyKeyMaxLength = 150;
        private const int BatchNumberMaxLength = 60;
        private const int MaxLines = 200;

        private const string AccessDeniedMessage = "You do not have access to this company.";
        private const string ConcurrencyMessage =
            "The purchase order, batch, or stock changed while this receipt was open. Reload it and try again.";
        private const string MissingRowVersionMessage =
            "A purchase order line is missing its concurrency token. Reload the order and try again.";
        private const string DatabaseSaveMessage =
            "The goods receipt could not be completed because the database rejected the change.";

        private readonly PermissionService _permissions;
        private readonly CompanyAccessService _access;
        private readonly InventoryTransactionService _inventory;
        private readonly IPurchaseNumberAllocator _allocator;
        private readonly Func<AppDbContext> _contextFactory;

        public GoodsReceiptService(
            PermissionService permissions,
            CompanyAccessService access,
            InventoryTransactionService inventory,
            IPurchaseNumberAllocator? allocator = null,
            Func<AppDbContext>? contextFactory = null)
        {
            _permissions = permissions ?? throw new ArgumentNullException(nameof(permissions));
            _access = access ?? throw new ArgumentNullException(nameof(access));
            _inventory = inventory ?? throw new ArgumentNullException(nameof(inventory));
            _allocator = allocator ?? new SqlPurchaseNumberAllocator();
            _contextFactory = contextFactory ?? (() => new AppDbContext());
        }

        public async Task<List<GoodsReceipt>> SearchAsync(
            int companyId,
            GoodsReceiptFilter? filter = null,
            CancellationToken cancellationToken = default)
        {
            _permissions.EnsurePermission(ViewPermission);

            using var db = _contextFactory();
            await RequireAccessAsync(db, companyId, CompanyAccessLevel.View, cancellationToken);

            IQueryable<GoodsReceipt> query = db.GoodsReceipts
                .AsNoTracking()
                .Include(r => r.Lines)
                .Where(r => r.CompanyId == companyId);

            filter ??= new GoodsReceiptFilter();
            string number = TextRules.Clean(filter.ReceiptNumber);
            if (number.Length > 0)
            {
                query = query.Where(r => r.ReceiptNumber.Contains(number));
            }

            if (filter.PurchaseOrderId is long orderId)
            {
                query = query.Where(r => r.PurchaseOrderId == orderId);
            }

            if (filter.SupplierId is int supplierId)
            {
                query = query.Where(r => r.SupplierId == supplierId);
            }

            if (filter.FromUtc is DateTime from)
            {
                query = query.Where(r => r.ReceivedDateUtc >= from.ToUniversalTime());
            }

            if (filter.ToUtc is DateTime to)
            {
                query = query.Where(r => r.ReceivedDateUtc < to.ToUniversalTime().Date.AddDays(1));
            }

            List<GoodsReceipt> receipts = await query
                .OrderByDescending(r => r.ReceivedDateUtc)
                .ThenByDescending(r => r.GoodsReceiptId)
                .Take(500)
                .ToListAsync(cancellationToken);

            await AttachDisplayFieldsAsync(db, receipts, cancellationToken);
            return receipts;
        }

        public async Task<GoodsReceipt?> GetByIdAsync(
            int companyId,
            long goodsReceiptId,
            CancellationToken cancellationToken = default)
        {
            _permissions.EnsurePermission(ViewPermission);

            using var db = _contextFactory();
            await RequireAccessAsync(db, companyId, CompanyAccessLevel.View, cancellationToken);

            GoodsReceipt? receipt = await db.GoodsReceipts
                .AsNoTracking()
                .Include(r => r.Lines)
                .SingleOrDefaultAsync(
                    r => r.CompanyId == companyId && r.GoodsReceiptId == goodsReceiptId,
                    cancellationToken);

            if (receipt is not null)
            {
                await AttachDisplayFieldsAsync(db, new[] { receipt }, cancellationToken);
            }

            return receipt;
        }

        public async Task<ServiceResult<GoodsReceipt>> CreateAsync(
            int companyId,
            GoodsReceiptRequest request,
            CancellationToken cancellationToken = default)
        {
            // Stock is owned by the Phase 7 boundary, so both permissions are required.
            _permissions.EnsurePermission(ReceivePermission);
            _permissions.EnsurePermission(InventoryPostPermission);

            string? validation = ValidateRequest(request);
            if (validation is not null)
            {
                return ServiceResult<GoodsReceipt>.Fail(validation);
            }

            string hash = ComputeRequestHash(request!);

            try
            {
                using var db = _contextFactory();
                var transaction = db.Database.IsRelational()
                    ? await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken)
                    : null;
                await using (transaction)
                {
                    if (!await _access.HasAccessAsync(db, companyId, CompanyAccessLevel.Edit, cancellationToken))
                    {
                        return ServiceResult<GoodsReceipt>.Fail(AccessDeniedMessage);
                    }

                    GoodsReceipt? existing = await db.GoodsReceipts
                        .AsNoTracking()
                        .SingleOrDefaultAsync(
                            r => r.CompanyId == companyId && r.IdempotencyKey == request!.IdempotencyKey.Trim(),
                            cancellationToken);

                    if (existing is not null)
                    {
                        if (!string.Equals(existing.RequestHash, hash, StringComparison.Ordinal))
                        {
                            return ServiceResult<GoodsReceipt>.Fail(
                                "This idempotency key was already used for a different goods receipt.");
                        }

                        existing.WasReplayed = true;
                        return ServiceResult<GoodsReceipt>.Ok(
                            "Goods receipt already posted; the existing document was returned.", existing);
                    }

                    PurchaseOrder? order = await db.PurchaseOrders
                        .Include(o => o.Lines)
                        .SingleOrDefaultAsync(
                            o => o.CompanyId == companyId && o.PurchaseOrderId == request!.PurchaseOrderId,
                            cancellationToken);

                    if (order is null)
                    {
                        return ServiceResult<GoodsReceipt>.Fail("Purchase order not found.");
                    }

                    if (order.Status is not (PurchaseOrderStatus.Approved or PurchaseOrderStatus.PartiallyReceived))
                    {
                        return ServiceResult<GoodsReceipt>.Fail(
                            "Only approved or partially received purchase orders can receive goods.");
                    }

                    Supplier? supplier = await db.Suppliers
                        .AsNoTracking()
                        .SingleOrDefaultAsync(
                            s => s.CompanyId == companyId && s.SupplierId == order.SupplierId,
                            cancellationToken);

                    if (supplier is null || !supplier.IsActive)
                    {
                        return ServiceResult<GoodsReceipt>.Fail("The purchase order supplier is not active.");
                    }

                    var requestLineIds = request!.Lines.Select(l => l.PurchaseOrderLineId).ToList();
                    if (requestLineIds.Distinct().Count() != requestLineIds.Count)
                    {
                        return ServiceResult<GoodsReceipt>.Fail(
                            "A purchase order line cannot be received more than once in the same receipt.");
                    }

                    DateTime receivedDate = request.ReceivedDateUtc?.ToUniversalTime() ?? DateTime.UtcNow;
                    var resolved = new List<ResolvedLine>();
                    var postingLines = new List<InventoryPostingLineRequest>();
                    int? singleWarehouseId = null;

                    foreach (GoodsReceiptLineRequest input in request.Lines)
                    {
                        PurchaseOrderLine? poLine = order.Lines
                            .SingleOrDefault(l => l.PurchaseOrderLineId == input.PurchaseOrderLineId);

                        if (poLine is null || poLine.CompanyId != companyId)
                        {
                            return ServiceResult<GoodsReceipt>.Fail(
                                "A receipt line does not belong to this purchase order and company.");
                        }

                        if (input.RowVersion is not { Length: > 0 } || poLine.RowVersion is not { Length: > 0 })
                        {
                            return ServiceResult<GoodsReceipt>.Fail(MissingRowVersionMessage);
                        }

                        int remaining = poLine.QuantityOrdered - poLine.QuantityReceived;
                        if (input.QuantityReceived <= 0 || input.QuantityReceived > remaining)
                        {
                            return ServiceResult<GoodsReceipt>.Fail(
                                "Received quantity must be greater than zero and cannot exceed the outstanding quantity.");
                        }

                        if (!await db.Warehouses.AnyAsync(
                                w => w.CompanyId == companyId && w.Id == input.WarehouseId && w.IsActive,
                                cancellationToken))
                        {
                            return ServiceResult<GoodsReceipt>.Fail(
                                "Every receipt line must use an active warehouse from this company.");
                        }

                        if (singleWarehouseId is int warehouseId && warehouseId != input.WarehouseId)
                        {
                            return ServiceResult<GoodsReceipt>.Fail(
                                "One goods receipt can only put stock into a single warehouse.");
                        }

                        singleWarehouseId = input.WarehouseId;

                        if (!await db.Medicines.AnyAsync(
                                m => m.CompanyId == companyId &&
                                     m.MedicineId == poLine.MedicineId &&
                                     m.IsActive,
                                cancellationToken))
                        {
                            return ServiceResult<GoodsReceipt>.Fail(
                                "Every receipt line must use an active medicine from this company.");
                        }

                        Batch? batch = await ResolveBatchAsync(
                            db, companyId, poLine, input, cancellationToken);
                        if (batch is null)
                        {
                            return ServiceResult<GoodsReceipt>.Fail(
                                "The batch must be active, not expired, and belong to this medicine and company.");
                        }

                        InventoryStock? stock = await db.InventoryStocks.SingleOrDefaultAsync(
                            s => s.CompanyId == companyId &&
                                 s.WarehouseId == input.WarehouseId &&
                                 s.BatchId == batch.Id,
                            cancellationToken);

                        if (stock is not null && input.StockRowVersion is not { Length: > 0 })
                        {
                            return ServiceResult<GoodsReceipt>.Fail(
                                "This batch already has stock in the selected warehouse. Reload stock and try again.");
                        }

                        resolved.Add(new ResolvedLine(poLine, input, batch.Id, input.RowVersion));

                        postingLines.Add(new InventoryPostingLineRequest
                        {
                            WarehouseId = input.WarehouseId,
                            MedicineId = poLine.MedicineId,
                            BatchId = batch.Id,
                            Direction = InventoryMovementDirection.In,
                            Quantity = input.QuantityReceived,
                            UnitCost = poLine.UnitCost,
                            RowVersion = input.StockRowVersion
                        });
                    }

                    string receiptNumber = await _allocator.AllocateAsync(
                        db,
                        companyId,
                        PurchaseDocumentType.GoodsReceipt,
                        receivedDate,
                        cancellationToken);

                    InventoryPostingRequest postingRequest = new()
                    {
                        TransactionType = InventoryTransactionType.StockIn,
                        TransactionDateUtc = receivedDate,
                        Reference = receiptNumber,
                        Reason = TextRules.Clean(request.Notes),
                        Lines = postingLines
                    };

                    InventoryPostingResult posting = await _inventory.PostInCurrentTransactionAsync(
                        db, companyId, postingRequest, cancellationToken);

                    Dictionary<int, long> postedLines = await db.InventoryTransactionLines
                        .AsNoTracking()
                        .Where(l => l.CompanyId == companyId && l.TransactionId == posting.TransactionId)
                        .ToDictionaryAsync(l => l.LineNumber, l => l.Id, cancellationToken);

                    var receipt = new GoodsReceipt
                    {
                        CompanyId = companyId,
                        PurchaseOrderId = order.PurchaseOrderId,
                        SupplierId = order.SupplierId,
                        WarehouseId = singleWarehouseId!.Value,
                        ReceiptNumber = receiptNumber,
                        IdempotencyKey = request.IdempotencyKey.Trim(),
                        RequestHash = hash,
                        ReceivedDateUtc = receivedDate,
                        Reference = TextRules.CleanOrNull(request.Reference),
                        Notes = TextRules.CleanOrNull(request.Notes),
                        TotalAmount = 0m,
                        InventoryTransactionId = posting.TransactionId,
                        CreatedByUserId = _access.CurrentUserId,
                        CreatedAtUtc = DateTime.UtcNow
                    };

                    decimal delta = 0m;
                    int lineNumber = 1;
                    foreach (ResolvedLine line in resolved)
                    {
                        decimal extendedCost = decimal.Round(
                            line.Input.QuantityReceived * line.PurchaseLine.UnitCost,
                            2,
                            MidpointRounding.AwayFromZero);

                        receipt.Lines.Add(new GoodsReceiptLine
                        {
                            CompanyId = companyId,
                            PurchaseOrderLineId = line.PurchaseLine.PurchaseOrderLineId,
                            MedicineId = line.PurchaseLine.MedicineId,
                            BatchId = line.BatchId,
                            InventoryTransactionId = posting.TransactionId,
                            InventoryTransactionLineId = postedLines[lineNumber],
                            QuantityReceived = line.Input.QuantityReceived,
                            UnitCost = line.PurchaseLine.UnitCost,
                            ExtendedCost = extendedCost
                        });

                        db.Entry(line.PurchaseLine)
                            .Property(l => l.RowVersion)
                            .OriginalValue = line.RowVersion;
                        line.PurchaseLine.QuantityReceived += line.Input.QuantityReceived;
                        lineNumber++;
                        delta += extendedCost;
                    }

                    if (!PartnerValidation.IsValidMoney(delta))
                    {
                        return ServiceResult<GoodsReceipt>.Fail("The received amount is invalid.");
                    }

                    db.Entry(order).Property(o => o.RowVersion).OriginalValue = order.RowVersion!;
                    order.ReceivedAmount = decimal.Round(
                        order.ReceivedAmount + delta, 2, MidpointRounding.AwayFromZero);
                    order.Status = order.Lines.All(l => l.QuantityReceived >= l.QuantityOrdered)
                        ? PurchaseOrderStatus.Received
                        : PurchaseOrderStatus.PartiallyReceived;
                    receipt.TotalAmount = delta;

                    decimal newTransactionBalance = decimal.Round(
                        supplier.TransactionBalance + delta, 2, MidpointRounding.AwayFromZero);

                    if (!PartnerValidation.IsValidMoney(newTransactionBalance))
                    {
                        return ServiceResult<GoodsReceipt>.Fail("The supplier balance would be invalid.");
                    }

                    var trackedSupplier = await db.Suppliers.SingleAsync(
                        s => s.CompanyId == companyId && s.SupplierId == order.SupplierId,
                        cancellationToken);

                    if (trackedSupplier.RowVersion is not { Length: > 0 })
                    {
                        return ServiceResult<GoodsReceipt>.Fail(
                            "The supplier is missing its concurrency token. Reload and try again.");
                    }

                    db.Entry(trackedSupplier)
                        .Property(s => s.RowVersion)
                        .OriginalValue = trackedSupplier.RowVersion;
                    trackedSupplier.TransactionBalance = newTransactionBalance;
                    trackedSupplier.CurrentBalance = decimal.Round(
                        trackedSupplier.OpeningBalance + newTransactionBalance,
                        2,
                        MidpointRounding.AwayFromZero);
                    trackedSupplier.UpdatedAt = DateTime.UtcNow;

                    db.GoodsReceipts.Add(receipt);
                    await db.SaveChangesAsync(cancellationToken);

                    AddAudit(
                        db,
                        companyId,
                        order.PurchaseOrderId,
                        receipt.GoodsReceiptId,
                        "Received",
                        $"Posted goods receipt '{receipt.ReceiptNumber}' for {receipt.Lines.Count} line(s). " +
                        $"Supplier transaction balance increased by {delta:0.00}. " +
                        $"Inventory transaction: {posting.TransactionNumber}.");
                    await db.SaveChangesAsync(cancellationToken);

                    if (transaction is not null)
                    {
                        await transaction.CommitAsync(cancellationToken);
                    }

                    receipt.SupplierName = supplier.Name;
                    return ServiceResult<GoodsReceipt>.Ok("Goods receipt posted.", receipt);
                }
            }
            catch (InventoryTransactionService.PostingException ex)
            {
                return ServiceResult<GoodsReceipt>.Fail(ex.Message);
            }
            catch (DbUpdateConcurrencyException)
            {
                return ServiceResult<GoodsReceipt>.Fail(ConcurrencyMessage);
            }
            catch (DbUpdateException ex) when (PartnerValidation.IsUniqueViolation(ex))
            {
                return ServiceResult<GoodsReceipt>.Fail(
                    "A duplicate receipt number or idempotency key was detected. Retry once.");
            }
            catch (DbUpdateException)
            {
                return ServiceResult<GoodsReceipt>.Fail(DatabaseSaveMessage);
            }
            catch (InvalidOperationException ex)
            {
                return ServiceResult<GoodsReceipt>.Fail(ex.Message);
            }
        }

        private static async Task<Batch?> ResolveBatchAsync(
            AppDbContext db,
            int companyId,
            PurchaseOrderLine poLine,
            GoodsReceiptLineRequest input,
            CancellationToken cancellationToken)
        {
            DateOnly today = DateOnly.FromDateTime(DateTime.UtcNow);

            if (input.BatchId > 0)
            {
                Batch? existing = await db.Batches
                    .AsNoTracking()
                    .SingleOrDefaultAsync(
                        b => b.CompanyId == companyId &&
                             b.MedicineId == poLine.MedicineId &&
                             b.Id == input.BatchId,
                        cancellationToken);

                return existing is { IsActive: true } && existing.ExpiryDate >= today
                    ? existing
                    : null;
            }

            string batchNumber = TextRules.Clean(input.BatchNumber);
            if (batchNumber.Length == 0 || batchNumber.Length > BatchNumberMaxLength)
            {
                return null;
            }

            string normalized = TextRules.Normalize(batchNumber);
            Batch? found = await db.Batches
                .SingleOrDefaultAsync(
                    b => b.CompanyId == companyId &&
                         b.MedicineId == poLine.MedicineId &&
                         b.NormalizedBatchNumber == normalized,
                    cancellationToken);

            if (found is not null)
            {
                // Never rewrite an existing batch price; later receipts keep the original valuation.
                return found is { IsActive: true } && found.ExpiryDate >= today
                    ? found
                    : null;
            }

            if (input.ExpiryDate is null || input.ExpiryDate < today)
            {
                return null;
            }

            if (input.ManufacturingDate is DateOnly made && input.ExpiryDate < made)
            {
                return null;
            }

            var created = new Batch
            {
                CompanyId = companyId,
                MedicineId = poLine.MedicineId,
                BatchNumber = batchNumber,
                NormalizedBatchNumber = normalized,
                ManufacturingDate = input.ManufacturingDate,
                ExpiryDate = input.ExpiryDate.Value,
                PurchasePrice = poLine.UnitCost,
                IsActive = true,
                CreatedAt = DateTime.UtcNow
            };

            db.Batches.Add(created);
            await db.SaveChangesAsync(cancellationToken);
            return created;
        }

        private void AddAudit(
            AppDbContext db,
            int companyId,
            long purchaseOrderId,
            long goodsReceiptId,
            string action,
            string details)
        {
            var user = _permissions.Context.CurrentUser;
            db.PurchaseAuditLogs.Add(new PurchaseAuditLog
            {
                CompanyId = companyId,
                PurchaseOrderId = purchaseOrderId,
                GoodsReceiptId = goodsReceiptId,
                Action = action,
                OccurredAtUtc = DateTime.UtcNow,
                ChangedByUserId = user?.UserId,
                ChangedByUsername = user?.Username ?? "system",
                Details = details.Length <= 2000 ? details : details[..2000]
            });
        }

        private static string ComputeRequestHash(GoodsReceiptRequest request)
        {
            var text = new StringBuilder();
            text.Append(request.PurchaseOrderId);

            foreach (GoodsReceiptLineRequest line in request.Lines
                         .OrderBy(l => l.PurchaseOrderLineId)
                         .ThenBy(l => l.WarehouseId))
            {
                text.Append('|')
                    .Append(line.PurchaseOrderLineId)
                    .Append(':')
                    .Append(line.WarehouseId)
                    .Append(':')
                    .Append(line.QuantityReceived)
                    .Append(':')
                    .Append(line.BatchId)
                    .Append(':')
                    .Append(TextRules.Normalize(line.BatchNumber))
                    .Append(':')
                    .Append(line.ExpiryDate?.ToString("yyyy-MM-dd") ?? string.Empty);
            }

            using SHA256 sha = SHA256.Create();
            return Convert.ToHexString(sha.ComputeHash(Encoding.UTF8.GetBytes(text.ToString())));
        }

        private static string? ValidateRequest(GoodsReceiptRequest? request)
        {
            if (request is null || request.PurchaseOrderId <= 0)
            {
                return "A purchase order is required.";
            }

            string key = TextRules.Clean(request.IdempotencyKey);
            if (key.Length == 0 || key.Length > IdempotencyKeyMaxLength)
            {
                return $"An idempotency key of at most {IdempotencyKeyMaxLength} characters is required.";
            }

            if (TextRules.Clean(request.Reference).Length > ReferenceMaxLength)
            {
                return $"Reference cannot exceed {ReferenceMaxLength} characters.";
            }

            if (TextRules.Clean(request.Notes).Length > NotesMaxLength)
            {
                return $"Notes cannot exceed {NotesMaxLength} characters.";
            }

            if (request.Lines.Count == 0)
            {
                return "At least one receipt line is required.";
            }

            if (request.Lines.Count > MaxLines)
            {
                return $"A receipt cannot contain more than {MaxLines} lines.";
            }

            foreach (GoodsReceiptLineRequest line in request.Lines)
            {
                if (line.PurchaseOrderLineId <= 0 || line.WarehouseId <= 0 || line.QuantityReceived <= 0)
                {
                    return "Every receipt line needs a purchase line, warehouse, and positive quantity.";
                }

                if (line.BatchId < 0)
                {
                    return "A valid batch is required.";
                }

                if (TextRules.Clean(line.BatchNumber).Length > BatchNumberMaxLength)
                {
                    return $"Batch number cannot exceed {BatchNumberMaxLength} characters.";
                }
            }

            return null;
        }

        private async Task RequireAccessAsync(
            AppDbContext db,
            int companyId,
            CompanyAccessLevel level,
            CancellationToken cancellationToken)
        {
            if (!await _access.HasAccessAsync(db, companyId, level, cancellationToken))
            {
                throw new InvalidOperationException(AccessDeniedMessage);
            }
        }

        private static async Task AttachDisplayFieldsAsync(
            AppDbContext db,
            IReadOnlyList<GoodsReceipt> receipts,
            CancellationToken cancellationToken)
        {
            if (receipts.Count == 0)
            {
                return;
            }

            var orderIds = receipts.Select(r => r.PurchaseOrderId).Distinct().ToList();
            var orderNumbers = await db.PurchaseOrders
                .AsNoTracking()
                .Where(o => orderIds.Contains(o.PurchaseOrderId))
                .Select(o => new { o.PurchaseOrderId, o.OrderNumber })
                .ToDictionaryAsync(o => o.PurchaseOrderId, o => o.OrderNumber, cancellationToken);

            var supplierIds = receipts.Select(r => r.SupplierId).Distinct().ToList();
            var supplierNames = await db.Suppliers
                .AsNoTracking()
                .Where(s => supplierIds.Contains(s.SupplierId))
                .Select(s => new { s.SupplierId, s.Name })
                .ToDictionaryAsync(s => s.SupplierId, s => s.Name, cancellationToken);

            var warehouseIds = receipts.Select(r => r.WarehouseId).Distinct().ToList();
            var warehouseNames = await db.Warehouses
                .AsNoTracking()
                .Where(w => warehouseIds.Contains(w.Id))
                .Select(w => new { w.Id, w.Name })
                .ToDictionaryAsync(w => w.Id, w => w.Name, cancellationToken);

            foreach (GoodsReceipt receipt in receipts)
            {
                if (orderNumbers.TryGetValue(receipt.PurchaseOrderId, out string? number))
                {
                    receipt.PurchaseOrderNumber = number;
                }

                if (supplierNames.TryGetValue(receipt.SupplierId, out string? supplier))
                {
                    receipt.SupplierName = supplier;
                }

                if (warehouseNames.TryGetValue(receipt.WarehouseId, out string? warehouse))
                {
                    receipt.WarehouseName = warehouse;
                }
            }
        }

        private sealed record ResolvedLine(
            PurchaseOrderLine PurchaseLine,
            GoodsReceiptLineRequest Input,
            int BatchId,
            byte[] RowVersion);
    }
}
