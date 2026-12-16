using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace MedicareWholesale.Wpf.Services
{
    /// <summary>
    /// Presentation-only entrance animation applied to every window through App.xaml.
    /// </summary>
    public static class PremiumUiBehavior
    {
        public static void PlayWindowEntrance(Window window)
        {
            if (!SystemParameters.ClientAreaAnimation)
            {
                return;
            }

            window.RenderTransform = new ScaleTransform(1, 1);

            if (Application.Current.TryFindResource("Window.FadeScaleIn") is Storyboard storyboard)
            {
                storyboard.Begin(window);
            }
        }
    }
}
