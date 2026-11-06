using Portfolio.Domain;

namespace Portfolio.Wpf.ViewModels;

/// <summary>One asset class of the look-through exposure.</summary>
public sealed class CategorySummaryViewModel(InvestmentType type, decimal value, int count, decimal total)
{
    public string Category { get; } = Formatting.CategoryName(type);
    public int Count { get; } = count;
    public string ValueText { get; } = Formatting.Money(value);
    public string ShareText { get; } = Formatting.Share(value, total, decimals: 1);
}
