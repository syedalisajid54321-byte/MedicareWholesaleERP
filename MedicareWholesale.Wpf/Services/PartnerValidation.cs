using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace MedicareWholesale.Wpf.Services
{
    /// <summary>
    /// Shared validation for Phase 8 supplier and customer master records. Text normalization
    /// intentionally uses the existing TextRules so duplicate keys match application behaviour.
    /// </summary>
    internal static partial class PartnerValidation
    {
        private const string EmailPattern = @"^[^@\s]+@[^@\s]+\.[^@\s]+$";

        internal static bool IsValidEmail(string? value)
            => string.IsNullOrWhiteSpace(value) || EmailRegex().IsMatch(value.Trim());

        /// <summary>
        /// Financial input must be non-negative and use at most two decimal places, matching
        /// the database decimal(18,2) convention.
        /// </summary>
        internal static bool IsValidMoney(decimal value)
            => value >= 0m && decimal.Round(value, 2, MidpointRounding.AwayFromZero) == value;

        internal static bool IsUniqueViolation(DbUpdateException ex)
            => ex.InnerException is SqlException sql && (sql.Number == 2601 || sql.Number == 2627);

        [GeneratedRegex(EmailPattern, RegexOptions.CultureInvariant)]
        private static partial Regex EmailRegex();
    }
}
