using System.Globalization;
using Portfolio.Domain;

namespace Portfolio.Wpf.ViewModels;

/// <summary>How values are shown: the data is in euros, formatted the German way.</summary>
public static class Formatting
{
    public static CultureInfo Culture { get; } = CultureInfo.GetCultureInfo("de-DE");

    public static string Money(decimal value) => value.ToString("C2", Culture);

    public static string Percent(decimal ratio, int decimals = 2) => ratio.ToString($"P{decimals}", Culture);

    /// <summary>The part's share of the total as a percentage; 0 % of an empty total.</summary>
    public static string Share(decimal part, decimal total, int decimals = 2) =>
        Percent(total == 0m ? 0m : part / total, decimals);

    public static string CategoryName(InvestmentType type) => type switch
    {
        InvestmentType.Stock => "Stocks",
        InvestmentType.RealEstate => "Real estate",
        InvestmentType.Fund => "Funds",
        _ => type.ToString(),
    };
}
