using MedicareWholesale.Wpf.Data;
using MedicareWholesale.Wpf.Models;
using Microsoft.EntityFrameworkCore;

namespace MedicareWholesale.Wpf.Services
{
    public sealed class PurchaseOrderLineRequest
    {
        public int MedicineId { get; init; }

        public int QuantityOrdered { get; init; }

        public decimal UnitCost { get; init; }
    }

    public sealed class PurchaseOrderRequest
    {
        public int SupplierId { get; init; }

        public DateTime? OrderDateUtc { get; init; }

        public DateTime? RequiredDateUtc { get; init; }

        public string Reference { get; init; } = string.Empty;

        public string Notes { get; init; } = string.Empty;

        public IReadOnlyList<PurchaseOrderLineRequest> Lines { get; init; } = Array.Empty<PurchaseOrderLineRequest>();
    }

    public sealed class PurchaseOrderLineUpdateRequest
    {
        /// <summary>Existing medicine identity; values are checked, never changed by an update.</summary>
        public int MedicineId { get; init; }

        public long PurchaseOrderLineId { get; init; }

        public byte[]? RowVersion { get; init; }

        public int QuantityOrdered { get; init; }

        public decimal UnitCost { get; init; }
    }

    public sealed class PurchaseOrderUpdateRequest
    {
        public long PurchaseOrderId { get; init; }

        public byte[]? RowVersion { get; init; }

        public DateTime? RequiredDateUtc { get; init; }

        public string Reference { get; init; } = string.Empty;

        public string Notes { get; init; } = string.Empty;

        public IReadOnlyList<PurchaseOrderLineUpdateRequest> Lines { get; init; } = Array.Empty<PurchaseOrderLineUpdateRequest>();
    }

    public sealed class PurchaseOrderFilter
    {
        public string? OrderNumber { get; init; }

        public int? SupplierId { get; init; }

        public PurchaseOrderStatus? Status { get; init; }

        public DateTime? FromUtc { get; init; }

        public DateTime? ToUtc { get; init; }
    }

    /// <summary>
    /// Purchase order write boundary. Only draft orders can be edited. Suppliers are selected
    /// from the active company, and all monetary values are decimal(18,2). No balance field is
    /// accepted from a request; received amounts are derived only from posted goods receipts.
    /// </summary>
    public sealed class PurchaseOrderService
    {
        private const string ViewPermission = "purchases.view";
        private const string CreatePermission = "purchases.create";
        private const string EditPermission = "purchases.edit";
        private const string ApprovePermission = "purchases.approve";
        private const string CancelPermission = "purchases.cancel";

        private const int ReferenceMaxLength = 200;
        private const int NotesMaxLength = 1000;
        private const int MaxLines = 200;

        private const string AccessDeniedMessage = "You do not have access to this company.";
        private const string ConcurrencyMessage =
            "This purchase order was changed by another user. Reload it and try again.";
        private const string MissingRowVersionMessage =
            "This purchase order is missing its concurrency token. Reload it and try again.";
        private const string DatabaseSaveMessage =
            "The purchase order could not be saved because the database rejected the change.";

        private readonly PermissionService _permissions;
        private readonly CompanyAccessService _access;
        private readonly IPurchaseNumberAllocator _allocator;
        private readonly Func<AppDbContext> _contextFactory;

        public PurchaseOrderService(
            PermissionService permissions,
            CompanyAccessService access,
            IPurchaseNumberAllocator? allocator = null,
            Func<AppDbContext>? contextFactory = null)
        {
            _permissions = permissions ?? throw new ArgumentNullException(nameof(permissions));
            _access = access ?? throw new ArgumentNullException(nameof(access));
            _allocator = allocator ?? new SqlPurchaseNumberAllocator();
            _contextFactory = contextFactory ?? (() => new AppDbContext());
        }

