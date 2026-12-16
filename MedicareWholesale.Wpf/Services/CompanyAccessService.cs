using MedicareWholesale.Wpf.Data;
using Microsoft.EntityFrameworkCore;

namespace MedicareWholesale.Wpf.Services
{
    public enum CompanyAccessLevel
    {
        View,
        Create,
        Edit,
        Delete
    }

    /// <summary>
    /// Database-backed company access gate shared by company-scoped business services.
    /// Global administrators bypass per-company grants, matching the existing role model.
    /// The active company must still exist and be active.
    /// </summary>
    public sealed class CompanyAccessService
    {
        private readonly CurrentUserContext _context;

        public CompanyAccessService(CurrentUserContext context)
        {
            _context = context;
        }

        public bool IsGlobalAdmin => _context.CurrentUser?.IsGlobalAdmin == true;

        public int? CurrentUserId => _context.CurrentUser?.UserId;

        public AuthorizedCompany? SelectedCompany => _context.SelectedCompany;

        public int RequireSelectedCompanyId()
            => _context.SelectedCompany?.CompanyId
               ?? throw new InvalidOperationException(
                   "Select an active company before continuing.");

        public async Task<bool> HasAccessAsync(
            AppDbContext db,
            int companyId,
            CompanyAccessLevel level,
            CancellationToken cancellationToken = default)
        {
            if (companyId <= 0)
            {
                return false;
            }

            bool companyExistsAndIsActive = await db.Companies
                .AnyAsync(c => c.Id == companyId && c.IsActive, cancellationToken);

            if (!companyExistsAndIsActive)
            {
                return false;
            }

            if (IsGlobalAdmin)
            {
                return true;
            }

            int? userId = CurrentUserId;
            if (userId is null)
            {
                return false;
            }

            IQueryable<Models.UserCompanyAccess> query = db.UserCompanyAccess
                .Where(a => a.UserId == userId.Value && a.CompanyId == companyId);

            query = level switch
            {
                CompanyAccessLevel.Create => query.Where(a => a.CanCreate),
                CompanyAccessLevel.Edit => query.Where(a => a.CanEdit),
                CompanyAccessLevel.Delete => query.Where(a => a.CanDelete),
                _ => query.Where(a => a.CanView)
            };

            return await query.AnyAsync(cancellationToken);
        }
    }
}
