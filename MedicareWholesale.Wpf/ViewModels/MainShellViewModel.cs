using MedicareWholesale.Wpf.Services;
using MedicareWholesale.Wpf.Views;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;

namespace MedicareWholesale.Wpf.ViewModels
{
    public sealed class MainShellViewModel : ViewModelBase, IDisposable
    {
        private readonly CurrentUserContext _userContext;
        private readonly AuthenticationService _authService;
        private readonly PermissionService _permissionService;
        private AuthorizedCompany? _selectedCompany;
        private string _statusMessage = "Ready.";
        private bool _disposed;

        public MainShellViewModel(CurrentUserContext userContext, AuthenticationService authService, PermissionService permissionService)
        {
            _userContext = userContext;
            _authService = authService;
            _permissionService = permissionService;
            AuthorizedCompanies = new ObservableCollection<AuthorizedCompany>(_userContext.CurrentUser?.AuthorizedCompanies ?? Enumerable.Empty<AuthorizedCompany>());
            _selectedCompany = _userContext.SelectedCompany;

            OpenWholesalerProfileCommand = new RelayCommand(_ => OpenWholesalerProfile(), _ => _permissionService.Can("settings.manage") || _userContext.CurrentUser?.IsGlobalAdmin == true);
            OpenCompaniesCommand = new RelayCommand(_ => OpenCompanies(), _ => _permissionService.Can("companies.view"));
            OpenSuppliersCommand = new RelayCommand(_ => OpenSuppliers(), _ => CanManageSuppliers);
            OpenCustomersCommand = new RelayCommand(_ => OpenCustomers(), _ => CanManageCustomers);
            OpenMedicinesCommand = new RelayCommand(_ => OpenMedicines(), _ => _permissionService.Can("medicines.view"));
            OpenCategoriesCommand = new RelayCommand(_ => OpenCategories(), _ => _permissionService.Can("medicines.view"));
            OpenWarehousesCommand = new RelayCommand(_ => OpenWarehouses(), _ => _permissionService.Can("inventory.view"));
            OpenBatchesCommand = new RelayCommand(_ => OpenBatches(), _ => _permissionService.Can("inventory.view"));
            OpenInventoryCommand = new RelayCommand(_ => OpenInventory(), _ => _permissionService.Can("inventory.view"));
            OpenStockPostingCommand = new RelayCommand(_ => OpenStockPosting(), _ => CanPostInventory);
            OpenTransactionHistoryCommand = new RelayCommand(_ => OpenTransactionHistory(), _ => CanViewInventoryHistory);
            OpenUsersCommand = new RelayCommand(_ => OpenUsers(), _ => _permissionService.Can("users.view"));
            OpenSettingsCommand = new RelayCommand(_ => StatusMessage = "Settings module will be expanded in a future phase.");
            ShowDashboardCommand = new RelayCommand(_ => StatusMessage = "Dashboard overview is active.");
            LogoutCommand = new AsyncRelayCommand(_ => LogoutAsync());

            _userContext.Changed += OnUserContextChanged;
        }

        public event System.EventHandler? LogoutRequested;

        public string DisplayName => _userContext.CurrentUser?.DisplayName ?? "";
        public string RoleSummary => _userContext.CurrentUser is null ? "" : string.Join(", ", _userContext.CurrentUser.Roles);
        public bool CanManageUsers => _permissionService.Can("users.view");
        public bool CanManageSuppliers => _permissionService.Can("suppliers.view");
        public bool CanManageCustomers => _permissionService.Can("customers.view");

        public bool CanPostInventory =>
            _permissionService.Can("inventory.transactions.post") ||
            _permissionService.Can("inventory.transactions.adjust") ||
            _permissionService.Can("inventory.transactions.reverse");

