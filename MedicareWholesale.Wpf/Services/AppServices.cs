using MedicareWholesale.Wpf.Models;
using MedicareWholesale.Wpf.ViewModels;
using MedicareWholesale.Wpf.Views;
using System.Windows;

namespace MedicareWholesale.Wpf.Services
{
    /// <summary>
    /// Simple composition root for Phase 4B. Keeps wiring explicit without adding DI packages.
    /// </summary>
    public static class AppServices
    {
        public static PasswordHasher PasswordHasher { get; } = new();
        public static CurrentUserContext CurrentUserContext { get; } = new();
        public static PermissionService PermissionService { get; } = new(CurrentUserContext);
        public static CompanyAccessService CompanyAccessService { get; } = new(CurrentUserContext);
        public static AuthenticationService AuthenticationService { get; } = new(PasswordHasher, CurrentUserContext);
        public static AdminBootstrapService AdminBootstrapService { get; } = new(PasswordHasher);

        public static CompanyService CompanyService { get; } = new(PermissionService);
        public static CategoryService CategoryService { get; } = new(PermissionService, CompanyAccessService);
        public static MedicineService MedicineService { get; } = new(PermissionService, CompanyAccessService);
        public static WarehouseService WarehouseService { get; } = new(PermissionService, CompanyAccessService);
        public static BatchService BatchService { get; } = new(PermissionService, CompanyAccessService);
        public static InventoryService InventoryService { get; } = new(PermissionService, CompanyAccessService);
        public static ITransactionNumberAllocator InventoryTransactionNumberAllocator { get; } = new SqlTransactionNumberAllocator();
        public static InventoryTransactionService InventoryTransactionService { get; } =
            new(PermissionService, CompanyAccessService, InventoryTransactionNumberAllocator);

        public static LoginWindow CreateLoginWindow() => new(new LoginViewModel(AuthenticationService));
        public static FirstRunAdminSetupWindow CreateFirstRunAdminSetupWindow() => new(new FirstRunAdminSetupViewModel(AdminBootstrapService));
        public static MainShellWindow CreateMainShellWindow() => new(new MainShellViewModel(CurrentUserContext, AuthenticationService, PermissionService));
        public static UsersWindow CreateUsersWindow() => new(new UsersViewModel(CurrentUserContext, PermissionService, PasswordHasher));
        public static CompanyViewModel CreateCompanyViewModel() => new(new CompanyService(PermissionService), PermissionService, CurrentUserContext);

        public static MedicineWindow CreateMedicineWindow() => new(
            new MedicineViewModel(MedicineService, CategoryService, CurrentUserContext, PermissionService));

        public static CategoryWindow CreateCategoryWindow() => new(
            new CategoryViewModel(CategoryService, CurrentUserContext, PermissionService));

        public static WarehouseWindow CreateWarehouseWindow() => new(
            new WarehouseViewModel(WarehouseService, CurrentUserContext, PermissionService));

        public static BatchWindow CreateBatchWindow() => new(
            new BatchViewModel(BatchService, MedicineService, CurrentUserContext, PermissionService));

        public static InventoryWindow CreateInventoryWindow() => new(
            new InventoryViewModel(
                InventoryService,
                WarehouseService,
                BatchService,
                CurrentUserContext,
                PermissionService,
                () => ShowDialog(CreateInventoryPostingWindow()),
                () => ShowDialog(CreateInventoryHistoryWindow())));

        public static InventoryTransactionWindow CreateInventoryPostingWindow() => new(
            new InventoryTransactionViewModel(
                InventoryTransactionService,
                InventoryService,
                WarehouseService,
                BatchService,
                CurrentUserContext,
                PermissionService));

        public static InventoryHistoryWindow CreateInventoryHistoryWindow() => new(
            new InventoryHistoryViewModel(
                InventoryTransactionService,
                CurrentUserContext,
                PermissionService,
                ShowTransactionDetail));

        public static InventoryTransactionDetailWindow CreateInventoryTransactionDetailWindow(
            InventoryTransaction transaction) => new(
            new InventoryTransactionDetailViewModel(
                transaction,
                InventoryTransactionService,
                CurrentUserContext,
                PermissionService));

        private static void ShowTransactionDetail(InventoryTransaction transaction)
            => ShowDialog(CreateInventoryTransactionDetailWindow(transaction));

        private static void ShowDialog(Window window)
        {
            window.Owner = Application.Current?.MainWindow;
            window.ShowDialog();
        }
    }
}
