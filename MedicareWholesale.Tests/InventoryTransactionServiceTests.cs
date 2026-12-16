using MedicareWholesale.Tests;
using Xunit;
using MedicareWholesale.Wpf.Models;
using MedicareWholesale.Wpf.Services;

namespace MedicareWholesale.Tests
{
    public sealed class InventoryTransactionServiceTests
    {
        [Fact]
        public async Task OpeningStock_PostsHeaderAndLineWithoutTouchingExistingStock()
        {
            using var harness = new InventoryTestHarness();
            var service = harness.CreateService();

            var result = await service.PostAsync(1, new InventoryPostingRequest
            {
                TransactionType = InventoryTransactionType.OpeningStock,
                Reference = "OPEN-1",
                Lines = new[]
                {
                    new InventoryPostingLineRequest
                    {
                        WarehouseId = 2,
                        MedicineId = 1,
                        BatchId = 1,
                        Quantity = 25,
                        UnitCost = 7.25m
                    }
                }
            });

            Assert.True(result.Success, result.Message);
            Assert.Equal(1, harness.CountTransactions());

            InventoryStock original = harness.GetStock(1);
            InventoryStock created = harness.GetStock(2);
            Assert.Equal(10, original.Quantity);
            Assert.Equal(25, created.Quantity);

            InventoryTransaction? transaction = await service.GetTransactionDetailAsync(
                1, result.Value!.TransactionId);
            Assert.NotNull(transaction);
            var line = Assert.Single(transaction.Lines);
            Assert.Equal(InventoryMovementDirection.In, line.Direction);
            Assert.Equal(0, line.QuantityBefore);
            Assert.Equal(25, line.QuantityAfter);
            Assert.Equal(7.25m, line.UnitCost);
        }

        [Fact]
        public async Task StockIn_UsesCurrentRowVersionAndRecordsBeforeAfterBalances()
        {
            using var harness = new InventoryTestHarness();
            var service = harness.CreateService();

            var result = await service.PostAsync(1, new InventoryPostingRequest
            {
                TransactionType = InventoryTransactionType.StockIn,
                Reference = "PO-100",
                Lines = new[]
                {
                    new InventoryPostingLineRequest
                    {
                        WarehouseId = 1,
                        MedicineId = 1,
                        BatchId = 1,
                        Quantity = 5,
                        UnitCost = 5.50m,
                        RowVersion = harness.GetStockRowVersion()
                    }
                }
            });

            Assert.True(result.Success, result.Message);
            Assert.Equal(15, harness.GetStock().Quantity);

            var transaction = await service.GetTransactionDetailAsync(
                1, result.Value!.TransactionId);
            Assert.NotNull(transaction);
            var line = Assert.Single(transaction.Lines);
            Assert.Equal(10, line.QuantityBefore);
            Assert.Equal(15, line.QuantityAfter);
            Assert.Equal(3, line.ReservedQuantityBefore);
        }

        [Fact]
        public async Task StockOut_CannotMoveReservedQuantity()
        {
            using var harness = new InventoryTestHarness();
            var service = harness.CreateService();

            ServiceResult<InventoryPostingResult> result = await service.PostAsync(1,
                new InventoryPostingRequest
                {
                    TransactionType = InventoryTransactionType.StockOut,
                    Reference = "SO-100",
                    Reason = "Damaged goods",
                    Lines = new[]
                    {
                        new InventoryPostingLineRequest
                        {
                            WarehouseId = 1,
                            MedicineId = 1,
                            BatchId = 1,
                            Quantity = 8,
                            RowVersion = harness.GetStockRowVersion()
                        }
                    }
                });

            Assert.False(result.Success);
            Assert.Contains("Reserved stock", result.Message);
            Assert.Equal(10, harness.GetStock().Quantity);
            Assert.Equal(0, harness.CountTransactions());
        }