        public bool CanViewInventoryHistory => _permissionService.Can("inventory.transactions.view");
        public ObservableCollection<AuthorizedCompany> AuthorizedCompanies { get; }
        public AuthorizedCompany? SelectedCompany
        {
            get => _selectedCompany;
            set
            {
                if (value is null)
                {
                    SetProperty(ref _selectedCompany, null);
                    return;
                }

                if (ReferenceEquals(_selectedCompany, value))
                {
                    return;
                }

                AuthorizedCompany? previous = _selectedCompany;

                try
                {
                    // Validate against the authorized snapshot before committing the UI value.
                    _userContext.SetSelectedCompany(value.CompanyId);
                    SetProperty(ref _selectedCompany, value);
                    StatusMessage = $"Active company: {value.CompanyName}";
                }
                catch (System.Exception ex)
                {
                    // Keep the previous valid selection and push it back to the bound control.
                    _selectedCompany = previous;
                    OnPropertyChanged(nameof(SelectedCompany));
                    MessageBox.Show(
                        ToSelectionErrorMessage(ex),
                        "Company Access",
                        MessageBoxButton.OK,
                        MessageBoxImage.Warning);
                }
            }
        }
        public string StatusMessage { get => _statusMessage; private set => SetProperty(ref _statusMessage, value); }
        public string AccessNote => _userContext.CurrentUser?.IsGlobalAdmin == true
            ? "Global administrator: access to all active companies."
            : "Access is limited to companies assigned to your user account.";

        public RelayCommand OpenWholesalerProfileCommand { get; }
        public RelayCommand OpenCompaniesCommand { get; }
        public RelayCommand OpenSuppliersCommand { get; }
        public RelayCommand OpenCustomersCommand { get; }
        public RelayCommand OpenMedicinesCommand { get; }
        public RelayCommand OpenCategoriesCommand { get; }
        public RelayCommand OpenWarehousesCommand { get; }
        public RelayCommand OpenBatchesCommand { get; }
        public RelayCommand OpenInventoryCommand { get; }
        public RelayCommand OpenStockPostingCommand { get; }
        public RelayCommand OpenTransactionHistoryCommand { get; }
        public RelayCommand OpenUsersCommand { get; }
        public RelayCommand ShowDashboardCommand { get; }
        public RelayCommand OpenSettingsCommand { get; }
        public AsyncRelayCommand LogoutCommand { get; }

        private void OpenWholesalerProfile()
        {
            if (!_permissionService.Can("settings.manage") && _userContext.CurrentUser?.IsGlobalAdmin != true)
            { MessageBox.Show("You do not have permission to manage settings.", "Access denied", MessageBoxButton.OK, MessageBoxImage.Warning); return; }
            var w = new WholesalerProfileWindow { Owner = Application.Current.MainWindow };
            w.ShowDialog();
        }
        private void OpenCompanies()
        {
            if (!_permissionService.Can("companies.view")) { Denied(); return; }
            var w = new CompanyWindow { Owner = Application.Current.MainWindow };
            w.ShowDialog();
        }
        private void OpenSuppliers()
        {
            if (!CanManageSuppliers) { Denied(); return; }
            var w = AppServices.CreateSupplierWindow();
            w.Owner = Application.Current.MainWindow;
            w.ShowDialog();
        }
        private void OpenCustomers()
        {
            if (!CanManageCustomers) { Denied(); return; }
            var w = AppServices.CreateCustomerWindow();
            w.Owner = Application.Current.MainWindow;
            w.ShowDialog();
        }
        private void OpenMedicines()
        {
            if (!_permissionService.Can("medicines.view")) { Denied(); return; }
            var w = AppServices.CreateMedicineWindow();
            w.Owner = Application.Current.MainWindow;
            w.ShowDialog();
        }
        private void OpenCategories()
        {
            if (!_permissionService.Can("medicines.view")) { Denied(); return; }
            var w = AppServices.CreateCategoryWindow();
            w.Owner = Application.Current.MainWindow;
            w.ShowDialog();
        }
        private void OpenWarehouses()
        {
            if (!_permissionService.Can("inventory.view")) { Denied(); return; }
            var w = AppServices.CreateWarehouseWindow();
            w.Owner = Application.Current.MainWindow;
            w.ShowDialog();
        }
        private void OpenBatches()
        {
            if (!_permissionService.Can("inventory.view")) { Denied(); return; }
            var w = AppServices.CreateBatchWindow();
            w.Owner = Application.Current.MainWindow;
            w.ShowDialog();
        }
        private void OpenInventory()
        {
            if (!_permissionService.Can("inventory.view")) { Denied(); return; }
            var w = AppServices.CreateInventoryWindow();
            w.Owner = Application.Current.MainWindow;
            w.ShowDialog();
        }
        private void OpenStockPosting()
        {
            if (!CanPostInventory) { Denied(); return; }
            var w = AppServices.CreateInventoryPostingWindow();
            w.Owner = Application.Current.MainWindow;
            w.ShowDialog();
        }

