using System.IO;
using System.Windows;
using System.Windows.Markup;
using Portfolio.Application;
using Portfolio.Infrastructure;
using Portfolio.Wpf.ViewModels;

namespace Portfolio.Wpf;

public partial class App : System.Windows.Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // Dates in the date picker use the same culture as the money and percentages.
        FrameworkElement.LanguageProperty.OverrideMetadata(
            typeof(FrameworkElement),
            new FrameworkPropertyMetadata(XmlLanguage.GetLanguage(Formatting.Culture.IetfLanguageTag)));

        try
        {
            string dataDirectory = e.Args.Length > 0 ? e.Args[0] : Path.Combine(AppContext.BaseDirectory, "Data");
            var repository = CsvPortfolioRepository.Load(dataDirectory);
            var window = new MainWindow
            {
                DataContext = new MainViewModel(repository, new PortfolioCalculator(repository)),
            };
            window.Show();
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            MessageBox.Show($"Failed to load portfolio data:\n\n{exception.Message}", "Portfolio Viewer", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(-1);
        }
    }
}
