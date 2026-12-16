using MedicareWholesale.Wpf.Services;

namespace MedicareWholesale.Wpf.ViewModels
{
    /// <summary>
    /// Common state for company-scoped module screens. The active company is resolved
    /// once when the screen loads; the main shell is modal, so it cannot change while a
    /// module window is open. Business services still enforce access on every call.
    /// </summary>
    public abstract class ModuleViewModelBase : ViewModelBase
    {
        private bool _isLoading;
        private bool _isSaving;
        private string _statusMessage = "Ready.";
        private bool _isStatusError;

        protected ModuleViewModelBase(
            CurrentUserContext userContext,
            PermissionService permissionService)
        {
            UserContext = userContext ?? throw new System.ArgumentNullException(nameof(userContext));
            PermissionService = permissionService ?? throw new System.ArgumentNullException(nameof(permissionService));
        }

        protected CurrentUserContext UserContext { get; }

        protected PermissionService PermissionService { get; }

        public int CompanyId { get; private set; }

        public string CompanyName { get; private set; } = "No active company";

        public bool HasActiveCompany => CompanyId > 0;

        public bool IsLoading
        {
            get => _isLoading;
            protected set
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
            protected set
            {
                if (SetProperty(ref _isSaving, value))
                {
                    OnPropertyChanged(nameof(IsBusy));
                    RaiseCommandStates();
                }
            }
        }

        public bool IsBusy => IsLoading || IsSaving;

        public string StatusMessage
        {
            get => _statusMessage;
            protected set => SetProperty(ref _statusMessage, value);
        }

        public bool IsStatusError
        {
            get => _isStatusError;
            protected set
            {
                if (SetProperty(ref _isStatusError, value))
                {
                    OnPropertyChanged(nameof(StatusForeground));
                }
            }
        }

        public string StatusForeground => IsStatusError ? "#B91C1C" : "#475569";

        protected bool ResolveActiveCompany()
        {
            AuthorizedCompany? company = UserContext.SelectedCompany;
            CompanyId = company?.CompanyId ?? 0;
            CompanyName = company?.CompanyName ?? "No active company";

            OnPropertyChanged(nameof(CompanyId));
            OnPropertyChanged(nameof(CompanyName));
            OnPropertyChanged(nameof(HasActiveCompany));

            return CompanyId > 0;
        }

        protected void SetStatus(string message, bool isError = false)
        {
            StatusMessage = message;
            IsStatusError = isError;
        }

        /// <summary>
        /// Converts service/permission exceptions into user-facing text without leaking
        /// database details. Permission and access failures use their service message.
        /// </summary>
        protected void HandleException(System.Exception ex)
        {
            if (ex is System.InvalidOperationException or System.ArgumentException)
            {
                SetStatus(ex.Message, isError: true);
                return;
            }

            SetStatus(
                "The operation could not be completed because of an unexpected error. Please try again.",
                isError: true);
        }

        protected virtual void RaiseCommandStates()
        {
        }
    }
}
