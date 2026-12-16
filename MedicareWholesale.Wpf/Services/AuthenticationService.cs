using MedicareWholesale.Wpf.Data;
using MedicareWholesale.Wpf.Models;
using Microsoft.EntityFrameworkCore;

namespace MedicareWholesale.Wpf.Services
{
    public sealed class AuthenticationResult
    {
        public bool Success { get; init; }
        public string Message { get; init; } = string.Empty;
        public AuthenticatedUser? User { get; init; }
        public static AuthenticationResult Fail(string message) => new() { Success = false, Message = message };
        public static AuthenticationResult Ok(AuthenticatedUser user) => new() { Success = true, User = user, Message = "Login successful." };
    }

    public sealed class AuthenticationService
    {
        private const int MaxFailedAttempts = 5;
        private static readonly TimeSpan LockoutDuration = TimeSpan.FromMinutes(15);

        private readonly PasswordHasher _passwordHasher;
        private readonly CurrentUserContext _currentUserContext;

        public AuthenticationService(PasswordHasher passwordHasher, CurrentUserContext currentUserContext)
        {
            _passwordHasher = passwordHasher;
            _currentUserContext = currentUserContext;
        }

        public async Task<AuthenticationResult> LoginAsync(string username, string password)
        {
            string normalized = NormalizeUsername(username);
            if (string.IsNullOrWhiteSpace(normalized) || string.IsNullOrWhiteSpace(password))
            {
                await RecordLoginAsync(null, username, false, "Missing credentials.");
                return AuthenticationResult.Fail("Invalid username or password.");
            }

            using var db = new AppDbContext();
            var user = await db.Users
                .Include(u => u.UserRoles).ThenInclude(ur => ur.Role).ThenInclude(r => r.RolePermissions).ThenInclude(rp => rp.Permission)
                .Include(u => u.CompanyAccesses).ThenInclude(ca => ca.Company)
                .SingleOrDefaultAsync(u => u.NormalizedUsername == normalized);

            var now = DateTime.UtcNow;

            if (user is null)
            {
                await RecordLoginAsync(null, username, false, "Invalid credentials.");
                return AuthenticationResult.Fail("Invalid username or password.");
            }

            if (user.IsDeleted || !user.IsActive)
            {
                await RecordLoginAsync(user.Id, username, false, "Account inactive.");
                return AuthenticationResult.Fail("Invalid username or password.");
            }

            if (user.LockoutEndUtc.HasValue && user.LockoutEndUtc.Value > now)
            {
                await RecordLoginAsync(user.Id, username, false, "Account locked.");
                return AuthenticationResult.Fail("Invalid username or password.");
            }

            bool valid = _passwordHasher.VerifyPassword(password, user.PasswordHash);
            if (!valid)
            {
                user.FailedLoginCount += 1;
                if (user.FailedLoginCount >= MaxFailedAttempts)
                {
                    user.LockoutEndUtc = now.Add(LockoutDuration);
                    user.FailedLoginCount = 0;
                }
                user.UpdatedAt = now;
                db.LoginHistory.Add(new LoginHistory { UserId = user.Id, AttemptedUsername = TrimForHistory(username), IsSuccessful = false, OccurredAtUtc = now, FailureReason = "Invalid credentials." });
                await db.SaveChangesAsync();
                return AuthenticationResult.Fail("Invalid username or password.");
            }

            user.FailedLoginCount = 0;
            user.LockoutEndUtc = null;
            user.LastLoginAt = now;
            user.UpdatedAt = now;
            db.LoginHistory.Add(new LoginHistory { UserId = user.Id, AttemptedUsername = TrimForHistory(username), IsSuccessful = true, OccurredAtUtc = now, FailureReason = null });
            await db.SaveChangesAsync();

            var authUser = await BuildAuthenticatedUserAsync(db, user.Id);
            _currentUserContext.SetUser(authUser);
            return AuthenticationResult.Ok(authUser);
        }

        public Task LogoutAsync()
        {
            _currentUserContext.Clear();
            return Task.CompletedTask;
        }

        public async Task<AuthenticatedUser?> ValidateUserAsync(int userId)
        {
            using var db = new AppDbContext();
            var exists = await db.Users.AnyAsync(u => u.Id == userId && u.IsActive && !u.IsDeleted);
            if (!exists) return null;
            return await BuildAuthenticatedUserAsync(db, userId);
        }

        private static async Task<AuthenticatedUser> BuildAuthenticatedUserAsync(AppDbContext db, int userId)
        {
            var user = await db.Users
                .Include(u => u.UserRoles).ThenInclude(ur => ur.Role).ThenInclude(r => r.RolePermissions).ThenInclude(rp => rp.Permission)
                .Include(u => u.CompanyAccesses).ThenInclude(ca => ca.Company)
                .SingleAsync(u => u.Id == userId);

            var roles = user.UserRoles.Select(ur => ur.Role.Name).Distinct().OrderBy(x => x).ToList();
            bool isGlobalAdmin = user.UserRoles.Any(ur => ur.Role.IsGlobalAdmin);
            var permissions = isGlobalAdmin
                ? await db.Permissions.Select(p => p.Code).ToListAsync()
                : user.UserRoles.SelectMany(ur => ur.Role.RolePermissions).Select(rp => rp.Permission.Code).Distinct().ToList();

            List<AuthorizedCompany> companies;
            if (isGlobalAdmin)
            {
                companies = await db.Companies.Where(c => c.IsActive).OrderBy(c => c.CompanyName)
                    .Select(c => new AuthorizedCompany { CompanyId = c.Id, CompanyName = c.CompanyName, CanView = true, CanCreate = true, CanEdit = true, CanDelete = true })
                    .ToListAsync();
            }
            else
            {
                companies = user.CompanyAccesses
                    .Where(ca => ca.CanView && ca.Company.IsActive)
                    .OrderBy(ca => ca.Company.CompanyName)
                    .Select(ca => new AuthorizedCompany { CompanyId = ca.CompanyId, CompanyName = ca.Company.CompanyName, CanView = ca.CanView, CanCreate = ca.CanCreate, CanEdit = ca.CanEdit, CanDelete = ca.CanDelete })
                    .ToList();
            }

            return new AuthenticatedUser
            {
                UserId = user.Id,
                Username = user.Username,
                DisplayName = user.DisplayName,
                Roles = roles,
                Permissions = permissions,
                AuthorizedCompanies = companies,
                IsGlobalAdmin = isGlobalAdmin
            };
        }

        private static async Task RecordLoginAsync(int? userId, string attemptedUsername, bool success, string reason)
        {
            try
            {
                using var db = new AppDbContext();
                db.LoginHistory.Add(new LoginHistory
                {
                    UserId = userId,
                    AttemptedUsername = TrimForHistory(attemptedUsername),
                    IsSuccessful = success,
                    OccurredAtUtc = DateTime.UtcNow,
                    FailureReason = reason
                });
                await db.SaveChangesAsync();
            }
            catch
            {
                // Do not block auth flow because of audit write failure; do not expose details.
            }
        }

        internal static string NormalizeUsername(string? username)
            => (username ?? string.Empty).Trim().ToUpperInvariant();

        private static string TrimForHistory(string? username)
        {
            var value = (username ?? string.Empty).Trim();
            return value.Length <= 100 ? value : value[..100];
        }
    }
}
