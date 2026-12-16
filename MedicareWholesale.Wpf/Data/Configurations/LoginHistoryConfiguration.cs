using MedicareWholesale.Wpf.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MedicareWholesale.Wpf.Data.Configurations
{
    public class LoginHistoryConfiguration : IEntityTypeConfiguration<LoginHistory>
    {
        public void Configure(EntityTypeBuilder<LoginHistory> builder)
        {
            builder.ToTable("LoginHistory", "dbo");
            builder.HasKey(x => x.Id);
            builder.Property(x => x.Id).HasColumnName("Id").UseIdentityColumn();
            builder.Property(x => x.UserId).HasColumnName("UserId").IsRequired(false);
            builder.Property(x => x.AttemptedUsername).HasColumnName("AttemptedUsername").HasColumnType("nvarchar(100)").HasMaxLength(100).IsRequired();
            builder.Property(x => x.IsSuccessful).HasColumnName("IsSuccessful").HasColumnType("bit").IsRequired();
            builder.Property(x => x.OccurredAtUtc).HasColumnName("OccurredAtUtc").HasColumnType("datetime2(3)").HasDefaultValueSql("SYSUTCDATETIME()").IsRequired();
            builder.Property(x => x.FailureReason).HasColumnName("FailureReason").HasColumnType("nvarchar(200)").HasMaxLength(200).IsRequired(false);
            builder.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.SetNull).HasConstraintName("FK_LoginHistory_Users_UserId");
            builder.HasIndex(x => x.OccurredAtUtc).HasDatabaseName("IX_LoginHistory_OccurredAtUtc");
            builder.HasIndex(x => x.AttemptedUsername).HasDatabaseName("IX_LoginHistory_AttemptedUsername");
        }
    }
}
