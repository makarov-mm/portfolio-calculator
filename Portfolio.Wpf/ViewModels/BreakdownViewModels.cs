using System.Globalization;
using Portfolio.Domain;

namespace Portfolio.Wpf.ViewModels;

internal static class CategoryLabel
{
    public static string For(InvestmentType type) => type switch
    {
        InvestmentType.Stock => "Stocks",
        InvestmentType.RealEstate => "Real estate",
        InvestmentType.Fund => "Funds",
        _ => type.ToString()
    };
}

public sealed class CategorySummaryViewModel
{
    public CategorySummaryViewModel(InvestmentType type, decimal value, int count, decimal total, CultureInfo culture)
    {
        Category = CategoryLabel.For(type);
        Count = count;
        ValueText = value.ToString("C2", culture);
        ShareText = (total == 0m ? 0m : value / total).ToString("P1", culture);
    }

    public string Category { get; }
    public int Count { get; }
    public string ValueText { get; }
    public string ShareText { get; }
}
