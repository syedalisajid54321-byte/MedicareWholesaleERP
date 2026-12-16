using System.Windows;
using MedicareWholesale.Wpf.Services;
using MedicareWholesale.Wpf.ViewModels;

namespace MedicareWholesale.Wpf.Views
{
    public partial class MainShellWindow : Window
    {
        public MainShellWindow(MainShellViewModel viewModel)
        {
            InitializeComponent();
            DataContext = viewModel;
            viewModel.LogoutRequested += (_, _) =>
            {
                var login = AppServices.CreateLoginWindow();
                Application.Current.MainWindow = login;
                login.Show();
                Close();
            };

            Closed += (_, _) => viewModel.Dispose();
        }
    }
}

