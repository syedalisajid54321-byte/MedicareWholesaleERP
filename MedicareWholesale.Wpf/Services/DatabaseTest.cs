using System;
using System.Windows;
using MedicareWholesale.Wpf.Data;

namespace MedicareWholesale.Wpf.Services
{
    public static class DatabaseTest
    {
        public static void TestConnection()
        {
            try
            {
                using var connection = DatabaseConnection.GetConnection();
                connection.Open();

                MessageBox.Show(
                    "Database connected successfully!",
                    "MEDICARE WHOLESALE ERP",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    ex.Message,
                    "Database Connection Error",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }
    }
}