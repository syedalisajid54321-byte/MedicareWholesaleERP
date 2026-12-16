using MedicareWholesale.Wpf.Services;
using System;
using System.Windows;

namespace MedicareWholesale.Wpf
{
    public partial class App : Application
    {
        protected override async void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);
            ShutdownMode = ShutdownMode.OnExplicitShutdown;

            try
            {
                // Safe startup: determine whether first-run admin setup is required.
                // No automatic migrations. No default credentials.
                bool setupRequired;
                try
                {
                    setupRequired = await AppServices.AdminBootstrapService.IsInitialSetupRequiredAsync();
                }
                catch (Exception)
                {
                    MessageBox.Show(
                        "The application could not connect to the configured database. Please verify the SQL Server connection and try again.",
                        "MEDICARE WHOLESALE ERP",
                        MessageBoxButton.OK,
                        MessageBoxImage.Error);
                    Shutdown(-1);
                    return;
                }

                Window firstWindow = setupRequired
                    ? AppServices.CreateFirstRunAdminSetupWindow()
                    : AppServices.CreateLoginWindow();

                MainWindow = firstWindow;
                ShutdownMode = ShutdownMode.OnMainWindowClose;
                firstWindow.Show();
            }
            catch (Exception)
            {
                MessageBox.Show(
                    "The application could not start. Please verify the configuration and try again.",
                    "MEDICARE WHOLESALE ERP",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
                Shutdown(-1);
            }
        }
    }
}