        public async Task<List<PurchaseOrder>> SearchAsync(
            int companyId,
            PurchaseOrderFilter? filter = null,
            CancellationToken cancellationToken = default)
        {
            _permissions.EnsurePermission(ViewPermission);

            using var db = _contextFactory();
            await RequireAccessAsync(db, companyId, CompanyAccessLevel.View, cancellationToken);

            IQueryable<PurchaseOrder> query = db.PurchaseOrders
                .AsNoTracking()
                .Include(o => o.Lines)
                .Where(o => o.CompanyId == companyId);

            filter ??= new PurchaseOrderFilter();
            string number = TextRules.Clean(filter.OrderNumber);
            if (number.Length > 0)
            {
                query = query.Where(o => o.OrderNumber.Contains(number));
            }

            if (filter.SupplierId is int supplierId)
            {
                query = query.Where(o => o.SupplierId == supplierId);
            }

            if (filter.Status is PurchaseOrderStatus status)
            {
                query = query.Where(o => o.Status == status);
            }

            if (filter.FromUtc is DateTime from)
            {
                query = query.Where(o => o.OrderDateUtc >= from.ToUniversalTime());
            }

            if (filter.ToUtc is DateTime to)
            {
                query = query.Where(o => o.OrderDateUtc < to.ToUniversalTime().Date.AddDays(1));
            }

            List<PurchaseOrder> orders = await query
                .OrderByDescending(o => o.OrderDateUtc)
                .ThenByDescending(o => o.PurchaseOrderId)
                .Take(500)
                .ToListAsync(cancellationToken);

            await AttachSupplierNamesAsync(db, orders, cancellationToken);
            return orders;
        }

        public async Task<PurchaseOrder?> GetByIdAsync(
            int companyId,
            long purchaseOrderId,
            CancellationToken cancellationToken = default)
        {
            _permissions.EnsurePermission(ViewPermission);

            using var db = _contextFactory();
            await RequireAccessAsync(db, companyId, CompanyAccessLevel.View, cancellationToken);

            PurchaseOrder? order = await db.PurchaseOrders
                .AsNoTracking()
                .Include(o => o.Lines)
                .SingleOrDefaultAsync(
                    o => o.CompanyId == companyId && o.PurchaseOrderId == purchaseOrderId,
                    cancellationToken);

            if (order is not null)
            {
                await AttachSupplierNamesAsync(db, new[] { order }, cancellationToken);
            }

            return order;
        }

