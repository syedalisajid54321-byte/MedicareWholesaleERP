using System.Windows;
using MedicareWholesale.Wpf.ViewModels;

namespace MedicareWholesale.Wpf.Views
{
    public partial class InventoryTransactionWindow : Window
    {
        private readonly InventoryTransactionViewModel _viewModel;

        public InventoryTransactionWindow(InventoryTransactionViewModel viewModel)
        {
            InitializeComponent();

            _viewModel = viewModel;
            DataContext = _viewModel;
            _viewModel.TransactionPosted += OnTransactionPosted;
            Loaded += Window_Loaded;
        }

        private async void Window_Loaded(object sender, RoutedEventArgs e)
        {
            Loaded -= Window_Loaded;
            await _viewModel.LoadAsync();
        }

        private void OnTransactionPosted(object? sender, Services.InventoryPostingResult result)
        {
            DialogResult = true;
            Close();
        }
    }
}
