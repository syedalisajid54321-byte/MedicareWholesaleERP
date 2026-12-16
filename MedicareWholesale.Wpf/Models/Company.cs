namespace MedicareWholesale.Wpf.Models
{
    public class Company
    {
        public int Id { get; set; }

        public int WholesalerProfileId { get; set; } = 1;

        public string CompanyName { get; set; } = "";

        public string NormalizedCompanyName { get; set; } = "";

        public string OwnerName { get; set; } = "";

        public string Phone { get; set; } = "";

        public string Address { get; set; } = "";

        public string Email { get; set; } = "";

        public string LicenseNumber { get; set; } = "";

        public string Currency { get; set; } = "AFN";

        public bool IsActive { get; set; } = true;

        public DateTime CreatedAt { get; set; } = DateTime.Now;

        public DateTime? UpdatedAt { get; set; }

        public byte[]? RowVersion { get; set; }
    }
}