        [Fact]
        public async Task StockOut_RecordsOutMovementAndKeepsReservedQuantity()
        {
            using var harness = new InventoryTestHarness();
            var service = harness.CreateService();

            var result = await service.PostAsync(1, new InventoryPostingRequest
            {
                TransactionType = InventoryTransactionType.StockOut,
                Reference = "SO-101",
                Reason = "Sale",
                Lines = new[]
                {
                    new InventoryPostingLineRequest
                    {
                        WarehouseId = 1,
                        MedicineId = 1,
                        BatchId = 1,
                        Quantity = 7,
                        RowVersion = harness.GetStockRowVersion()
                    }
                }
            });

            Assert.True(result.Success, result.Message);
            InventoryStock stock = harness.GetStock();
            Assert.Equal(3, stock.Quantity);
            Assert.Equal(3, stock.ReservedQuantity);
            Assert.Equal(0, stock.AvailableQuantity);

            var transaction = await service.GetTransactionDetailAsync(
                1, result.Value!.TransactionId);
            Assert.NotNull(transaction);
            var line = Assert.Single(transaction.Lines);
            Assert.Equal(InventoryMovementDirection.Out, line.Direction);
            Assert.Equal(10, line.QuantityBefore);
            Assert.Equal(3, line.QuantityAfter);
        }

        [Fact]
        public async Task Transfer_PostsTwoMovementLinesAndMovesBothBalancesAtomically()
        {
            using var harness = new InventoryTestHarness();
            var service = harness.CreateService();

            var result = await service.PostAsync(1, new InventoryPostingRequest
            {
                TransactionType = InventoryTransactionType.Transfer,
                Reference = "TR-100",
                Lines = new[]
                {
                    new InventoryPostingLineRequest
                    {
                        WarehouseId = 1,
                        MedicineId = 1,
                        BatchId = 1,
                        DestinationWarehouseId = 2,
                        Quantity = 4,
                        RowVersion = harness.GetStockRowVersion()
                    }
                }
            });

            Assert.True(result.Success, result.Message);
            Assert.Equal(6, harness.GetStock(1).Quantity);
            Assert.Equal(4, harness.GetStock(2).Quantity);

            var transaction = await service.GetTransactionDetailAsync(
                1, result.Value!.TransactionId);
            Assert.NotNull(transaction);
            Assert.Equal(2, transaction.Lines.Count);
            Assert.Equal(1, transaction.Lines.First(l => l.Direction == InventoryMovementDirection.Out).LineNumber);
            Assert.Equal(2, transaction.Lines.First(l => l.Direction == InventoryMovementDirection.In).LineNumber);
        }

        [Fact]
        public async Task Adjustment_RequiresAdjustmentPermission()
        {
            using var harness = new InventoryTestHarness();
            var service = harness.CreateService(new[]
            {
                "inventory.view",
                "inventory.transactions.view",
                "inventory.transactions.post"
            });

            await Assert.ThrowsAsync<InvalidOperationException>(() => service.PostAsync(1,
                new InventoryPostingRequest
                {
                    TransactionType = InventoryTransactionType.Adjustment,
                    Reason = "Cycle count",
                    Lines = new[]
                    {
                        new InventoryPostingLineRequest
                        {
                            WarehouseId = 1,
                            MedicineId = 1,
                            BatchId = 1,
                            Direction = InventoryMovementDirection.In,
                            Quantity = 1,
                            RowVersion = harness.GetStockRowVersion()
                        }
                    }
                }));

            Assert.Equal(10, harness.GetStock().Quantity);
            Assert.Equal(0, harness.CountTransactions());
        }

