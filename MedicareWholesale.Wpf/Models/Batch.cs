using System.ComponentModel.DataAnnotations.Schema;

namespace MedicareWholesale.Wpf.Models
{
    /// <summary>
    /// A received manufacturing batch for a medicine. Expiry is tracked per batch
    /// so inventory can be valued and expired stock can be blocked from sale.
    /// </summary>
    public class Batch
    {
        public int Id { get; set; }

        public int CompanyId { get; set; }

        public int MedicineId { get; set; }

        public string BatchNumber { get; set; } = string.Empty;

        public string NormalizedBatchNumber { get; set; } = string.Empty;

        public DateOnly? ManufacturingDate { get; set; }

        public DateOnly ExpiryDate { get; set; }

        public decimal PurchasePrice { get; set; }

        public bool IsActive { get; set; } = true;

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public DateTime? UpdatedAt { get; set; }

        public byte[]? RowVersion { get; set; }

        /// <summary>Display-only medicine name loaded by inventory queries.</summary>
        [NotMapped]
        public string? MedicineName { get; set; }

        [NotMapped]
        public int DaysToExpiry
            => ExpiryDate.DayNumber - DateOnly.FromDateTime(DateTime.UtcNow).DayNumber;

        [NotMapped]
        public bool IsExpired => ExpiryDate < DateOnly.FromDateTime(DateTime.UtcNow);

        [NotMapped]
        public bool IsExpiringSoon => !IsExpired && DaysToExpiry <= 90;

        [NotMapped]
        public string ExpiryStatus => IsExpired
            ? "Expired"
            : DaysToExpiry == 0
                ? "Expires today"
                : IsExpiringSoon
                    ? $"Expires in {DaysToExpiry} days"
                    : "Valid";
    }
}
