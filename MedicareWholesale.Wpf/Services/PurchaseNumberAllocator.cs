using MedicareWholesale.Wpf.Data;
using MedicareWholesale.Wpf.Models;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using System.Data;

namespace MedicareWholesale.Wpf.Services
{
    /// <summary>
    /// Allocates unique per-company, per-day purchase document numbers. The production
    /// allocator locks a counter row inside the caller's database transaction; tests inject a
    /// deterministic allocator without changing service logic.
    /// </summary>
    public interface IPurchaseNumberAllocator
    {
        Task<string> AllocateAsync(
            AppDbContext db,
            int companyId,
            PurchaseDocumentType documentType,
            DateTime documentDateUtc,
            CancellationToken cancellationToken = default);
    }

    public sealed class SqlPurchaseNumberAllocator : IPurchaseNumberAllocator
    {
        public async Task<string> AllocateAsync(
            AppDbContext db,
            int companyId,
            PurchaseDocumentType documentType,
            DateTime documentDateUtc,
            CancellationToken cancellationToken = default)
        {
            string dateKey = documentDateUtc.ToUniversalTime().ToString("yyyyMMdd");
            var transaction = db.Database.CurrentTransaction;

            if (transaction is null || db.Database.GetDbConnection() is not SqlConnection connection)
            {
                throw new InvalidOperationException(
                    "Purchase document numbers must be allocated inside a SQL Server document transaction.");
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

                SqlTransactionNumberAllocator.EnsureAuthorizedDatabase(reader.GetString(0), reader.GetString(1));
            }

            await using SqlCommand command = connection.CreateCommand();
            command.Transaction = (SqlTransaction)transaction.GetDbTransaction();
            command.CommandText = @"
SET NOCOUNT ON;
IF NOT EXISTS (SELECT 1 FROM dbo.PurchaseDocumentCounters WITH (UPDLOCK, HOLDLOCK)
               WHERE CompanyId = @CompanyId AND DocumentType = @DocumentType AND DateKey = @DateKey)
BEGIN
    INSERT INTO dbo.PurchaseDocumentCounters (CompanyId, DocumentType, DateKey, NextValue)
    VALUES (@CompanyId, @DocumentType, @DateKey, 1);
END;

UPDATE dbo.PurchaseDocumentCounters WITH (UPDLOCK, HOLDLOCK)
SET NextValue = NextValue + 1
OUTPUT INSERTED.NextValue
WHERE CompanyId = @CompanyId AND DocumentType = @DocumentType AND DateKey = @DateKey;";

            command.Parameters.AddWithValue("@CompanyId", companyId);
            command.Parameters.AddWithValue("@DocumentType", (int)documentType);
            command.Parameters.AddWithValue("@DateKey", dateKey);

            object? value = await command.ExecuteScalarAsync(cancellationToken);
            if (value is null)
            {
                throw new InvalidOperationException("A purchase document number could not be allocated.");
            }

            int sequence = Convert.ToInt32(value);
            string prefix = documentType == PurchaseDocumentType.PurchaseOrder ? "PO" : "GRN";
            return $"{prefix}-{dateKey}-{companyId:D3}-{sequence:D7}";
        }
    }
}