        [Fact]
        public async Task Reversal_CreatesNewDocumentAndDoesNotEditOriginal()
        {
            using var harness = new InventoryTestHarness();
            var service = harness.CreateService();

            var originalPost = await service.PostAsync(1, new InventoryPostingRequest
            {
                TransactionType = InventoryTransactionType.StockIn,
                Reference = "PO-200",
                Lines = new[]
                {
                    new InventoryPostingLineRequest
                    {
                        WarehouseId = 1,
                        MedicineId = 1,
                        BatchId = 1,
                        Quantity = 5,
                        RowVersion = harness.GetStockRowVersion()
                    }
                }
            });

            Assert.True(originalPost.Success, originalPost.Message);
            var original = await service.GetTransactionDetailAsync(
                1, originalPost.Value!.TransactionId);
            Assert.NotNull(original);
            string originalNumber = original.TransactionNumber;
            int originalLineCount = original.Lines.Count;

            var reversal = await service.PostAsync(1, new InventoryPostingRequest
            {
                TransactionType = InventoryTransactionType.Reversal,
                Reason = "Receipt was entered twice",
                ReversalOfTransactionId = original.Id,
                Lines = original.Lines.Select(l => new InventoryPostingLineRequest
                {
                    WarehouseId = l.WarehouseId,
                    MedicineId = l.MedicineId,
                    BatchId = l.BatchId,
                    Quantity = l.Quantity,
                    RowVersion = harness.GetStockRowVersion()
                }).ToList()
            });

            Assert.True(reversal.Success, reversal.Message);
            Assert.Equal(2, harness.CountTransactions());
            Assert.Equal(10, harness.GetStock().Quantity);

            var reversalDocument = await service.GetTransactionDetailAsync(
                1, reversal.Value!.TransactionId);
            Assert.NotNull(reversalDocument);
            Assert.Equal(original.Id, reversalDocument.ReversalOfTransactionId);
            Assert.Equal(1, harness.GetStock().Id);

            var unchanged = await service.GetTransactionDetailAsync(1, original.Id);
            Assert.NotNull(unchanged);
            Assert.Equal(originalNumber, unchanged.TransactionNumber);
            Assert.Equal(originalLineCount, unchanged.Lines.Count);
            Assert.All(unchanged.Lines, l => Assert.Equal(InventoryMovementDirection.In, l.Direction));
            Assert.True(unchanged.HasReversal);
        }

        [Fact]
        public async Task StaleRowVersion_IsRejectedWithoutChangingStock()
        {
            using var harness = new InventoryTestHarness();
            var service = harness.CreateService();

            var result = await service.PostAsync(1, new InventoryPostingRequest
            {
                TransactionType = InventoryTransactionType.StockIn,
                Reference = "STALE",
                Lines = new[]
                {
                    new InventoryPostingLineRequest
                    {
                        WarehouseId = 1,
                        MedicineId = 1,
                        BatchId = 1,
                        Quantity = 1,
                        RowVersion = new byte[] { 99, 99, 99, 99, 99, 99, 99, 99 }
                    }
                }
            });

            Assert.False(result.Success);
            Assert.Contains("changed while this transaction was open", result.Message);
            Assert.Equal(10, harness.GetStock().Quantity);
            Assert.Equal(0, harness.CountTransactions());
        }

        [Fact]
        public async Task OpeningStock_RejectsExistingWarehouseBatchPair()
        {
            using var harness = new InventoryTestHarness();
            var service = harness.CreateService();

            var result = await service.PostAsync(1, new InventoryPostingRequest
            {
                TransactionType = InventoryTransactionType.OpeningStock,
                Lines = new[]
                {
                    new InventoryPostingLineRequest
                    {
                        WarehouseId = 1,
                        MedicineId = 1,
                        BatchId = 1,
                        Quantity = 100,
                        RowVersion = harness.GetStockRowVersion()
                    }
                }
            });

            Assert.False(result.Success);
            Assert.Contains("Opening stock already exists", result.Message);
            Assert.Equal(10, harness.GetStock().Quantity);
            Assert.Equal(0, harness.CountTransactions());
        }

        [Fact]
        public async Task HistoryQueries_RejectCompaniesOutsideTheAuthorizedSnapshot()
        {
            using var harness = new InventoryTestHarness();
            var service = harness.CreateService();

            await Assert.ThrowsAsync<InvalidOperationException>(
                () => service.GetTransactionsAsync(2, new InventoryTransactionFilter()));
        }

        [Fact]
        public void SqlAllocator_AcceptsAuthorizedRehearsalIdentity()
        {
            SqlTransactionNumberAllocator.EnsureAuthorizedDatabase(
                @"DESKTOP-M57J4EO\SQLEXPRESS",
                "MedicareWholesaleDB_Phase3A_Rehearsal");
        }

        [Fact]
        public void SqlAllocator_RejectsProtectedOrWrongServerIdentity()
        {
            Assert.Throws<InvalidOperationException>(() =>
                SqlTransactionNumberAllocator.EnsureAuthorizedDatabase(
                    @"DESKTOP-M57J4EO\SQLEXPRESS",
                    "MedicareWholesaleDB"));

            Assert.Throws<InvalidOperationException>(() =>
                SqlTransactionNumberAllocator.EnsureAuthorizedDatabase(
                    @"OTHER-SERVER\SQLEXPRESS",
                    "MedicareWholesaleDB_Phase3A_Rehearsal"));
        }
    }
}
