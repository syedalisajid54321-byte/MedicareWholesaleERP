namespace MedicareWholesale.Wpf.Models
{
    /// <summary>
    /// Represents the single wholesaler/business profile for this installation.
    /// This is the main business identity (not a pharmaceutical supplier company).
    /// </summary>
    public class WholesalerProfile
    {
        public int Id { get; set; } = 1;

        public string WholesalerName { get; set; } = string.Empty;

        public string? OwnerName { get; set; }

        public string? LogoPath { get; set; }

        public string? Phone { get; set; }

        public string? WhatsApp { get; set; }

        public string? Email { get; set; }

        public string? Address { get; set; }

        public string? City { get; set; }

        public string? Country { get; set; }

        public string? BusinessLicense { get; set; }

        public string? TaxNumber { get; set; }

        public string DefaultCurrency { get; set; } = "AFN";

        public string? InvoiceFooter { get; set; }

        public string? AuthorizedSignaturePath { get; set; }

        public string? Website { get; set; }

        public bool IsActive { get; set; } = true;

        public DateTime CreatedAt { get; set; }

        public DateTime? UpdatedAt { get; set; }
    }
}
