using System.Windows;
using MedicareWholesale.Wpf.Models;
using MedicareWholesale.Wpf.ViewModels;

namespace MedicareWholesale.Wpf.Views
{
    public partial class InventoryTransactionDetailWindow : Window
    {
        private readonly InventoryTransactionDetailViewModel _viewModel;

        public InventoryTransactionDetailWindow(InventoryTransactionDetailViewModel viewModel)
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