        public async Task<ServiceResult<PurchaseOrder>> CreateAsync(
            int companyId,
            PurchaseOrderRequest request,
            CancellationToken cancellationToken = default)
        {
            _permissions.EnsurePermission(CreatePermission);

            string? validation = ValidateNewRequest(request);
            if (validation is not null)
            {
                return ServiceResult<PurchaseOrder>.Fail(validation);
            }

            try
            {
                using var db = _contextFactory();
                await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

                if (!await _access.HasAccessAsync(db, companyId, CompanyAccessLevel.Create, cancellationToken))
                {
                    return ServiceResult<PurchaseOrder>.Fail(AccessDeniedMessage);
                }

                Supplier? supplier = await db.Suppliers
                    .AsNoTracking()
                    .SingleOrDefaultAsync(
                        s => s.CompanyId == companyId && s.SupplierId == request!.SupplierId,
                        cancellationToken);

                if (supplier is null || !supplier.IsActive)
                {
                    return ServiceResult<PurchaseOrder>.Fail("Select an active supplier for this company.");
                }

                string? medicineError = await ValidateMedicinesAsync(
                    db, companyId, request!.Lines.Select(l => l.MedicineId).Distinct().ToList(), cancellationToken);
                if (medicineError is not null)
                {
                    return ServiceResult<PurchaseOrder>.Fail(medicineError);
                }

                DateTime orderDate = request.OrderDateUtc?.ToUniversalTime() ?? DateTime.UtcNow;
                string number = await _allocator.AllocateAsync(
                    db, companyId, PurchaseDocumentType.PurchaseOrder, orderDate, cancellationToken);

                var order = new PurchaseOrder
                {
                    CompanyId = companyId,
                    SupplierId = supplier.SupplierId,
                    OrderNumber = number,
                    Status = PurchaseOrderStatus.Draft,
                    OrderDateUtc = orderDate,
                    RequiredDateUtc = request.RequiredDateUtc?.ToUniversalTime(),
                    Reference = TextRules.CleanOrNull(request.Reference),
                    Notes = TextRules.CleanOrNull(request.Notes),
                    TotalAmount = request.Lines.Sum(l => l.QuantityOrdered * l.UnitCost),
                    ReceivedAmount = 0m,
                    CreatedByUserId = _access.CurrentUserId,
                    CreatedAtUtc = DateTime.UtcNow
                };

                int lineNumber = 1;
                foreach (PurchaseOrderLineRequest line in request.Lines)
                {
                    order.Lines.Add(new PurchaseOrderLine
                    {
                        CompanyId = companyId,
                        LineNumber = lineNumber++,
                        MedicineId = line.MedicineId,
                        QuantityOrdered = line.QuantityOrdered,
                        QuantityReceived = 0,
                        UnitCost = line.UnitCost,
                        LineTotal = line.QuantityOrdered * line.UnitCost
                    });
                }

                db.PurchaseOrders.Add(order);
                await db.SaveChangesAsync(cancellationToken);

                AddAudit(db, companyId, order.PurchaseOrderId, null, "Created",
                    $"Created purchase order '{order.OrderNumber}' for supplier '{supplier.Name}'.");
                await db.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);

                order.SupplierName = supplier.Name;
                return ServiceResult<PurchaseOrder>.Ok("Purchase order created.", order);
            }
            catch (DbUpdateConcurrencyException)
            {
                return ServiceResult<PurchaseOrder>.Fail(ConcurrencyMessage);
            }
            catch (DbUpdateException ex) when (PartnerValidation.IsUniqueViolation(ex))
            {
                return ServiceResult<PurchaseOrder>.Fail("A duplicate purchase order number was detected. Retry once.");
            }
            catch (DbUpdateException)
            {
                return ServiceResult<PurchaseOrder>.Fail(DatabaseSaveMessage);
            }
        }

