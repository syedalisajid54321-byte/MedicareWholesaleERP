namespace MedicareWholesale.Wpf.Models
{
    /// <summary>
    /// Company-scoped medicine category used for reporting and filtering.
    /// Categories are never hard-deleted; they are deactivated so historical
    /// medicine records keep a valid reference.
    /// </summary>
    public class Category
    {
        public int Id { get; set; }

        public int CompanyId { get; set; }

        public string Name { get; set; } = string.Empty;

        public string NormalizedName { get; set; } = string.Empty;

        public string? Description { get; set; }

        public bool IsActive { get; set; } = true;

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public DateTime? UpdatedAt { get; set; }

        public byte[]? RowVersion { get; set; }
    }
}
