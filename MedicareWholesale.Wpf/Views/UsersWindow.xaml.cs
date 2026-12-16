using System.Windows;
using System.Windows.Controls;
using MedicareWholesale.Wpf.ViewModels;

namespace MedicareWholesale.Wpf.Views
{
    public partial class UsersWindow : Window
    {
        public UsersWindow(UsersViewModel viewModel)
        {
            InitializeComponent();
            DataContext = viewModel;
            Loaded += async (_, _) => await viewModel.LoadAsync();
        }

        private void PasswordBox_PasswordChanged(object sender, RoutedEventArgs e)
        {
            if (DataContext is UsersViewModel vm) vm.EditPassword = ((PasswordBox)sender).Password;
        }
    }
}
