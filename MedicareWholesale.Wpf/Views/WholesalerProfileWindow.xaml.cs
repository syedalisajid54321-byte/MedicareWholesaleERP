using MedicareWholesale.Wpf.ViewModels;
using System.Windows;

namespace MedicareWholesale.Wpf.Views
{
    public partial class WholesalerProfileWindow : Window
    {
        private readonly WholesalerProfileViewModel _viewModel;

        public WholesalerProfileWindow()
        {
            InitializeComponent();
            _viewModel = new WholesalerProfileViewModel();
            DataContext = _viewModel;
        }

        private async void Window_Loaded(object sender, RoutedEventArgs e)
        {
            await _viewModel.LoadAsync();
        }

        private void Close_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }
    }
}
