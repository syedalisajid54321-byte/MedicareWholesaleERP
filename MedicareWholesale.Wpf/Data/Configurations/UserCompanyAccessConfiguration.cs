using MedicareWholesale.Wpf.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MedicareWholesale.Wpf.Data.Configurations
{
    public class UserCompanyAccessConfiguration : IEntityTypeConfiguration<UserCompanyAccess>
    {
        public void Configure(EntityTypeBuilder<UserCompanyAccess> builder)
        {
            builder.ToTable("UserCompanyAccess", "dbo");
            builder.HasKey(x => new { x.UserId, x.CompanyId });
            builder.Property(x => x.UserId).HasColumnName("UserId");
            builder.Property(x => x.CompanyId).HasColumnName("CompanyId");
            builder.Property(x => x.CanView).HasColumnName("CanView").HasColumnType("bit").HasDefaultValue(true).IsRequired();
            builder.Property(x => x.CanCreate).HasColumnName("CanCreate").HasColumnType("bit").HasDefaultValue(false).IsRequired();
            builder.Property(x => x.CanEdit).HasColumnName("CanEdit").HasColumnType("bit").HasDefaultValue(false).IsRequired();
            builder.Property(x => x.CanDelete).HasColumnName("CanDelete").HasColumnType("bit").HasDefaultValue(false).IsRequired();
            builder.Property(x => x.CreatedAt).HasColumnName("CreatedAt").HasColumnType("datetime2(3)").HasDefaultValueSql("SYSUTCDATETIME()").IsRequired();

            builder.HasOne(x => x.User).WithMany(u => u.CompanyAccesses).HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade).HasConstraintName("FK_UserCompanyAccess_Users_UserId");
            builder.HasOne(x => x.Company).WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict).HasConstraintName("FK_UserCompanyAccess_Companies_CompanyId");
            builder.HasIndex(x => x.CompanyId).HasDatabaseName("IX_UserCompanyAccess_CompanyId");
        }
    }
}
