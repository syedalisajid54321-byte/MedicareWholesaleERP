using MedicareWholesale.Wpf.Models;
using MedicareWholesale.Wpf.Services;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;

namespace MedicareWholesale.Wpf.ViewModels
{
    /// <summary>
    /// MVVM state for Company Management. This ViewModel contains no database access;
    /// CompanyService remains the authoritative permission and data-access boundary.
    /// </summary>
    public sealed class CompanyViewModel : ViewModelBase
    {
        private const string ViewCompaniesPermission = "companies.view";
        private const string CreateCompanyPermission = "companies.create";
        private const string EditCompanyPermission = "companies.edit";
        private const string DeactivateCompanyPermission = "companies.deactivate";

        private readonly CompanyService _companyService;
        private readonly PermissionService _permissionService;
        private readonly CurrentUserContext _userContext;

        private Company? _selectedCompany;
        private string _companyName = string.Empty;
        private string _ownerName = string.Empty;
        private string _phone = string.Empty;
        private string _address = string.Empty;
        private string _email = string.Empty;
        private string _licenseNumber = string.Empty;
        private string _currency = "AFN";
        private bool _isActive = true;
        private bool _isLoading;
        private bool _isSaving;
        private string _statusMessage = "Load companies to begin.";
        private bool _isStatusError;
        private bool _isLoadingAudit;

        public CompanyViewModel(
            CompanyService companyService,
            PermissionService permissionService,
            CurrentUserContext userContext)
        {
            _companyService = companyService ?? throw new System.ArgumentNullException(nameof(companyService));
            _permissionService = permissionService ?? throw new System.ArgumentNullException(nameof(permissionService));
            _userContext = userContext ?? throw new System.ArgumentNullException(nameof(userContext));

            Companies = new ObservableCollection<Company>();
            AuditHistory = new ObservableCollection<CompanyAuditLog>();

            RefreshCommand = new AsyncRelayCommand(_ => LoadAsync(), _ => CanViewCompanies && !IsBusy);
            CreateCommand = new AsyncRelayCommand(_ => CreateAsync(), _ => CanCreateCompany && !IsBusy);
            UpdateCommand = new AsyncRelayCommand(_ => UpdateAsync(), _ => CanEditCompany && !IsBusy && SelectedCompany is not null);
            ActivateCommand = new AsyncRelayCommand(_ => ActivateAsync(), _ => CanToggleCompanyStatus && !IsBusy && SelectedCompany is not null && !SelectedCompany.IsActive);
            DeactivateCommand = new AsyncRelayCommand(_ => DeactivateAsync(), _ => CanToggleCompanyStatus && !IsBusy && SelectedCompany is not null && SelectedCompany.IsActive);
            ClearFormCommand = new RelayCommand(_ => ClearForm(), _ => !IsBusy);
        }

        public ObservableCollection<Company> Companies { get; }

        public ObservableCollection<CompanyAuditLog> AuditHistory { get; }

        public bool IsLoadingAudit
        {
            get => _isLoadingAudit;
            private set => SetProperty(ref _isLoadingAudit, value);
        }

        public Company? SelectedCompany
        {
            get => _selectedCompany;
            set
            {
                if (SetProperty(ref _selectedCompany, value))
                {
                    OnSelectedCompanyChanged();
                }
            }
        }

        public string CompanyName { get => _companyName; set => SetProperty(ref _companyName, value ?? string.Empty); }
        public string OwnerName { get => _ownerName; set => SetProperty(ref _ownerName, value ?? string.Empty); }
        public string Phone { get => _phone; set => SetProperty(ref _phone, value ?? string.Empty); }
        public string Address { get => _address; set => SetProperty(ref _address, value ?? string.Empty); }
        public string Email { get => _email; set => SetProperty(ref _email, value ?? string.Empty); }
        public string LicenseNumber { get => _licenseNumber; set => SetProperty(ref _licenseNumber, value ?? string.Empty); }
        public string Currency { get => _currency; set => SetProperty(ref _currency, value ?? string.Empty); }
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

        public bool CanViewCompanies => _userContext.IsAuthenticated && _permissionService.Can(ViewCompaniesPermission);
        public bool CanCreateCompany => _userContext.IsAuthenticated && _permissionService.Can(CreateCompanyPermission);
        public bool CanEditCompany => _userContext.IsAuthenticated && _permissionService.Can(EditCompanyPermission);
        public bool CanToggleCompanyStatus => _userContext.IsAuthenticated && _permissionService.Can(DeactivateCompanyPermission);

