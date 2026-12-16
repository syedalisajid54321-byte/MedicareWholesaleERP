using System.Windows;
using System.Windows.Controls;
using MedicareWholesale.Wpf.Services;
using MedicareWholesale.Wpf.ViewModels;

namespace MedicareWholesale.Wpf.Views
{
    public partial class FirstRunAdminSetupWindow : Window
    {
        public FirstRunAdminSetupWindow(FirstRunAdminSetupViewModel viewModel)
        {
            InitializeComponent();
            DataContext = viewModel;
            viewModel.SetupCompleted += (_, _) =>
            {
                var login = AppServices.CreateLoginWindow();
                Application.Current.MainWindow = login;
                login.Show();
                Close();
            };
        }

        private void PasswordBox_PasswordChanged(object sender, RoutedEventArgs e)
        { if (DataContext is FirstRunAdminSetupViewModel vm) vm.Password = ((PasswordBox)sender).Password; }
        private void ConfirmPasswordBox_PasswordChanged(object sender, RoutedEventArgs e)
        { if (DataContext is FirstRunAdminSetupViewModel vm) vm.ConfirmPassword = ((PasswordBox)sender).Password; }
    }
}