        private void OpenTransactionHistory()
        {
            if (!CanViewInventoryHistory) { Denied(); return; }
            var w = AppServices.CreateInventoryHistoryWindow();
            w.Owner = Application.Current.MainWindow;
            w.ShowDialog();
        }

        private void OpenUsers()
        {
            if (!_permissionService.Can("users.view")) { Denied(); return; }
            var w = AppServices.CreateUsersWindow();
            w.Owner = Application.Current.MainWindow;
            w.ShowDialog();
        }
        private static void Denied() => MessageBox.Show("You do not have permission to access this area.", "Access denied", MessageBoxButton.OK, MessageBoxImage.Warning);

        private async Task LogoutAsync()
        {
            await _authService.LogoutAsync();
            LogoutRequested?.Invoke(this, System.EventArgs.Empty);
        }

        private void OnUserContextChanged(object? sender, System.EventArgs e)
        {
            if (_disposed)
            {
                return;
            }

            System.Windows.Threading.Dispatcher? dispatcher = Application.Current?.Dispatcher;
            if (dispatcher is not null && !dispatcher.CheckAccess())
            {
                dispatcher.Invoke(SynchronizeWithContext);
            }
            else
            {
                SynchronizeWithContext();
            }
        }

        private void SynchronizeWithContext()
        {
            if (_disposed)
            {
                return;
            }

            IReadOnlyList<AuthorizedCompany> authorized =
                _userContext.CurrentUser?.AuthorizedCompanies ?? System.Array.Empty<AuthorizedCompany>();

            if (!CompaniesMatch(authorized))
            {
                AuthorizedCompanies.Clear();
                foreach (AuthorizedCompany company in authorized)
                {
                    AuthorizedCompanies.Add(company);
                }
            }

            AuthorizedCompany? contextSelection = _userContext.SelectedCompany;
            if (contextSelection is null)
            {
                if (_selectedCompany is not null)
                {
                    SetProperty(ref _selectedCompany, null, nameof(SelectedCompany));
                }
            }
            else
            {
                AuthorizedCompany? match = AuthorizedCompanies.FirstOrDefault(
                    c => c.CompanyId == contextSelection.CompanyId);

                if (match is null)
                {
                    // The context selection is no longer authorized/active; clear without
                    // silently choosing a replacement.
                    if (_selectedCompany is not null)
                    {
                        SetProperty(ref _selectedCompany, null, nameof(SelectedCompany));
                    }
                }
                else if (!ReferenceEquals(_selectedCompany, match))
                {
                    SetProperty(ref _selectedCompany, match, nameof(SelectedCompany));
                }
            }

            OnPropertyChanged(nameof(DisplayName));
            OnPropertyChanged(nameof(RoleSummary));
            OnPropertyChanged(nameof(CanManageUsers));
            OnPropertyChanged(nameof(CanManageSuppliers));
            OnPropertyChanged(nameof(CanManageCustomers));
            OnPropertyChanged(nameof(CanPostInventory));
            OnPropertyChanged(nameof(CanViewInventoryHistory));
            OnPropertyChanged(nameof(AccessNote));
            OpenSuppliersCommand.RaiseCanExecuteChanged();
            OpenCustomersCommand.RaiseCanExecuteChanged();
            OpenStockPostingCommand.RaiseCanExecuteChanged();
            OpenTransactionHistoryCommand.RaiseCanExecuteChanged();
        }

        private bool CompaniesMatch(IReadOnlyList<AuthorizedCompany> source)
        {
            if (AuthorizedCompanies.Count != source.Count)
            {
                return false;
            }

            for (int i = 0; i < source.Count; i++)
            {
                AuthorizedCompany current = AuthorizedCompanies[i];
                AuthorizedCompany expected = source[i];

                if (current.CompanyId != expected.CompanyId ||
                    !string.Equals(current.CompanyName, expected.CompanyName, System.StringComparison.Ordinal) ||
                    current.CanView != expected.CanView ||
                    current.CanCreate != expected.CanCreate ||
                    current.CanEdit != expected.CanEdit ||
                    current.CanDelete != expected.CanDelete)
                {
                    return false;
                }
            }

            return true;
        }

        private static string ToSelectionErrorMessage(System.Exception ex)
        {
            if (ex is System.InvalidOperationException || ex is System.ArgumentException)
            {
                return ex.Message;
            }

            return "The selected company could not be applied. Please choose another company.";
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _userContext.Changed -= OnUserContextChanged;
        }
    }
}
