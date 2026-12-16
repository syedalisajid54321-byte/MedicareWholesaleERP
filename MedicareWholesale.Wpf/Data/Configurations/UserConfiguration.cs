using MedicareWholesale.Wpf.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MedicareWholesale.Wpf.Data.Configurations
{
    public class UserConfiguration : IEntityTypeConfiguration<User>
    {
        public void Configure(EntityTypeBuilder<User> builder)
        {
            builder.ToTable("Users", "dbo");
            builder.HasKey(x => x.Id);
            builder.Property(x => x.Id).HasColumnName("Id").UseIdentityColumn();
            builder.Property(x => x.Username).HasColumnName("Username").HasColumnType("nvarchar(100)").HasMaxLength(100).IsRequired();
            builder.Property(x => x.NormalizedUsername).HasColumnName("NormalizedUsername").HasColumnType("nvarchar(100)").HasMaxLength(100).IsRequired();
            builder.Property(x => x.DisplayName).HasColumnName("DisplayName").HasColumnType("nvarchar(150)").HasMaxLength(150).IsRequired();
            builder.Property(x => x.PasswordHash).HasColumnName("PasswordHash").HasColumnType("nvarchar(500)").HasMaxLength(500).IsRequired();
            builder.Property(x => x.IsActive).HasColumnName("IsActive").HasColumnType("bit").HasDefaultValue(true).IsRequired();
            builder.Property(x => x.IsDeleted).HasColumnName("IsDeleted").HasColumnType("bit").HasDefaultValue(false).IsRequired();
            builder.Property(x => x.FailedLoginCount).HasColumnName("FailedLoginCount").HasColumnType("int").HasDefaultValue(0).IsRequired();
            builder.Property(x => x.LockoutEndUtc).HasColumnName("LockoutEndUtc").HasColumnType("datetime2(3)").IsRequired(false);
            builder.Property(x => x.LastLoginAt).HasColumnName("LastLoginAt").HasColumnType("datetime2(3)").IsRequired(false);
            builder.Property(x => x.CreatedAt).HasColumnName("CreatedAt").HasColumnType("datetime2(3)").HasDefaultValueSql("SYSUTCDATETIME()").IsRequired();
            builder.Property(x => x.UpdatedAt).HasColumnName("UpdatedAt").HasColumnType("datetime2(3)").IsRequired(false);

            builder.HasIndex(x => x.NormalizedUsername).IsUnique().HasDatabaseName("UX_Users_NormalizedUsername");
            builder.HasIndex(x => new { x.IsActive, x.IsDeleted }).HasDatabaseName("IX_Users_IsActive_IsDeleted");
        }
    }
}
