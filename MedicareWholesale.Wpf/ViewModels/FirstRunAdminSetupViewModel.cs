using MedicareWholesale.Wpf.Services;
using System;
using System.Threading.Tasks;

namespace MedicareWholesale.Wpf.ViewModels
{
    public sealed class FirstRunAdminSetupViewModel : ViewModelBase
    {
        private readonly AdminBootstrapService _bootstrapService;
        private string _displayName = string.Empty;
        private string _username = string.Empty;
        private string _password = string.Empty;
        private string _confirmPassword = string.Empty;
        private string _errorMessage = string.Empty;
        private string _successMessage = string.Empty;
        private bool _hasError;
        private bool _hasSuccess;
        private bool _isBusy;

        public FirstRunAdminSetupViewModel(AdminBootstrapService bootstrapService)
        {
            _bootstrapService = bootstrapService;
            CreateAdminCommand = new AsyncRelayCommand(_ => CreateAsync(), _ => !IsBusy);
        }

        public event EventHandler? SetupCompleted;
        public string DisplayName { get => _displayName; set { if (SetProperty(ref _displayName, value)) ClearMessages(); } }
        public string Username { get => _username; set { if (SetProperty(ref _username, value)) ClearMessages(); } }
        public string Password { get => _password; set { _password = value; ClearMessages(); } }
        public string ConfirmPassword { get => _confirmPassword; set { _confirmPassword = value; ClearMessages(); } }
        public string ErrorMessage { get => _errorMessage; private set => SetProperty(ref _errorMessage, value); }
        public string SuccessMessage { get => _successMessage; private set => SetProperty(ref _successMessage, value); }
        public bool HasError { get => _hasError; private set => SetProperty(ref _hasError, value); }
        public bool HasSuccess { get => _hasSuccess; private set => SetProperty(ref _hasSuccess, value); }
        public bool IsBusy { get => _isBusy; private set { if (SetProperty(ref _isBusy, value)) CreateAdminCommand.RaiseCanExecuteChanged(); } }
        public AsyncRelayCommand CreateAdminCommand { get; }

        private async Task CreateAsync()
        {
            try
            {
                IsBusy = true; ClearMessages();
                if (Password != ConfirmPassword)
                {
                    ErrorMessage = "Passwords do not match."; HasError = true; return;
                }
                await _bootstrapService.CreateInitialAdministratorAsync(DisplayName, Username, Password);
                SuccessMessage = "Administrator account created. Continue to sign in."; HasSuccess = true;
                Password = string.Empty; ConfirmPassword = string.Empty;
                await Task.Delay(500);
                SetupCompleted?.Invoke(this, EventArgs.Empty);
            }
            catch (Exception ex)
            {
                ErrorMessage = ex is InvalidOperationException || ex is ArgumentException
                    ? ex.Message
                    : "Initial setup could not be completed. Please verify the database connection.";
                HasError = true;
            }
            finally { IsBusy = false; }
        }

        private void ClearMessages() { ErrorMessage = string.Empty; SuccessMessage = string.Empty; HasError = false; HasSuccess = false; }
    }
}
