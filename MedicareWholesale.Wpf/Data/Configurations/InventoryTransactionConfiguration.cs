using MedicareWholesale.Wpf.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MedicareWholesale.Wpf.Data.Configurations
{
    public class InventoryTransactionConfiguration : IEntityTypeConfiguration<InventoryTransaction>
    {
        public void Configure(EntityTypeBuilder<InventoryTransaction> builder)
        {
            builder.ToTable("InventoryTransactions", "dbo", t =>
            {
                t.HasCheckConstraint("CK_InventoryTransactions_Number_NotEmpty", "LEN(LTRIM(RTRIM([TransactionNumber]))) > 0");
                t.HasCheckConstraint("CK_InventoryTransactions_Type_Range", "[TransactionType] BETWEEN 0 AND 5");
                t.HasCheckConstraint("CK_InventoryTransactions_Status_Range", "[Status] BETWEEN 0 AND 2");
                t.HasCheckConstraint(
                    "CK_InventoryTransactions_PostedAudit",
                    "[Status] <> 1 OR ([PostedByUserId] IS NOT NULL AND [PostedAtUtc] IS NOT NULL)");
            });

            builder.HasKey(x => x.Id);
            builder.Property(x => x.Id).HasColumnName("Id").UseIdentityColumn();

            builder.Property(x => x.CompanyId).HasColumnName("CompanyId").HasColumnType("int").IsRequired();

            builder.Property(x => x.TransactionNumber)
                .HasColumnName("TransactionNumber")
                .HasColumnType("nvarchar(60)")
                .HasMaxLength(60)
                .IsRequired();

            builder.Property(x => x.TransactionType).HasColumnName("TransactionType").HasColumnType("int").IsRequired();
            builder.Property(x => x.Status).HasColumnName("Status").HasColumnType("int").IsRequired();

            builder.Property(x => x.TransactionDateUtc)
                .HasColumnName("TransactionDateUtc")
                .HasColumnType("datetime2(3)")
                .IsRequired();

            builder.Property(x => x.Reference)
                .HasColumnName("Reference")
                .HasColumnType("nvarchar(200)")
                .HasMaxLength(200)
                .IsRequired(false);

            builder.Property(x => x.Reason)
                .HasColumnName("Reason")
                .HasColumnType("nvarchar(1000)")
                .HasMaxLength(1000)
                .IsRequired(false);

            builder.Property(x => x.CreatedByUserId).HasColumnName("CreatedByUserId").HasColumnType("int").IsRequired(false);
            builder.Property(x => x.CreatedAtUtc).HasColumnName("CreatedAtUtc").HasColumnType("datetime2(3)").IsRequired();
            builder.Property(x => x.PostedByUserId).HasColumnName("PostedByUserId").HasColumnType("int").IsRequired(false);
            builder.Property(x => x.PostedAtUtc).HasColumnName("PostedAtUtc").HasColumnType("datetime2(3)").IsRequired(false);

            builder.Property(x => x.ReversalOfCompanyId).HasColumnName("ReversalOfCompanyId").HasColumnType("int").IsRequired(false);
            builder.Property(x => x.ReversalOfTransactionId).HasColumnName("ReversalOfTransactionId").HasColumnType("bigint").IsRequired(false);

            builder.Property(x => x.RowVersion)
                .HasColumnName("RowVersion")
                .HasColumnType("rowversion")
                .IsRowVersion()
                .IsRequired();

            builder.HasAlternateKey(x => new { x.CompanyId, x.Id })
                .HasName("AK_InventoryTransactions_CompanyId_Id");

            builder.HasOne<Company>()
                .WithMany()
                .HasForeignKey(x => x.CompanyId)
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("FK_InventoryTransactions_Companies_CompanyId");

            builder.HasOne<User>()
                .WithMany()
                .HasForeignKey(x => x.CreatedByUserId)
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("FK_InventoryTransactions_Users_CreatedByUserId");

            builder.HasOne<User>()
                .WithMany()
                .HasForeignKey(x => x.PostedByUserId)
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("FK_InventoryTransactions_Users_PostedByUserId");

            builder.HasOne<InventoryTransaction>()
                .WithMany()
                .HasForeignKey(x => new { x.ReversalOfCompanyId, x.ReversalOfTransactionId })
                .HasPrincipalKey(x => new { x.CompanyId, x.Id })
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("FK_InventoryTransactions_OriginalTransaction");

            builder.HasIndex(x => new { x.CompanyId, x.TransactionNumber })
                .IsUnique()
                .HasDatabaseName("UX_InventoryTransactions_CompanyId_TransactionNumber");

            builder.HasIndex(x => new { x.ReversalOfCompanyId, x.ReversalOfTransactionId })
                .IsUnique()
                .HasFilter("[ReversalOfTransactionId] IS NOT NULL")
                .HasDatabaseName("UX_InventoryTransactions_Reversal_Original");

            builder.HasIndex(x => new { x.CompanyId, x.TransactionDateUtc, x.TransactionType })
                .HasDatabaseName("IX_InventoryTransactions_Company_Date_Type");

            builder.HasIndex(x => new { x.CompanyId, x.Status })
                .HasDatabaseName("IX_InventoryTransactions_Company_Status");
        }
    }
}
