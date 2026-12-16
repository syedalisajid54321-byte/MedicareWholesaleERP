namespace MedicareWholesale.Wpf.Models
{
    public class LoginHistory
    {
        public long Id { get; set; }
        public int? UserId { get; set; }
        public User? User { get; set; }
        public string AttemptedUsername { get; set; } = string.Empty;
        public bool IsSuccessful { get; set; }
        public DateTime OccurredAtUtc { get; set; }
        public string? FailureReason { get; set; }
    }
}
