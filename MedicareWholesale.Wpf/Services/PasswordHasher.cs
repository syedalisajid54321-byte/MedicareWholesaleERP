using System.Security.Cryptography;
using System.Text;

namespace MedicareWholesale.Wpf.Services
{
    /// <summary>
    /// PBKDF2-HMAC-SHA256 password hasher with versioned encoded format.
    /// Format: v1$&lt;iterations&gt;$&lt;saltBase64&gt;$&lt;hashBase64&gt;
    /// </summary>
    public sealed class PasswordHasher
    {
        private const string Prefix = "v1";
        private const int Iterations = 600_000;
        private const int SaltSize = 16;
        private const int KeySize = 32;
        public const int MinimumPasswordLength = 8;
        public const int MaximumPasswordLength = 128;

        public string HashPassword(string password)
        {
            ValidatePasswordForPolicy(password);

            byte[] salt = RandomNumberGenerator.GetBytes(SaltSize);
            byte[] hash = Rfc2898DeriveBytes.Pbkdf2(
                Encoding.UTF8.GetBytes(password),
                salt,
                Iterations,
                HashAlgorithmName.SHA256,
                KeySize);

            return string.Join('$', Prefix, Iterations.ToString(), Convert.ToBase64String(salt), Convert.ToBase64String(hash));
        }

        public bool VerifyPassword(string password, string encodedHash)
        {
            if (string.IsNullOrWhiteSpace(password) || string.IsNullOrWhiteSpace(encodedHash))
                return false;

            try
            {
                var parts = encodedHash.Split('$');
                if (parts.Length != 4 || parts[0] != Prefix)
                    return false;
                if (!int.TryParse(parts[1], out int iterations) || iterations <= 0)
                    return false;

                byte[] salt = Convert.FromBase64String(parts[2]);
                byte[] expected = Convert.FromBase64String(parts[3]);
                byte[] actual = Rfc2898DeriveBytes.Pbkdf2(
                    Encoding.UTF8.GetBytes(password),
                    salt,
                    iterations,
                    HashAlgorithmName.SHA256,
                    expected.Length);

                return CryptographicOperations.FixedTimeEquals(actual, expected);
            }
            catch (FormatException)
            {
                return false;
            }
        }

        public static void ValidatePasswordForPolicy(string password)
        {
            if (string.IsNullOrWhiteSpace(password))
                throw new ArgumentException("Password is required.");
            if (password.Length < MinimumPasswordLength)
                throw new ArgumentException($"Password must be at least {MinimumPasswordLength} characters.");
            if (password.Length > MaximumPasswordLength)
                throw new ArgumentException($"Password must be {MaximumPasswordLength} characters or fewer.");
            bool hasLetter = password.Any(char.IsLetter);
            bool hasDigit = password.Any(char.IsDigit);
            if (!hasLetter || !hasDigit)
                throw new ArgumentException("Password must contain at least one letter and one number.");
        }
    }
}