        public AsyncRelayCommand RefreshCommand { get; }
        public AsyncRelayCommand CreateCommand { get; }
        public AsyncRelayCommand UpdateCommand { get; }
        public AsyncRelayCommand ActivateCommand { get; }
        public AsyncRelayCommand DeactivateCommand { get; }
        public RelayCommand ClearFormCommand { get; }

        public async Task LoadAsync()
            => await LoadAsync(null, null);

        private async Task LoadAsync(int? preferredCompanyId, string? successStatus = null)
        {
            if (!CanViewCompanies)
            {
                SetStatus("You do not have permission to view companies.", true);
                return;
            }

            try
            {
                IsLoading = true;
                SetStatus("Loading companies...", false);

                int? previousId = preferredCompanyId ?? SelectedCompany?.Id;
                var companies = await _companyService.GetAllAsync();

                Companies.Clear();
                foreach (Company company in companies)
                {
                    Companies.Add(company);
                }

                Company? preferred = previousId.HasValue
                    ? Companies.FirstOrDefault(c => c.Id == previousId.Value)
                    : Companies.FirstOrDefault();

                SelectedCompany = preferred;

                if (!string.IsNullOrWhiteSpace(successStatus))
                {
                    SetStatus(successStatus, false);
                }
                else
                {
                    SetStatus(Companies.Count == 0 ? "No companies found." : "Companies loaded.", false);
                }
            }
            catch (System.Exception ex)
            {
                SetStatus(ToUserMessage(ex, "Unable to load companies."), true);
            }
            finally
            {
                IsLoading = false;
            }
        }

        private async Task CreateAsync()
        {
            if (!CanCreateCompany)
            {
                SetStatus("You do not have permission to create companies.", true);
                return;
            }

            try
            {
                IsSaving = true;
                SetStatus("Creating company...", false);

                Company draft = BuildDraftForCreate();
                CompanyOperationResult result = await _companyService.CreateAsync(draft);

                if (!result.Success)
                {
                    SetStatus(result.Message, true);
                    return;
                }

                int? createdId = result.Company?.Id;
                ClearForm();
                await LoadAsync(createdId, result.Message);
            }
            catch (System.Exception ex)
            {
                SetStatus(ToUserMessage(ex, "Unable to create the company."), true);
            }
            finally
            {
                IsSaving = false;
            }
        }

        private async Task UpdateAsync()
        {
            if (!CanEditCompany)
            {
                SetStatus("You do not have permission to edit companies.", true);
                return;
            }

            if (SelectedCompany is null)
            {
                SetStatus("Select a company to update.", true);
                return;
            }

            int selectedId = SelectedCompany.Id;

            try
            {
                IsSaving = true;
                SetStatus("Updating company...", false);

                Company draft = BuildDraftForUpdate(SelectedCompany);
                CompanyOperationResult result = await _companyService.UpdateAsync(draft);

                if (!result.Success)
                {
                    SetStatus(result.Message, true);
                    return;
                }

                await LoadAsync(selectedId, result.Message);
            }
            catch (System.Exception ex)
            {
                SetStatus(ToUserMessage(ex, "Unable to update the company."), true);
            }
            finally
            {
                IsSaving = false;
            }
        }

        private async Task ActivateAsync()
        {
            if (!CanToggleCompanyStatus)
            {
                SetStatus("You do not have permission to change company status.", true);
                return;
            }

            if (SelectedCompany is null)
            {
                SetStatus("Select a company to activate.", true);
                return;
            }

            int selectedId = SelectedCompany.Id;

            try
            {
                IsSaving = true;
                SetStatus("Activating company...", false);

                CompanyOperationResult result = await _companyService.ActivateAsync(selectedId);

                if (!result.Success)
                {
                    SetStatus(result.Message, true);
                    return;
                }

                await LoadAsync(selectedId, result.Message);
            }
            catch (System.Exception ex)
            {
                SetStatus(ToUserMessage(ex, "Unable to activate the company."), true);
            }
            finally
            {
                IsSaving = false;
            }
        }

