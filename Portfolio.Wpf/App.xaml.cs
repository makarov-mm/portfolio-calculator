using System.IO;
using System.Windows;
using Portfolio.Application;
using Portfolio.Domain;
using Portfolio.Infrastructure;
using Portfolio.Wpf.ViewModels;

namespace Portfolio.Wpf;

public partial class App : System.Windows.Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        try
        {
            string dataDirectory = Path.Combine(AppContext.BaseDirectory, "Data");
            IPortfolioRepository repository = CsvPortfolioRepository.Load(dataDirectory);
            PortfolioCalculator calculator = new(repository);

            var window = new MainWindow
            {
                DataContext = new MainViewModel(repository, calculator)
            };

            window.Show();
        }
        catch (Exception exception)
        {
            MessageBox.Show(
                $"Failed to load portfolio data:\n\n{exception.Message}",
                "Portfolio Viewer",
                MessageBoxButton.OK,
                MessageBoxImage.Error);

            Shutdown(-1);
        }
    }
}
