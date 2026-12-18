using MedicareWholesale.Wpf.Models;
using MedicareWholesale.Wpf.Services;
using System.Collections.ObjectModel;
using System.Threading.Tasks;
using System.Windows;

namespace MedicareWholesale.Wpf.ViewModels
{
    public sealed class CustomerViewModel : ModuleViewModelBase
    {
        private readonly CustomerService _service;
        private Customer? _selectedCustomer;
        private string _searchText = string.Empty;
        private bool _includeInactive;
        private string _name = string.Empty;
        private string _contactPerson = string.Empty;
        private string _phone = string.Empty;
        private string _alternativePhone = string.Empty;
        private string _email = string.Empty;
        private string _address = string.Empty;
        private string _city = string.Empty;
        private string _country = string.Empty;
        private string _notes = string.Empty;
        private decimal _openingBalance;
        private decimal _currentBalance;
        private decimal _creditLimit;

        public CustomerViewModel(
            CustomerService service,
            CurrentUserContext userContext,
            PermissionService permissionService)
            : base(userContext, permissionService)
        {
            _service = service;
            Customers = new ObservableCollection<Customer>();

            RefreshCommand = new AsyncRelayCommand(_ => LoadAsync(), _ => !IsBusy);
            SearchCommand = new AsyncRelayCommand(_ => LoadAsync(), _ => !IsBusy);
            ClearFiltersCommand = new RelayCommand(_ => ClearFilters(), _ => !IsBusy);
            NewCommand = new RelayCommand(_ => StartNew(), _ => CanCreate && !IsBusy);
            ViewDetailsCommand = new RelayCommand(_ => ViewDetails(), _ => SelectedCustomer is not null && !IsBusy);
            SaveCommand = new AsyncRelayCommand(_ => SaveAsync(), _ => CanModify && !IsBusy);
            ActivateCommand = new AsyncRelayCommand(
                _ => SetActiveAsync(true),
                _ => CanDeactivate && !IsBusy && SelectedCustomer is { IsActive: false });
            DeactivateCommand = new AsyncRelayCommand(
                _ => SetActiveAsync(false),
                _ => CanDeactivate && !IsBusy && SelectedCustomer is { IsActive: true });
        }

        public ObservableCollection<Customer> Customers { get; }

        public bool CanCreate => PermissionService.Can("customers.create");
        public bool CanEdit => PermissionService.Can("customers.edit");
        public bool CanDeactivate => PermissionService.Can("customers.deactivate");
        public bool CanModify => CanCreate || CanEdit;

        public bool IsNew => SelectedCustomer is null;
        public bool IsEditing => SelectedCustomer is not null;
        public bool HasItems => Customers.Count > 0;

        public Visibility LoadingVisibility => IsLoading ? Visibility.Visible : Visibility.Collapsed;
        public Visibility EmptyVisibility => !IsLoading && !HasItems ? Visibility.Visible : Visibility.Collapsed;

        public Customer? SelectedCustomer
        {
            get => _selectedCustomer;
            set
            {
                if (SetProperty(ref _selectedCustomer, value))
                {
                    LoadFormFromSelection();
                    OnPropertyChanged(nameof(IsNew));
                    OnPropertyChanged(nameof(IsEditing));
                    RaiseCommandStates();
                }
            }
        }

        public string SearchText
        {
            get => _searchText;
            set => SetProperty(ref _searchText, value ?? string.Empty);
        }

        public bool IncludeInactive
        {
            get => _includeInactive;
            set => SetProperty(ref _includeInactive, value);
        }

        public string Name
        {
            get => _name;
            set => SetProperty(ref _name, value ?? string.Empty);
        }

        public string ContactPerson
        {
            get => _contactPerson;
            set => SetProperty(ref _contactPerson, value ?? string.Empty);
        }

        public string Phone
        {
            get => _phone;
            set => SetProperty(ref _phone, value ?? string.Empty);
        }

        public string AlternativePhone
        {
            get => _alternativePhone;
            set => SetProperty(ref _alternativePhone, value ?? string.Empty);
        }

        public string Email
        {
            get => _email;
            set => SetProperty(ref _email, value ?? string.Empty);
        }

        public string Address
        {
            get => _address;
            set => SetProperty(ref _address, value ?? string.Empty);
        }

        public string City
        {
            get => _city;
            set => SetProperty(ref _city, value ?? string.Empty);
        }

        public string Country
        {
            get => _country;
            set => SetProperty(ref _country, value ?? string.Empty);
        }

        public string Notes
        {
            get => _notes;
            set => SetProperty(ref _notes, value ?? string.Empty);
        }

        /// <summary>Master-data input; editable only while creating a customer.</summary>
        public decimal OpeningBalance
        {
            get => _openingBalance;
            set => SetProperty(ref _openingBalance, value < 0 ? 0 : value);
        }

        /// <summary>System-owned display value; never accepted as an edit input.</summary>
        public decimal CurrentBalance
        {
            get => _currentBalance;
            set => SetProperty(ref _currentBalance, value);
        }

        public decimal CreditLimit
        {
            get => _creditLimit;
            set => SetProperty(ref _creditLimit, value < 0 ? 0 : value);
        }

        public AsyncRelayCommand RefreshCommand { get; }
        public AsyncRelayCommand SearchCommand { get; }
        public RelayCommand ClearFiltersCommand { get; }
        public RelayCommand NewCommand { get; }
        public RelayCommand ViewDetailsCommand { get; }
        public AsyncRelayCommand SaveCommand { get; }
        public AsyncRelayCommand ActivateCommand { get; }
        public AsyncRelayCommand DeactivateCommand { get; }

