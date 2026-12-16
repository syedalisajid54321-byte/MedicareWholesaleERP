using System.Windows;
using MedicareWholesale.Wpf.ViewModels;

namespace MedicareWholesale.Wpf.Views
{
    public partial class WarehouseWindow : Window
    {
        private readonly WarehouseViewModel _viewModel;

        public WarehouseWindow(WarehouseViewModel viewModel)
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
