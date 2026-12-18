using System.Windows;
using MedicareWholesale.Wpf.ViewModels;

namespace MedicareWholesale.Wpf.Views
{
    public partial class SupplierWindow : Window
    {
        private readonly SupplierViewModel _viewModel;

        public SupplierWindow(SupplierViewModel viewModel)
        {
            InitializeComponent();

            _viewModel = viewModel;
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
