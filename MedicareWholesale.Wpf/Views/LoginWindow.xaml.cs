using System.Windows;
using System.Windows.Controls;
using MedicareWholesale.Wpf.Services;
using MedicareWholesale.Wpf.ViewModels;

namespace MedicareWholesale.Wpf.Views
{
    public partial class LoginWindow : Window
    {
        public LoginWindow(LoginViewModel viewModel)
        {
            InitializeComponent();
            DataContext = viewModel;
            viewModel.LoginSucceeded += (_, user) =>
            {
                var shell = AppServices.CreateMainShellWindow();
                Application.Current.MainWindow = shell;
                shell.Show();
                Close();
            };
        }

        private void PasswordBox_PasswordChanged(object sender, RoutedEventArgs e)
        {
            if (DataContext is LoginViewModel vm) vm.Password = ((PasswordBox)sender).Password;
        }
        private void VisiblePasswordBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (DataContext is LoginViewModel vm && VisiblePasswordBox.Visibility == Visibility.Visible)
            {
                vm.Password = VisiblePasswordBox.Text;
                PasswordBox.Password = VisiblePasswordBox.Text;
            }
        }
        private void ShowPassword_Checked(object sender, RoutedEventArgs e)
        {
            VisiblePasswordBox.Text = PasswordBox.Password;
            VisiblePasswordBox.Visibility = Visibility.Visible;
            PasswordBox.Visibility = Visibility.Collapsed;
        }
        private void ShowPassword_Unchecked(object sender, RoutedEventArgs e)
        {
            PasswordBox.Password = VisiblePasswordBox.Text;
            PasswordBox.Visibility = Visibility.Visible;
            VisiblePasswordBox.Visibility = Visibility.Collapsed;
        }
    }
}
