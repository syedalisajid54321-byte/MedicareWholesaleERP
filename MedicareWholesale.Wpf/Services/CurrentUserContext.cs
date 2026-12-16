namespace MedicareWholesale.Wpf.Services
{
    public sealed class AuthenticatedUser
    {
        public int UserId { get; init; }
        public string Username { get; init; } = string.Empty;
        public string DisplayName { get; init; } = string.Empty;
        public IReadOnlyList<string> Roles { get; init; } = Array.Empty<string>();
        public IReadOnlyList<string> Permissions { get; init; } = Array.Empty<string>();
        public IReadOnlyList<AuthorizedCompany> AuthorizedCompanies { get; init; } = Array.Empty<AuthorizedCompany>();
        public bool IsGlobalAdmin { get; init; }
    }

    public sealed class AuthorizedCompany
    {
        public int CompanyId { get; init; }
        public string CompanyName { get; init; } = string.Empty;
        public bool CanView { get; init; }
        public bool CanCreate { get; init; }
        public bool CanEdit { get; init; }
        public bool CanDelete { get; init; }
    }

    public sealed class CurrentUserContext
    {
        public AuthenticatedUser? CurrentUser { get; private set; }
        public AuthorizedCompany? SelectedCompany { get; private set; }
        public bool IsAuthenticated => CurrentUser is not null;

        public event EventHandler? Changed;

        public void SetUser(AuthenticatedUser user)
        {
            CurrentUser = user ?? throw new ArgumentNullException(nameof(user));
            SelectedCompany = user.AuthorizedCompanies.FirstOrDefault();
            Changed?.Invoke(this, EventArgs.Empty);
        }

        public void SetSelectedCompany(int companyId)
        {
            if (CurrentUser is null) throw new InvalidOperationException("No authenticated user.");
            var company = CurrentUser.AuthorizedCompanies.FirstOrDefault(c => c.CompanyId == companyId);
            if (company is null) throw new InvalidOperationException("You do not have access to the selected company.");
            SelectedCompany = company;
            Changed?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>
        /// Removes a company that is no longer active from the in-memory authorized-company
        /// snapshot. If it was the selected company, the selection is cleared without
        /// silently selecting a replacement. The authenticated user, global-admin status,
        /// and persisted UserCompanyAccess records are never changed here.
        /// </summary>
        internal void InvalidateCompany(int companyId)
        {
            if (CurrentUser is null)
            {
                return;
            }

            bool wasSelected = SelectedCompany is not null && SelectedCompany.CompanyId == companyId;
            bool wasAuthorized = CurrentUser.AuthorizedCompanies.Any(c => c.CompanyId == companyId);

            if (!wasSelected && !wasAuthorized)
            {
                return;
            }

            if (wasAuthorized)
            {
                AuthenticatedUser user = CurrentUser;
                CurrentUser = new AuthenticatedUser
                {
                    UserId = user.UserId,
                    Username = user.Username,
                    DisplayName = user.DisplayName,
                    Roles = user.Roles,
                    Permissions = user.Permissions,
                    AuthorizedCompanies = user.AuthorizedCompanies
                        .Where(c => c.CompanyId != companyId)
                        .ToList(),
                    IsGlobalAdmin = user.IsGlobalAdmin
                };
            }

            if (wasSelected)
            {
                SelectedCompany = null;
            }

            Changed?.Invoke(this, EventArgs.Empty);
        }

        public bool HasPermission(string permissionCode)
        {
            if (CurrentUser is null) return false;
            if (CurrentUser.IsGlobalAdmin) return true;
            return CurrentUser.Permissions.Contains(permissionCode, StringComparer.OrdinalIgnoreCase);
        }

        public void Clear()
        {
            CurrentUser = null;
            SelectedCompany = null;
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }
}