        public async Task LoadAsync()
        {
            if (!ResolveActiveCompany())
            {
                SetStatus("Select an active company in the main window to manage customers.", isError: true);
                return;
            }

            try
            {
                IsLoading = true;
                SetStatus("Loading customers...");

                var items = await _service.SearchAsync(CompanyId, SearchText, IncludeInactive);
                Customers.Clear();
                foreach (Customer item in items)
                {
                    Customers.Add(item);
                }

                OnPropertyChanged(nameof(HasItems));
                OnPropertyChanged(nameof(EmptyVisibility));

                StartNew();
                SetStatus($"{Customers.Count} customer{(Customers.Count == 1 ? "" : "s")} loaded for {CompanyName}.");
            }
            catch (System.Exception ex)
            {
                HandleException(ex);
            }
            finally
            {
                IsLoading = false;
                OnPropertyChanged(nameof(EmptyVisibility));
                RaiseCommandStates();
            }
        }

        private void ClearFilters()
        {
            SearchText = string.Empty;
            IncludeInactive = false;
            _ = LoadAsync();
        }

        private void StartNew()
        {
            SelectedCustomer = null;
            Name = string.Empty;
            ContactPerson = string.Empty;
            Phone = string.Empty;
            AlternativePhone = string.Empty;
            Email = string.Empty;
            Address = string.Empty;
            City = string.Empty;
            Country = string.Empty;
            Notes = string.Empty;
            OpeningBalance = 0m;
            CurrentBalance = 0m;
            CreditLimit = 0m;
            SetStatus("Enter customer details and save.");
        }

        private void ViewDetails()
        {
            if (SelectedCustomer is null)
            {
                return;
            }

            LoadFormFromSelection();
            SetStatus($"Viewing details for {SelectedCustomer.Name}.");
        }

        private async Task SaveAsync()
        {
            if (!HasActiveCompany)
            {
                SetStatus("Select an active company first.", isError: true);
                return;
            }

            if (string.IsNullOrWhiteSpace(Name))
            {
                SetStatus("Customer name is required.", isError: true);
                return;
            }

            try
            {
                IsSaving = true;

                var input = new Customer
                {
                    CustomerId = SelectedCustomer?.CustomerId ?? 0,
                    RowVersion = SelectedCustomer?.RowVersion,
                    Name = Name,
                    ContactPerson = ContactPerson,
                    Phone = Phone,
                    AlternativePhone = AlternativePhone,
                    Email = Email,
                    Address = Address,
                    City = City,
                    Country = Country,
                    Notes = Notes,
                    OpeningBalance = IsNew ? OpeningBalance : SelectedCustomer!.OpeningBalance,
                    CurrentBalance = IsNew ? OpeningBalance : SelectedCustomer!.CurrentBalance,
                    CreditLimit = CreditLimit
                };

                ServiceResult<Customer> result = IsNew
                    ? await _service.CreateAsync(CompanyId, input)
                    : await _service.UpdateAsync(CompanyId, input);

                if (!result.Success)
                {
                    SetStatus(result.Message, isError: true);
                    return;
                }

                StartNew();
                await LoadAsync();
                SetStatus(result.Message);
            }
            catch (System.Exception ex)
            {
                HandleException(ex);
            }
            finally
            {
                IsSaving = false;
                RaiseCommandStates();
            }
        }

        private async Task SetActiveAsync(bool isActive)
        {
            if (SelectedCustomer is null)
            {
                return;
            }

            try
            {
                IsSaving = true;
                ServiceResult<Customer> result =
                    await _service.SetActiveAsync(CompanyId, SelectedCustomer.CustomerId, isActive);

                if (!result.Success)
                {
                    SetStatus(result.Message, isError: true);
                    return;
                }

                await LoadAsync();
                SetStatus(result.Message);
            }
            catch (System.Exception ex)
            {
                HandleException(ex);
            }
            finally
            {
                IsSaving = false;
                RaiseCommandStates();
            }
        }

        private void LoadFormFromSelection()
        {
            if (SelectedCustomer is null)
            {
                return;
            }

            Name = SelectedCustomer.Name;
            ContactPerson = SelectedCustomer.ContactPerson ?? string.Empty;
            Phone = SelectedCustomer.Phone ?? string.Empty;
            AlternativePhone = SelectedCustomer.AlternativePhone ?? string.Empty;
            Email = SelectedCustomer.Email ?? string.Empty;
            Address = SelectedCustomer.Address ?? string.Empty;
            City = SelectedCustomer.City ?? string.Empty;
            Country = SelectedCustomer.Country ?? string.Empty;
            Notes = SelectedCustomer.Notes ?? string.Empty;
            OpeningBalance = SelectedCustomer.OpeningBalance;
            CurrentBalance = SelectedCustomer.CurrentBalance;
            CreditLimit = SelectedCustomer.CreditLimit;
        }

        protected override void RaiseCommandStates()
        {
            RefreshCommand.RaiseCanExecuteChanged();
            SearchCommand.RaiseCanExecuteChanged();
            ClearFiltersCommand.RaiseCanExecuteChanged();
            NewCommand.RaiseCanExecuteChanged();
            ViewDetailsCommand.RaiseCanExecuteChanged();
            SaveCommand.RaiseCanExecuteChanged();
            ActivateCommand.RaiseCanExecuteChanged();
            DeactivateCommand.RaiseCanExecuteChanged();
            OnPropertyChanged(nameof(LoadingVisibility));
        }
    }
}