        public async Task<ServiceResult<PurchaseOrder>> UpdateAsync(
            int companyId,
            PurchaseOrderUpdateRequest request,
            CancellationToken cancellationToken = default)
        {
            _permissions.EnsurePermission(EditPermission);

            string? validation = ValidateUpdateRequest(request);
            if (validation is not null)
            {
                return ServiceResult<PurchaseOrder>.Fail(validation);
            }

            try
            {
                using var db = _contextFactory();
                await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

                if (!await _access.HasAccessAsync(db, companyId, CompanyAccessLevel.Edit, cancellationToken))
                {
                    return ServiceResult<PurchaseOrder>.Fail(AccessDeniedMessage);
                }

                PurchaseOrder? order = await db.PurchaseOrders
                    .Include(o => o.Lines)
                    .SingleOrDefaultAsync(
                        o => o.CompanyId == companyId && o.PurchaseOrderId == request!.PurchaseOrderId,
                        cancellationToken);

                if (order is null)
                {
                    return ServiceResult<PurchaseOrder>.Fail("Purchase order not found.");
                }

                if (order.Status != PurchaseOrderStatus.Draft)
                {
                    return ServiceResult<PurchaseOrder>.Fail("Only draft purchase orders can be edited.");
                }

                db.Entry(order).Property(o => o.RowVersion).OriginalValue = request.RowVersion!;

                string? medicineError = await ValidateMedicinesAsync(
                    db,
                    companyId,
                    request.Lines.Select(l => l.MedicineId).Distinct().ToList(),
                    cancellationToken);
                if (medicineError is not null)
                {
                    return ServiceResult<PurchaseOrder>.Fail(medicineError);
                }

                foreach (PurchaseOrderLineUpdateRequest input in request.Lines)
                {
                    PurchaseOrderLine? line = order.Lines
                        .SingleOrDefault(l => l.PurchaseOrderLineId == input.PurchaseOrderLineId);

                    if (line is null)
                    {
                        return ServiceResult<PurchaseOrder>.Fail("A purchase order line was changed. Reload the order.");
                    }

                    if (input.QuantityOrdered < line.QuantityReceived)
                    {
                        return ServiceResult<PurchaseOrder>.Fail(
                            "Ordered quantity cannot be less than the quantity already received.");
                    }

                    db.Entry(line).Property(l => l.RowVersion).OriginalValue = input.RowVersion!;
                    line.QuantityOrdered = input.QuantityOrdered;
                    line.UnitCost = input.UnitCost;
                    line.LineTotal = input.QuantityOrdered * input.UnitCost;
                }

                if (request.Lines.Count != order.Lines.Count)
                {
                    return ServiceResult<PurchaseOrder>.Fail("Purchase order lines cannot be added or removed after creation.");
                }

                order.RequiredDateUtc = request.RequiredDateUtc?.ToUniversalTime();
                order.Reference = TextRules.CleanOrNull(request.Reference);
                order.Notes = TextRules.CleanOrNull(request.Notes);
                order.TotalAmount = order.Lines.Sum(l => l.LineTotal);

                AddAudit(db, companyId, order.PurchaseOrderId, null, "Updated",
                    $"Updated draft purchase order '{order.OrderNumber}'.");
                await db.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);

                return ServiceResult<PurchaseOrder>.Ok("Purchase order updated.", order);
            }
            catch (DbUpdateConcurrencyException)
            {
                return ServiceResult<PurchaseOrder>.Fail(ConcurrencyMessage);
            }
            catch (DbUpdateException)
            {
                return ServiceResult<PurchaseOrder>.Fail(DatabaseSaveMessage);
            }
        }

        public async Task<ServiceResult<PurchaseOrder>> ApproveAsync(
            int companyId,
            long purchaseOrderId,
            byte[]? rowVersion,
            CancellationToken cancellationToken = default)
        {
            _permissions.EnsurePermission(ApprovePermission);

            if (purchaseOrderId <= 0)
            {
                return ServiceResult<PurchaseOrder>.Fail("A valid purchase order is required.");
            }

            if (rowVersion is not { Length: > 0 })
            {
                return ServiceResult<PurchaseOrder>.Fail(MissingRowVersionMessage);
            }

            try
            {
                using var db = _contextFactory();
                await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

                if (!await _access.HasAccessAsync(db, companyId, CompanyAccessLevel.Edit, cancellationToken))
                {
                    return ServiceResult<PurchaseOrder>.Fail(AccessDeniedMessage);
                }

                PurchaseOrder? order = await db.PurchaseOrders
                    .SingleOrDefaultAsync(
                        o => o.CompanyId == companyId && o.PurchaseOrderId == purchaseOrderId,
                        cancellationToken);

                if (order is null)
                {
                    return ServiceResult<PurchaseOrder>.Fail("Purchase order not found.");
                }

                if (order.Status != PurchaseOrderStatus.Draft)
                {
                    return ServiceResult<PurchaseOrder>.Fail("Only draft purchase orders can be approved.");
                }

                db.Entry(order).Property(o => o.RowVersion).OriginalValue = rowVersion;
                order.Status = PurchaseOrderStatus.Approved;
                order.ApprovedByUserId = _access.CurrentUserId;
                order.ApprovedAtUtc = DateTime.UtcNow;

                AddAudit(db, companyId, order.PurchaseOrderId, null, "Approved",
                    $"Approved purchase order '{order.OrderNumber}'.");
                await db.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);

                return ServiceResult<PurchaseOrder>.Ok("Purchase order approved.", order);
            }
            catch (DbUpdateConcurrencyException)
            {
                return ServiceResult<PurchaseOrder>.Fail(ConcurrencyMessage);
            }
            catch (DbUpdateException)
            {
                return ServiceResult<PurchaseOrder>.Fail(DatabaseSaveMessage);
            }
        }

        public async Task<ServiceResult<PurchaseOrder>> CancelAsync(
            int companyId,
            long purchaseOrderId,
            byte[]? rowVersion,
            string reason,
            CancellationToken cancellationToken = default)
        {
            _permissions.EnsurePermission(CancelPermission);

            if (purchaseOrderId <= 0)
            {
                return ServiceResult<PurchaseOrder>.Fail("A valid purchase order is required.");
            }

            if (rowVersion is not { Length: > 0 })
            {
                return ServiceResult<PurchaseOrder>.Fail(MissingRowVersionMessage);
            }

            string cleanReason = TextRules.Clean(reason);
            if (cleanReason.Length == 0)
            {
                return ServiceResult<PurchaseOrder>.Fail("A cancellation reason is required.");
            }

            if (cleanReason.Length > NotesMaxLength)
            {
                return ServiceResult<PurchaseOrder>.Fail($"Cancellation reason cannot exceed {NotesMaxLength} characters.");
            }

            try
            {
                using var db = _contextFactory();
                await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

                if (!await _access.HasAccessAsync(db, companyId, CompanyAccessLevel.Edit, cancellationToken))
                {
                    return ServiceResult<PurchaseOrder>.Fail(AccessDeniedMessage);
                }

                PurchaseOrder? order = await db.PurchaseOrders
                    .SingleOrDefaultAsync(
                        o => o.CompanyId == companyId && o.PurchaseOrderId == purchaseOrderId,
                        cancellationToken);

                if (order is null)
                {
                    return ServiceResult<PurchaseOrder>.Fail("Purchase order not found.");
                }

                if (order.Status is not (PurchaseOrderStatus.Draft or PurchaseOrderStatus.Approved))
                {
                    return ServiceResult<PurchaseOrder>.Fail("This purchase order can no longer be cancelled.");
                }

                if (await db.GoodsReceipts.AnyAsync(
                        r => r.CompanyId == companyId && r.PurchaseOrderId == purchaseOrderId,
                        cancellationToken))
                {
                    return ServiceResult<PurchaseOrder>.Fail(
                        "This purchase order has goods receipts and cannot be cancelled.");
                }

                db.Entry(order).Property(o => o.RowVersion).OriginalValue = rowVersion;
                order.Status = PurchaseOrderStatus.Cancelled;
                order.CancelledByUserId = _access.CurrentUserId;
                order.CancelledAtUtc = DateTime.UtcNow;
                order.CancellationReason = cleanReason;

                AddAudit(db, companyId, order.PurchaseOrderId, null, "Cancelled",
                    $"Cancelled purchase order '{order.OrderNumber}'. Reason: {cleanReason}");
                await db.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);

                return ServiceResult<PurchaseOrder>.Ok("Purchase order cancelled.", order);
            }
            catch (DbUpdateConcurrencyException)
            {
                return ServiceResult<PurchaseOrder>.Fail(ConcurrencyMessage);
            }
            catch (DbUpdateException)
            {
                return ServiceResult<PurchaseOrder>.Fail(DatabaseSaveMessage);
            }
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

        private static async Task<string?> ValidateMedicinesAsync(
            AppDbContext db,
            int companyId,
            IReadOnlyList<int> medicineIds,
            CancellationToken cancellationToken)
        {
            if (medicineIds.Count == 0)
            {
                return "At least one purchase line is required.";
            }

            int activeCount = await db.Medicines.CountAsync(
                m => m.CompanyId == companyId && m.IsActive && medicineIds.Contains(m.MedicineId),
                cancellationToken);

            return activeCount == medicineIds.Count
                ? null
                : "Every purchase line must use an active medicine from the active company.";
        }

        private static string? ValidateNewRequest(PurchaseOrderRequest? request)
        {
            if (request is null)
            {
                return "Purchase order details are required.";
            }

            if (request.SupplierId <= 0)
            {
                return "Select a supplier.";
            }

            if (TextRules.Clean(request.Reference).Length > ReferenceMaxLength)
            {
                return $"Reference cannot exceed {ReferenceMaxLength} characters.";
            }

            if (TextRules.Clean(request.Notes).Length > NotesMaxLength)
            {
                return $"Notes cannot exceed {NotesMaxLength} characters.";
            }

            if (request.RequiredDateUtc is DateTime required &&
                required.ToUniversalTime() < (request.OrderDateUtc?.ToUniversalTime() ?? DateTime.UtcNow).Date)
            {
                return "Required date cannot be before the order date.";
            }

            return ValidateLines(request.Lines, l => l.MedicineId, l => l.QuantityOrdered, l => l.UnitCost);
        }

        private static string? ValidateUpdateRequest(PurchaseOrderUpdateRequest? request)
        {
            if (request is null || request.PurchaseOrderId <= 0)
            {
                return "A valid purchase order is required.";
            }

            if (request.RowVersion is not { Length: > 0 })
            {
                return MissingRowVersionMessage;
            }

            if (TextRules.Clean(request.Reference).Length > ReferenceMaxLength)
            {
                return $"Reference cannot exceed {ReferenceMaxLength} characters.";
            }

            if (TextRules.Clean(request.Notes).Length > NotesMaxLength)
            {
                return $"Notes cannot exceed {NotesMaxLength} characters.";
            }

            if (request.Lines.Any(l => l.RowVersion is not { Length: > 0 }))
            {
                return "A purchase order line is missing its concurrency token. Reload the order.";
            }

            return ValidateLines(request.Lines, l => l.MedicineId, l => l.QuantityOrdered, l => l.UnitCost);
        }

        private static string? ValidateLines<T>(
            IReadOnlyList<T> lines,
            Func<T, int> medicineSelector,
            Func<T, int> quantitySelector,
            Func<T, decimal> costSelector)
        {
            if (lines.Count == 0)
            {
                return "At least one purchase line is required.";
            }

            if (lines.Count > MaxLines)
            {
                return $"A purchase order cannot contain more than {MaxLines} lines.";
            }

            var medicineIds = new HashSet<int>();
            foreach (T line in lines)
            {
                if (medicineSelector(line) <= 0)
                {
                    return "Every line requires a medicine.";
                }

                if (!medicineIds.Add(medicineSelector(line)))
                {
                    return "A medicine cannot appear more than once on a purchase order.";
                }

                if (quantitySelector(line) <= 0)
                {
                    return "Every line quantity must be greater than zero.";
                }

                if (!PartnerValidation.IsValidMoney(costSelector(line)))
                {
                    return "Unit cost cannot be negative or have more than two decimal places.";
                }
            }

            return null;
        }

        private void AddAudit(
            AppDbContext db,
            int companyId,
            long purchaseOrderId,
            long? goodsReceiptId,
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

        private static async Task AttachSupplierNamesAsync(
            AppDbContext db,
            IEnumerable<PurchaseOrder> orders,
            CancellationToken cancellationToken)
        {
            var rows = orders.ToList();
            if (rows.Count == 0)
            {
                return;
            }

            var supplierIds = rows.Select(o => o.SupplierId).Distinct().ToList();
            var names = await db.Suppliers
                .AsNoTracking()
                .Where(s => supplierIds.Contains(s.SupplierId))
                .Select(s => new { s.SupplierId, s.Name })
                .ToDictionaryAsync(s => s.SupplierId, s => s.Name, cancellationToken);

            foreach (PurchaseOrder order in rows)
            {
                if (names.TryGetValue(order.SupplierId, out string? name))
                {
                    order.SupplierName = name;
                }
            }
        }
    }
}