        private async Task DeactivateAsync()
        {
            if (!CanToggleCompanyStatus)
            {
                SetStatus("You do not have permission to change company status.", true);
                return;
            }

            if (SelectedCompany is null)
            {
                SetStatus("Select a company to deactivate.", true);
                return;
            }

            int selectedId = SelectedCompany.Id;

            try
            {
                IsSaving = true;
                SetStatus("Deactivating company...", false);

                CompanyOperationResult result = await _companyService.DeactivateAsync(selectedId);

                if (!result.Success)
                {
                    SetStatus(result.Message, true);
                    return;
                }

                // Deactivation succeeded: remove the company from the in-memory authorized
                // snapshot and clear the session selection if it pointed at this company.
                _userContext.InvalidateCompany(selectedId);
                await LoadAsync(selectedId, result.Message);
            }
            catch (System.Exception ex)
            {
                SetStatus(ToUserMessage(ex, "Unable to deactivate the company."), true);
            }
            finally
            {
                IsSaving = false;
            }
        }

        public void ClearForm()
        {
            CompanyName = string.Empty;
            OwnerName = string.Empty;
            Phone = string.Empty;
            Address = string.Empty;
            Email = string.Empty;
            LicenseNumber = string.Empty;
            Currency = "AFN";
            IsActive = true;
            SetStatus("Form cleared.", false);
        }

        private void OnSelectedCompanyChanged()
        {
            RaiseCommandStates();

            if (SelectedCompany is null)
            {
                ClearForm();
                AuditHistory.Clear();
                return;
            }

            Company company = SelectedCompany;
            CompanyName = company.CompanyName ?? string.Empty;
            OwnerName = company.OwnerName ?? string.Empty;
            Phone = company.Phone ?? string.Empty;
            Address = company.Address ?? string.Empty;
            Email = company.Email ?? string.Empty;
            LicenseNumber = company.LicenseNumber ?? string.Empty;
            Currency = string.IsNullOrWhiteSpace(company.Currency) ? "AFN" : company.Currency;
            IsActive = company.IsActive;

            _ = LoadAuditHistoryAsync(company.Id);
        }

        private async Task LoadAuditHistoryAsync(int companyId)
        {
            try
            {
                IsLoadingAudit = true;
                var entries = await _companyService.GetAuditHistoryAsync(companyId);

                AuditHistory.Clear();
                foreach (CompanyAuditLog entry in entries)
                {
                    AuditHistory.Add(entry);
                }
            }
            catch (System.Exception)
            {
                // Audit history is supplementary; keep the main management screen usable if it
                // cannot be loaded and do not replace the primary operation status.
                AuditHistory.Clear();
            }
            finally
            {
                IsLoadingAudit = false;
            }
        }

        private Company BuildDraftForCreate()
        {
            return new Company
            {
                WholesalerProfileId = SelectedCompany?.WholesalerProfileId ?? WholesalerProfileService.SingletonId,
                CompanyName = CompanyName,
                OwnerName = OwnerName,
                Phone = Phone,
                Address = Address,
                Email = Email,
                LicenseNumber = LicenseNumber,
                Currency = Currency,
                IsActive = IsActive
            };
        }

        private Company BuildDraftForUpdate(Company selected)
        {
            // Editable business fields come from the form; identity/concurrency/audit fields
            // come from the selected record. CompanyService enforces business rules and
            // preserves WholesalerProfileId/CreatedAt/IsActive on update.
            return new Company
            {
                Id = selected.Id,
                WholesalerProfileId = selected.WholesalerProfileId,
                CompanyName = CompanyName,
                OwnerName = OwnerName,
                Phone = Phone,
                Address = Address,
                Email = Email,
                LicenseNumber = LicenseNumber,
                Currency = Currency,
                IsActive = selected.IsActive,
                CreatedAt = selected.CreatedAt,
                UpdatedAt = selected.UpdatedAt,
                RowVersion = selected.RowVersion
            };
        }

        private void SetStatus(string message, bool isError)
        {
            StatusMessage = message;
            IsStatusError = isError;
        }

        private void RaiseCommandStates()
        {
            RefreshCommand.RaiseCanExecuteChanged();
            CreateCommand.RaiseCanExecuteChanged();
            UpdateCommand.RaiseCanExecuteChanged();
            ActivateCommand.RaiseCanExecuteChanged();
            DeactivateCommand.RaiseCanExecuteChanged();
            ClearFormCommand.RaiseCanExecuteChanged();

            OnPropertyChanged(nameof(CanViewCompanies));
            OnPropertyChanged(nameof(CanCreateCompany));
            OnPropertyChanged(nameof(CanEditCompany));
            OnPropertyChanged(nameof(CanToggleCompanyStatus));
        }

        private static string ToUserMessage(System.Exception ex, string fallback)
        {
            if (ex is System.InvalidOperationException || ex is System.ArgumentException)
            {
                return ex.Message;
            }

            return fallback;
        }
    }
}
