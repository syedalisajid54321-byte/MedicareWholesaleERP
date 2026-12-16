using MedicareWholesale.Wpf.Models;
using MedicareWholesale.Wpf.Services;
using Microsoft.Win32;
using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MedicareWholesale.Wpf.ViewModels
{
    public class WholesalerProfileViewModel : ViewModelBase
    {
        private readonly WholesalerProfileService _profileService;
        private readonly WholesalerAssetStorageService _assetStorageService;
        private WholesalerProfile? _loadedProfile;

        private string _wholesalerName = string.Empty;
        private string _ownerName = string.Empty;
        private string _phone = string.Empty;
        private string _whatsApp = string.Empty;
        private string _email = string.Empty;
        private string _website = string.Empty;
        private string _address = string.Empty;
        private string _city = string.Empty;
        private string _country = string.Empty;
        private string _businessLicense = string.Empty;
        private string _taxNumber = string.Empty;
        private string _defaultCurrency = "AFN";
        private string _invoiceFooter = string.Empty;
        private string _logoPath = string.Empty;
        private string _authorizedSignaturePath = string.Empty;
        private string _createdAtDisplay = "-";
        private string _updatedAtDisplay = "-";
        private bool _isActive = true;
        private bool _isLoading;
        private bool _isSaving;
        private string _statusMessage = "Load the wholesaler profile to begin.";
        private bool _isStatusError;
        private string _wholesalerNameError = string.Empty;
        private string _emailError = string.Empty;
        private string _currencyError = string.Empty;
        private ImageSource? _logoPreview;
        private ImageSource? _signaturePreview;

        public WholesalerProfileViewModel()
            : this(new WholesalerProfileService(), new WholesalerAssetStorageService())
        {
        }

        public WholesalerProfileViewModel(
            WholesalerProfileService profileService,
            WholesalerAssetStorageService assetStorageService)
        {
            _profileService = profileService;
            _assetStorageService = assetStorageService;

            SaveCommand = new AsyncRelayCommand(_ => SaveAsync(), _ => !IsLoading && !IsSaving);
            BrowseLogoCommand = new RelayCommand(_ => BrowseLogo(), _ => !IsLoading && !IsSaving);
            BrowseSignatureCommand = new RelayCommand(_ => BrowseSignature(), _ => !IsLoading && !IsSaving);
            RefreshCommand = new AsyncRelayCommand(_ => LoadAsync(), _ => !IsLoading && !IsSaving);
        }

        public AsyncRelayCommand SaveCommand { get; }
        public RelayCommand BrowseLogoCommand { get; }
        public RelayCommand BrowseSignatureCommand { get; }
        public AsyncRelayCommand RefreshCommand { get; }

        public string WholesalerName { get => _wholesalerName; set { if (SetProperty(ref _wholesalerName, value)) { WholesalerNameError = string.Empty; } } }
        public string OwnerName { get => _ownerName; set => SetProperty(ref _ownerName, value); }
        public string Phone { get => _phone; set => SetProperty(ref _phone, value); }
        public string WhatsApp { get => _whatsApp; set => SetProperty(ref _whatsApp, value); }
        public string Email { get => _email; set { if (SetProperty(ref _email, value)) { EmailError = string.Empty; } } }
        public string Website { get => _website; set => SetProperty(ref _website, value); }
        public string Address { get => _address; set => SetProperty(ref _address, value); }
        public string City { get => _city; set => SetProperty(ref _city, value); }
        public string Country { get => _country; set => SetProperty(ref _country, value); }
        public string BusinessLicense { get => _businessLicense; set => SetProperty(ref _businessLicense, value); }
        public string TaxNumber { get => _taxNumber; set => SetProperty(ref _taxNumber, value); }
        public string DefaultCurrency { get => _defaultCurrency; set { if (SetProperty(ref _defaultCurrency, value)) { CurrencyError = string.Empty; } } }
        public string InvoiceFooter { get => _invoiceFooter; set => SetProperty(ref _invoiceFooter, value); }
        public string LogoPath { get => _logoPath; set => SetProperty(ref _logoPath, value); }
        public string AuthorizedSignaturePath { get => _authorizedSignaturePath; set => SetProperty(ref _authorizedSignaturePath, value); }
        public string CreatedAtDisplay { get => _createdAtDisplay; set => SetProperty(ref _createdAtDisplay, value); }
        public string UpdatedAtDisplay { get => _updatedAtDisplay; set => SetProperty(ref _updatedAtDisplay, value); }
        public bool IsActive { get => _isActive; set => SetProperty(ref _isActive, value); }

        public bool IsLoading
        {
            get => _isLoading;
            private set
            {
                if (SetProperty(ref _isLoading, value))
                {
                    OnPropertyChanged(nameof(IsBusy));
                    RaiseCommandStates();
                }
            }
        }

        public bool IsSaving
        {
            get => _isSaving;
            private set
            {
                if (SetProperty(ref _isSaving, value))
                {
                    OnPropertyChanged(nameof(IsBusy));
                    RaiseCommandStates();
                }
            }
        }

        public bool IsBusy => IsLoading || IsSaving;

        public string StatusMessage { get => _statusMessage; private set => SetProperty(ref _statusMessage, value); }
        public bool IsStatusError { get => _isStatusError; private set => SetProperty(ref _isStatusError, value); }

        public string WholesalerNameError { get => _wholesalerNameError; private set => SetProperty(ref _wholesalerNameError, value); }
        public string EmailError { get => _emailError; private set => SetProperty(ref _emailError, value); }
        public string CurrencyError { get => _currencyError; private set => SetProperty(ref _currencyError, value); }

        public ImageSource? LogoPreview { get => _logoPreview; private set => SetProperty(ref _logoPreview, value); }
        public ImageSource? SignaturePreview { get => _signaturePreview; private set => SetProperty(ref _signaturePreview, value); }

        public async Task LoadAsync()
        {
            try
            {
                IsLoading = true;
                ClearValidation();
                SetStatus("Loading wholesaler profile...", false);

                WholesalerProfile profile = await _profileService.GetProfileAsync();
                _loadedProfile = profile;
                ApplyProfileToFields(profile);
                SetStatus("Wholesaler profile loaded.", false);
            }
            catch (Exception ex)
            {
                SetStatus(ToUserMessage(ex, "Unable to load the wholesaler profile."), true);
            }
            finally
            {
                IsLoading = false;
            }
        }

        private async Task SaveAsync()
        {
            if (_loadedProfile is null)
            {
                SetStatus("The profile has not been loaded yet. Please reload and try again.", true);
                return;
            }

            if (!ValidateInputs())
            {
                SetStatus("Please correct the highlighted fields before saving.", true);
                return;
            }

            try
            {
                IsSaving = true;
                SetStatus("Saving wholesaler profile...", false);

                WholesalerProfile profile = BuildProfileForSave();
                await _profileService.SaveProfileAsync(profile);

                _loadedProfile.CreatedAt = profile.CreatedAt;
                _loadedProfile.UpdatedAt = profile.UpdatedAt;
                CreatedAtDisplay = FormatDate(_loadedProfile.CreatedAt);
                UpdatedAtDisplay = FormatDate(_loadedProfile.UpdatedAt);

                SetStatus("Wholesaler profile saved successfully.", false);
            }
            catch (Exception ex)
            {
                SetStatus(ToUserMessage(ex, "Unable to save the wholesaler profile."), true);
            }
            finally
            {
                IsSaving = false;
            }
        }

        private void BrowseLogo()
        {
            string? selected = PickImageFile("Select Wholesaler Logo");
            if (selected is null) return;

            try
            {
                string relative = _assetStorageService.StoreAsset(selected, "logo");
                LogoPath = relative;
                LogoPreview = LoadPreview(relative);
                SetStatus("Logo selected. Save the profile to keep this change.", false);
            }
            catch (Exception ex)
            {
                SetStatus(ToUserMessage(ex, "Unable to select the logo image."), true);
            }
        }

        private void BrowseSignature()
        {
            string? selected = PickImageFile("Select Authorized Signature");
            if (selected is null) return;

            try
            {
                string relative = _assetStorageService.StoreAsset(selected, "signature");
                AuthorizedSignaturePath = relative;
                SignaturePreview = LoadPreview(relative);
                SetStatus("Signature selected. Save the profile to keep this change.", false);
            }
            catch (Exception ex)
            {
                SetStatus(ToUserMessage(ex, "Unable to select the signature image."), true);
            }
        }

        private bool ValidateInputs()
        {
            ClearValidation();
            bool valid = true;

            if (string.IsNullOrWhiteSpace(WholesalerName))
            {
                WholesalerNameError = "Wholesaler name is required.";
                valid = false;
            }

            string currency = (DefaultCurrency ?? string.Empty).Trim();
            if (currency.Length != 3)
            {
                CurrencyError = "Currency must be a 3-letter code (e.g., AFN).";
                valid = false;
            }

            string email = (Email ?? string.Empty).Trim();
            if (!string.IsNullOrWhiteSpace(email))
            {
                try { _ = new System.Net.Mail.MailAddress(email); }
                catch (FormatException)
                {
                    EmailError = "Enter a valid email address.";
                    valid = false;
                }
            }

            return valid;
        }

        private void ClearValidation()
        {
            WholesalerNameError = string.Empty;
            EmailError = string.Empty;
            CurrencyError = string.Empty;
        }

        private WholesalerProfile BuildProfileForSave()
        {
            return new WholesalerProfile
            {
                Id = WholesalerProfileService.SingletonId,
                WholesalerName = (WholesalerName ?? string.Empty).Trim(),
                OwnerName = NullIfEmpty(OwnerName),
                LogoPath = NullIfEmpty(LogoPath),
                Phone = NullIfEmpty(Phone),
                WhatsApp = NullIfEmpty(WhatsApp),
                Email = NullIfEmpty(Email),
                Address = NullIfEmpty(Address),
                City = NullIfEmpty(City),
                Country = NullIfEmpty(Country),
                BusinessLicense = NullIfEmpty(BusinessLicense),
                TaxNumber = NullIfEmpty(TaxNumber),
                DefaultCurrency = (DefaultCurrency ?? string.Empty).Trim().ToUpperInvariant(),
                InvoiceFooter = NullIfEmpty(InvoiceFooter),
                AuthorizedSignaturePath = NullIfEmpty(AuthorizedSignaturePath),
                Website = NullIfEmpty(Website),
                IsActive = IsActive,
                CreatedAt = _loadedProfile?.CreatedAt ?? default
            };
        }

        private void ApplyProfileToFields(WholesalerProfile profile)
        {
            WholesalerName = profile.WholesalerName ?? string.Empty;
            OwnerName = profile.OwnerName ?? string.Empty;
            Phone = profile.Phone ?? string.Empty;
            WhatsApp = profile.WhatsApp ?? string.Empty;
            Email = profile.Email ?? string.Empty;
            Website = profile.Website ?? string.Empty;
            Address = profile.Address ?? string.Empty;
            City = profile.City ?? string.Empty;
            Country = profile.Country ?? string.Empty;
            BusinessLicense = profile.BusinessLicense ?? string.Empty;
            TaxNumber = profile.TaxNumber ?? string.Empty;
            DefaultCurrency = string.IsNullOrWhiteSpace(profile.DefaultCurrency) ? "AFN" : profile.DefaultCurrency;
            InvoiceFooter = profile.InvoiceFooter ?? string.Empty;
            LogoPath = profile.LogoPath ?? string.Empty;
            AuthorizedSignaturePath = profile.AuthorizedSignaturePath ?? string.Empty;
            IsActive = profile.IsActive;
            CreatedAtDisplay = FormatDate(profile.CreatedAt);
            UpdatedAtDisplay = FormatDate(profile.UpdatedAt);
            LogoPreview = LoadPreview(profile.LogoPath);
            SignaturePreview = LoadPreview(profile.AuthorizedSignaturePath);
        }

        private ImageSource? LoadPreview(string? relativePath)
        {
            try
            {
                string? fullPath = _assetStorageService.ResolveAssetPath(relativePath);
                if (string.IsNullOrWhiteSpace(fullPath) || !File.Exists(fullPath))
                {
                    return null;
                }

                var bitmap = new BitmapImage();
                bitmap.BeginInit();
                bitmap.CacheOption = BitmapCacheOption.OnLoad;
                bitmap.UriSource = new Uri(fullPath, UriKind.Absolute);
                bitmap.EndInit();
                bitmap.Freeze();
                return bitmap;
            }
            catch
            {
                // A missing/invalid preview should not block profile editing.
                return null;
            }
        }

        private static string? PickImageFile(string title)
        {
            var dialog = new OpenFileDialog
            {
                Title = title,
                Filter = "Image Files (*.png;*.jpg;*.jpeg;*.bmp)|*.png;*.jpg;*.jpeg;*.bmp",
                CheckFileExists = true,
                Multiselect = false
            };

            return dialog.ShowDialog() == true ? dialog.FileName : null;
        }

        private static string? NullIfEmpty(string? value)
        {
            return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        }

        private static string FormatDate(DateTime? value)
        {
            if (!value.HasValue || value.Value == default)
            {
                return "-";
            }

            DateTime dt = value.Value;
            if (dt.Kind == DateTimeKind.Utc)
            {
                dt = dt.ToLocalTime();
            }

            return dt.ToString("yyyy-MM-dd HH:mm:ss");
        }

        private static string FormatDate(DateTime value)
        {
            return FormatDate((DateTime?)value);
        }

        private void SetStatus(string message, bool isError)
        {
            StatusMessage = message;
            IsStatusError = isError;
        }

        private void RaiseCommandStates()
        {
            SaveCommand.RaiseCanExecuteChanged();
            BrowseLogoCommand.RaiseCanExecuteChanged();
            BrowseSignatureCommand.RaiseCanExecuteChanged();
            RefreshCommand.RaiseCanExecuteChanged();
        }

        private static string ToUserMessage(Exception ex, string fallback)
        {
            // Keep messages user-safe; do not expose connection strings or internal paths.
            if (ex is InvalidOperationException || ex is ArgumentException || ex is FileNotFoundException)
            {
                return ex.Message;
            }

            return fallback + " Please verify the rehearsal database connection and try again.";
        }
    }
}
