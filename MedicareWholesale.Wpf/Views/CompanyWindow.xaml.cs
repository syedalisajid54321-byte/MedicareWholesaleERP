using System.Windows;
using MedicareWholesale.Wpf.Services;
using MedicareWholesale.Wpf.ViewModels;

namespace MedicareWholesale.Wpf.Views
{
    public partial class CompanyWindow : Window
    {
        private readonly CompanyViewModel _viewModel;

        public CompanyWindow()
        {
            InitializeComponent();

            _viewModel = AppServices.CreateCompanyViewModel();
            DataContext = _viewModel;
            Loaded += Window_Loaded;
        }

        private async void Window_Loaded(object sender, RoutedEventArgs e)
        {
            Loaded -= Window_Loaded;
            await _viewModel.LoadAsync();
        }
    }
}
