using MedicareWholesale.Wpf.Data;
using MedicareWholesale.Wpf.Models;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace MedicareWholesale.Wpf.Services
{
    /// <summary>
    /// Company-scoped medicine category management. The active company and the caller's
    /// per-company access are validated on every operation; the permission check remains
    /// the authoritative global boundary.
    /// </summary>
    public sealed class CategoryService
    {
        private const string ViewPermission = "categories.manage";
        private const string ManagePermission = "categories.manage";

        private const int NameMaxLength = 100;
        private const int DescriptionMaxLength = 300;

        private const string DuplicateMessage =
            "A category with this name already exists for the active company.";
        private const string ConcurrencyMessage =
            "This category was changed by another user. Reload it and try again.";
        private const string MissingRowVersionMessage =
            "This category record is missing its concurrency token. Reload the category and try again.";
        private const string AccessDeniedMessage =
            "You do not have access to this company.";
        private const string DatabaseSaveMessage =
            "The category could not be saved because the database rejected the change.";

        private readonly PermissionService _permissionService;
        private readonly CompanyAccessService _access;

        public CategoryService(PermissionService permissionService, CompanyAccessService access)
        {
            _permissionService = permissionService;
            _access = access;
        }

        public async Task<List<Category>> GetAllAsync(
            int companyId,
            bool includeInactive = false,
            CancellationToken cancellationToken = default)
        {
            _permissionService.EnsurePermission(ViewPermission);

            using var db = new AppDbContext();

            if (!await _access.HasAccessAsync(db, companyId, CompanyAccessLevel.View, cancellationToken))
            {
                throw new InvalidOperationException(AccessDeniedMessage);
            }

            IQueryable<Category> query = db.Categories
                .AsNoTracking()
                .Where(c => c.CompanyId == companyId);

            if (!includeInactive)
            {
                query = query.Where(c => c.IsActive);
            }

            return await query
                .OrderBy(c => c.Name)
                .ToListAsync(cancellationToken);
        }

        public async Task<List<Category>> SearchAsync(
            int companyId,
            string? searchText,
            bool includeInactive = false,
            CancellationToken cancellationToken = default)
        {
            _permissionService.EnsurePermission(ViewPermission);

            using var db = new AppDbContext();

            if (!await _access.HasAccessAsync(db, companyId, CompanyAccessLevel.View, cancellationToken))
            {
                throw new InvalidOperationException(AccessDeniedMessage);
            }

            IQueryable<Category> query = db.Categories
                .AsNoTracking()
                .Where(c => c.CompanyId == companyId);

            if (!includeInactive)
            {
                query = query.Where(c => c.IsActive);
            }

            string term = TextRules.Clean(searchText);
            if (term.Length > 0)
            {
                query = query.Where(c =>
                    c.Name.Contains(term) ||
                    c.NormalizedName.Contains(term) ||
                    (c.Description ?? string.Empty).Contains(term));
            }

            return await query
                .OrderBy(c => c.Name)
                .ToListAsync(cancellationToken);
        }

        public async Task<ServiceResult<Category>> CreateAsync(
            int companyId,
            Category input,
            CancellationToken cancellationToken = default)
        {
            _permissionService.EnsurePermission(ManagePermission);

            if (input is null)
            {
                return ServiceResult<Category>.Fail("Category information is required.");
            }

            if (!TryBuildValidated(input, out string name, out string normalizedName,
                    out string? description, out string error))
            {
                return ServiceResult<Category>.Fail(error);
            }

            try
            {
                using var db = new AppDbContext();

                if (!await _access.HasAccessAsync(db, companyId, CompanyAccessLevel.Create, cancellationToken))
                {
                    return ServiceResult<Category>.Fail(AccessDeniedMessage);
                }

                bool duplicate = await db.Categories.AnyAsync(
                    c => c.CompanyId == companyId && c.NormalizedName == normalizedName,
                    cancellationToken);

                if (duplicate)
                {
                    return ServiceResult<Category>.Fail(DuplicateMessage);
                }

                var entity = new Category
                {
                    CompanyId = companyId,
                    Name = name,
                    NormalizedName = normalizedName,
                    Description = description,
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow
                };

                db.Categories.Add(entity);
                await db.SaveChangesAsync(cancellationToken);

                return ServiceResult<Category>.Ok("Category created.", entity);
            }
            catch (DbUpdateException ex) when (IsUniqueViolation(ex))
            {
                return ServiceResult<Category>.Fail(DuplicateMessage);
            }
            catch (DbUpdateException)
            {
                return ServiceResult<Category>.Fail(DatabaseSaveMessage);
            }
        }

        public async Task<ServiceResult<Category>> UpdateAsync(
            int companyId,
            Category input,
            CancellationToken cancellationToken = default)
        {
            _permissionService.EnsurePermission(ManagePermission);

            if (input is null || input.Id <= 0)
            {
                return ServiceResult<Category>.Fail("A valid category is required.");
            }

            if (input.RowVersion is not { Length: > 0 } rowVersion)
            {
                return ServiceResult<Category>.Fail(MissingRowVersionMessage);
            }

            if (!TryBuildValidated(input, out string name, out string normalizedName,
                    out string? description, out string error))
            {
                return ServiceResult<Category>.Fail(error);
            }

            try
            {
                using var db = new AppDbContext();

                if (!await _access.HasAccessAsync(db, companyId, CompanyAccessLevel.Edit, cancellationToken))
                {
                    return ServiceResult<Category>.Fail(AccessDeniedMessage);
                }

                Category? existing = await db.Categories
                    .SingleOrDefaultAsync(c => c.Id == input.Id && c.CompanyId == companyId, cancellationToken);

                if (existing is null)
                {
                    return ServiceResult<Category>.Fail("Category not found.");
                }

                bool duplicate = await db.Categories.AnyAsync(
                    c => c.CompanyId == companyId &&
                         c.NormalizedName == normalizedName &&
                         c.Id != input.Id,
                    cancellationToken);

                if (duplicate)
                {
                    return ServiceResult<Category>.Fail(DuplicateMessage);
                }

                existing.Name = name;
                existing.NormalizedName = normalizedName;
                existing.Description = description;
                existing.UpdatedAt = DateTime.UtcNow;

                db.Entry(existing).Property(c => c.RowVersion).OriginalValue = rowVersion;

                await db.SaveChangesAsync(cancellationToken);

                return ServiceResult<Category>.Ok("Category updated.", existing);
            }
            catch (DbUpdateConcurrencyException)
            {
                return ServiceResult<Category>.Fail(ConcurrencyMessage);
            }
            catch (DbUpdateException ex) when (IsUniqueViolation(ex))
            {
                return ServiceResult<Category>.Fail(DuplicateMessage);
            }
            catch (DbUpdateException)
            {
                return ServiceResult<Category>.Fail(DatabaseSaveMessage);
            }
        }

        public async Task<ServiceResult<Category>> SetActiveAsync(
            int companyId,
            int categoryId,
            bool isActive,
            CancellationToken cancellationToken = default)
        {
            _permissionService.EnsurePermission(ManagePermission);

            if (categoryId <= 0)
            {
                return ServiceResult<Category>.Fail("A valid category is required.");
            }

            try
            {
                using var db = new AppDbContext();

                if (!await _access.HasAccessAsync(db, companyId, CompanyAccessLevel.Edit, cancellationToken))
                {
                    return ServiceResult<Category>.Fail(AccessDeniedMessage);
                }

                Category? existing = await db.Categories
                    .SingleOrDefaultAsync(c => c.Id == categoryId && c.CompanyId == companyId, cancellationToken);

                if (existing is null)
                {
                    return ServiceResult<Category>.Fail("Category not found.");
                }

                if (existing.IsActive == isActive)
                {
                    return ServiceResult<Category>.Fail(
                        isActive
                            ? "Category is already active. No changes were made."
                            : "Category is already inactive. No changes were made.");
                }

                if (!isActive && await HasActiveMedicinesAsync(db, companyId, categoryId, cancellationToken))
                {
                    return ServiceResult<Category>.Fail(
                        "This category is still assigned to active medicines and cannot be deactivated.");
                }

                existing.IsActive = isActive;
                existing.UpdatedAt = DateTime.UtcNow;

                await db.SaveChangesAsync(cancellationToken);

                return ServiceResult<Category>.Ok(
                    isActive ? "Category activated." : "Category deactivated.",
                    existing);
            }
            catch (DbUpdateConcurrencyException)
            {
                return ServiceResult<Category>.Fail(ConcurrencyMessage);
            }
            catch (DbUpdateException)
            {
                return ServiceResult<Category>.Fail(DatabaseSaveMessage);
            }
        }

        private static Task<bool> HasActiveMedicinesAsync(
            AppDbContext db,
            int companyId,
            int categoryId,
            CancellationToken cancellationToken)
            => db.Medicines.AnyAsync(
                m => m.CompanyId == companyId &&
                     m.CategoryId == categoryId &&
                     m.IsActive,
                cancellationToken);

        private static bool TryBuildValidated(
            Category input,
            out string name,
            out string normalizedName,
            out string? description,
            out string error)
        {
            name = TextRules.Clean(input.Name);
            normalizedName = TextRules.Normalize(name);
            description = TextRules.CleanOrNull(input.Description);

            if (string.IsNullOrWhiteSpace(name))
            {
                error = "Category name is required.";
                return false;
            }

            if (!TextRules.TryMaxLength(name, NameMaxLength, "Category name", out error) ||
                !TextRules.TryMaxLength(description, DescriptionMaxLength, "Description", out error))
            {
                return false;
            }

            error = string.Empty;
            return true;
        }

        internal static bool IsUniqueViolation(DbUpdateException ex)
            => ex.InnerException is SqlException sql &&
               (sql.Number == 2601 || sql.Number == 2627);
    }
}
