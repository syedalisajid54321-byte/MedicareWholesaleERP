using MedicareWholesale.Wpf.Services;
using System;
using System.Threading.Tasks;

namespace MedicareWholesale.Wpf.ViewModels
{
    public sealed class LoginViewModel : ViewModelBase
    {
        private readonly AuthenticationService _authService;
        private string _username = string.Empty;
        private string _password = string.Empty;
        private string _errorMessage = string.Empty;
        private bool _hasError;
        private bool _isBusy;

        public LoginViewModel(AuthenticationService authService)
        {
            _authService = authService;
            SignInCommand = new AsyncRelayCommand(_ => SignInAsync(), _ => !IsBusy);
        }

        public event EventHandler<AuthenticatedUser>? LoginSucceeded;

        public string Username { get => _username; set { if (SetProperty(ref _username, value)) ClearError(); } }
        public string Password { get => _password; set { _password = value; ClearError(); } } // don't raise for password binding
        public string ErrorMessage { get => _errorMessage; private set => SetProperty(ref _errorMessage, value); }
        public bool HasError { get => _hasError; private set => SetProperty(ref _hasError, value); }
        public bool IsBusy { get => _isBusy; private set { if (SetProperty(ref _isBusy, value)) SignInCommand.RaiseCanExecuteChanged(); } }
        public AsyncRelayCommand SignInCommand { get; }

        private async Task SignInAsync()
        {
            try
            {
                IsBusy = true;
                ClearError();
                var result = await _authService.LoginAsync(Username, Password);
                if (!result.Success || result.User is null)
                {
                    ErrorMessage = string.IsNullOrWhiteSpace(result.Message) ? "Invalid username or password." : result.Message;
                    HasError = true;
                    return;
                }
                Password = string.Empty;
                LoginSucceeded?.Invoke(this, result.User);
            }
            catch
            {
                ErrorMessage = "Sign-in could not be completed. Please verify the database connection and try again.";
                HasError = true;
            }
            finally
            {
                IsBusy = false;
            }
        }

        private void ClearError() { ErrorMessage = string.Empty; HasError = false; }
    }
}
