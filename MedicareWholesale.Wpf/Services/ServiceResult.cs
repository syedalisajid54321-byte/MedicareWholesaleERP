namespace MedicareWholesale.Wpf.Services
{
    /// <summary>
    /// Result of a business operation. UI layers display Message directly and never need
    /// to interpret raw database exceptions.
    /// </summary>
    public sealed class ServiceResult<T>
    {
        private ServiceResult(bool success, string message, T? value)
        {
            Success = success;
            Message = message;
            Value = value;
        }

        public bool Success { get; }
        public string Message { get; }
        public T? Value { get; }

        public static ServiceResult<T> Ok(string message, T? value = default)
            => new(true, message, value);

        public static ServiceResult<T> Fail(string message)
            => new(false, message, default);
    }

    /// <summary>
    /// Shared text normalization and length rules used by company-scoped master data
    /// services. Normalization is intentionally limited to trim + invariant upper case
    /// so it behaves identically in code and in the unique-index keys.
    /// </summary>
    public static class TextRules
    {
        public static string Normalize(string? value)
            => (value ?? string.Empty).Trim().ToUpperInvariant();

        public static string Clean(string? value)
            => (value ?? string.Empty).Trim();

        public static string? CleanOrNull(string? value)
            => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

        public static bool TryMaxLength(
            string? value,
            int maxLength,
            string label,
            out string error)
        {
            if (value is not null && value.Length > maxLength)
            {
                error = $"{label} cannot exceed {maxLength} characters.";
                return false;
            }

            error = string.Empty;
            return true;
        }
    }
}
