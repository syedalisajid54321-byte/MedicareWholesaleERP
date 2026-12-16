using MedicareWholesale.Wpf.Data;
using MedicareWholesale.Wpf.Models;
using Microsoft.EntityFrameworkCore;

namespace MedicareWholesale.Wpf.Services
{
    public sealed class AdminBootstrapService
    {
        private readonly PasswordHasher _passwordHasher;
        public AdminBootstrapService(PasswordHasher passwordHasher) { _passwordHasher = passwordHasher; }

        public async Task<bool> IsInitialSetupRequiredAsync()
        {
            using var db = new AppDbContext();
            return !await db.Users.AnyAsync();
        }

        public async Task CreateInitialAdministratorAsync(string displayName, string username, string password)
        {
            displayName = (displayName ?? string.Empty).Trim();
            username = (username ?? string.Empty).Trim();
            string normalized = AuthenticationService.NormalizeUsername(username);

            if (string.IsNullOrWhiteSpace(displayName)) throw new ArgumentException("Administrator name is required.");
            if (displayName.Length > 150) throw new ArgumentException("Administrator name is too long.");
            if (string.IsNullOrWhiteSpace(normalized)) throw new ArgumentException("Username is required.");
            if (normalized.Length > 100) throw new ArgumentException("Username is too long.");
            PasswordHasher.ValidatePasswordForPolicy(password);

            using var db = new AppDbContext();
            await using var tx = await db.Database.BeginTransactionAsync();

            if (await db.Users.AnyAsync())
                throw new InvalidOperationException("Initial setup has already been completed.");

            var adminRole = await db.Roles.SingleOrDefaultAsync(r => r.Name == "Administrator");
            if (adminRole is null)
                throw new InvalidOperationException("Administrator role is missing. Apply the Phase 4B migration before setup.");

            var now = DateTime.UtcNow;
            var user = new User
            {
                Username = username,
                NormalizedUsername = normalized,
                DisplayName = displayName,
                PasswordHash = _passwordHasher.HashPassword(password),
                IsActive = true,
                IsDeleted = false,
                FailedLoginCount = 0,
                CreatedAt = now,
                UpdatedAt = now
            };
            db.Users.Add(user);
            await db.SaveChangesAsync();

            db.UserRoles.Add(new UserRole { UserId = user.Id, RoleId = adminRole.Id });
            await db.SaveChangesAsync();
            await tx.CommitAsync();
        }
    }
}
