using System.ComponentModel.DataAnnotations.Schema;

namespace MedicareWholesale.Wpf.Models
{
    /// <summary>
    /// Company-scoped medicine master record. Existing Phase 1 columns are preserved;
    /// Phase 6 adds ownership, category linkage, stock policy, and concurrency tracking.
    /// </summary>
    public class Medicine
    {
        public int MedicineId { get; set; }

        public int CompanyId { get; set; }

        public int? CategoryId { get; set; }

        public string MedicineName { get; set; } = string.Empty;

        public string NormalizedMedicineName { get; set; } = string.Empty;

        public string BrandName { get; set; } = string.Empty;

        public string GenericName { get; set; } = string.Empty;

        public string Category { get; set; } = string.Empty;

        public string Strength { get; set; } = string.Empty;

        public string DosageForm { get; set; } = string.Empty;

        public string Barcode { get; set; } = string.Empty;

        public string? Unit { get; set; }

        public int ReorderLevel { get; set; }

        public decimal PurchasePrice { get; set; }

        public decimal SellingPrice { get; set; }

        public bool IsActive { get; set; } = true;

        public DateTime CreatedAt { get; set; }

        public DateTime? UpdatedAt { get; set; }

        public byte[]? RowVersion { get; set; }

        /// <summary>Display-only category name loaded by the medicine queries.</summary>
        [NotMapped]
        public string? CategoryName { get; set; }
    }
}
