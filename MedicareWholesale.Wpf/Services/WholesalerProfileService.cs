using Microsoft.EntityFrameworkCore;
using MedicareWholesale.Wpf.Data;
using MedicareWholesale.Wpf.Models;
using System.Net.Mail;

namespace MedicareWholesale.Wpf.Services
{
    public class WholesalerProfileService
    {
        public const int SingletonId = 1;

        public async Task<WholesalerProfile> GetProfileAsync()
        {
            using var db = new AppDbContext();

            WholesalerProfile? profile = await db.WholesalerProfiles
                .AsNoTracking()
                .SingleOrDefaultAsync(p => p.Id == SingletonId);

            if (profile is null)
            {
                throw new InvalidOperationException(
                    "The wholesaler profile was not found. The expected singleton profile (Id=1) is missing. Please run the approved Phase 3C migration on the rehearsal database.");
            }

            return profile;
        }

        public async Task SaveProfileAsync(WholesalerProfile profile)
        {
            if (profile is null)
            {
                throw new ArgumentNullException(nameof(profile));
            }

            NormalizeAndValidate(profile);

            using var db = new AppDbContext();
            await using var transaction = await db.Database.BeginTransactionAsync();

            WholesalerProfile? existing = await db.WholesalerProfiles
                .SingleOrDefaultAsync(p => p.Id == SingletonId);

            if (existing is null)
            {
                throw new InvalidOperationException(
                    "Cannot save: the singleton wholesaler profile (Id=1) does not exist. Duplicate profile creation is not allowed.");
            }

            // Preserve creation timestamp; only update mutable profile fields.
            existing.WholesalerName = profile.WholesalerName;
            existing.OwnerName = profile.OwnerName;
            existing.LogoPath = profile.LogoPath;
            existing.Phone = profile.Phone;
            existing.WhatsApp = profile.WhatsApp;
            existing.Email = profile.Email;
            existing.Address = profile.Address;
            existing.City = profile.City;
            existing.Country = profile.Country;
            existing.BusinessLicense = profile.BusinessLicense;
            existing.TaxNumber = profile.TaxNumber;
            existing.DefaultCurrency = profile.DefaultCurrency;
            existing.InvoiceFooter = profile.InvoiceFooter;
            existing.AuthorizedSignaturePath = profile.AuthorizedSignaturePath;
            existing.Website = profile.Website;
            existing.IsActive = profile.IsActive;
            existing.UpdatedAt = DateTime.UtcNow;

            await db.SaveChangesAsync();
            await transaction.CommitAsync();

            // Return updated values to caller without exposing tracking side effects.
            profile.Id = existing.Id;
            profile.CreatedAt = existing.CreatedAt;
            profile.UpdatedAt = existing.UpdatedAt;
            profile.DefaultCurrency = existing.DefaultCurrency;
        }

        private static void NormalizeAndValidate(WholesalerProfile profile)
        {
            if (profile.Id != SingletonId)
            {
                throw new InvalidOperationException("Only the singleton wholesaler profile (Id=1) is allowed.");
            }

            profile.WholesalerName = (profile.WholesalerName ?? string.Empty).Trim();
            profile.OwnerName = TrimToNull(profile.OwnerName);
            profile.LogoPath = TrimToNull(profile.LogoPath);
            profile.Phone = TrimToNull(profile.Phone);
            profile.WhatsApp = TrimToNull(profile.WhatsApp);
            profile.Email = TrimToNull(profile.Email);
            profile.Address = TrimToNull(profile.Address);
            profile.City = TrimToNull(profile.City);
            profile.Country = TrimToNull(profile.Country);
            profile.BusinessLicense = TrimToNull(profile.BusinessLicense);
            profile.TaxNumber = TrimToNull(profile.TaxNumber);
            profile.DefaultCurrency = (profile.DefaultCurrency ?? string.Empty).Trim().ToUpperInvariant();
            profile.InvoiceFooter = TrimToNull(profile.InvoiceFooter);
            profile.AuthorizedSignaturePath = TrimToNull(profile.AuthorizedSignaturePath);
            profile.Website = TrimToNull(profile.Website);

            if (string.IsNullOrWhiteSpace(profile.WholesalerName))
            {
                throw new InvalidOperationException("Wholesaler name is required.");
            }

            if (profile.WholesalerName.Length > 200)
            {
                throw new InvalidOperationException("Wholesaler name must be 200 characters or fewer.");
            }

            if (profile.DefaultCurrency.Length != 3)
            {
                throw new InvalidOperationException("Default currency must be a 3-letter code (for example, AFN).");
            }

            if (!string.IsNullOrWhiteSpace(profile.Email))
            {
                try
                {
                    _ = new MailAddress(profile.Email);
                }
                catch (FormatException)
                {
                    throw new InvalidOperationException("Please enter a valid email address.");
                }

                if (profile.Email.Length > 150)
                {
                    throw new InvalidOperationException("Email must be 150 characters or fewer.");
                }
            }

            ValidateMaxLength(profile.OwnerName, 200, "Owner name");
            ValidateMaxLength(profile.LogoPath, 500, "Logo path");
            ValidateMaxLength(profile.Phone, 30, "Phone");
            ValidateMaxLength(profile.WhatsApp, 30, "WhatsApp");
            ValidateMaxLength(profile.Address, 300, "Address");
            ValidateMaxLength(profile.City, 100, "City");
            ValidateMaxLength(profile.Country, 100, "Country");
            ValidateMaxLength(profile.BusinessLicense, 100, "Business license");
            ValidateMaxLength(profile.TaxNumber, 100, "Tax number");
            ValidateMaxLength(profile.InvoiceFooter, 1000, "Invoice footer");
            ValidateMaxLength(profile.AuthorizedSignaturePath, 500, "Authorized signature path");
            ValidateMaxLength(profile.Website, 200, "Website");
        }

        private static string? TrimToNull(string? value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return null;
            }

            return value.Trim();
        }

        private static void ValidateMaxLength(string? value, int maxLength, string fieldName)
        {
            if (value is not null && value.Length > maxLength)
            {
                throw new InvalidOperationException($"{fieldName} must be {maxLength} characters or fewer.");
            }
        }
    }
}
