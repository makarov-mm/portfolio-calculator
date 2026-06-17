using System.Collections.ObjectModel;
using System.Globalization;
using Portfolio.Application;
using Portfolio.Domain;
using Portfolio.Wpf.Mvvm;

namespace Portfolio.Wpf.ViewModels;

public sealed class MainViewModel : ObservableObject
{
    private static readonly CultureInfo Culture = CultureInfo.GetCultureInfo("de-DE");

    private readonly PortfolioCalculator _calculator;

    private string? _selectedInvestor;
    private DateTime _referenceDate = new(2020, 6, 1);
    private decimal _totalValue;

    public MainViewModel(IPortfolioRepository repository, PortfolioCalculator calculator)
    {
        _calculator = calculator;
        Investors = new ObservableCollection<string>(repository.GetInvestorIds());
        _selectedInvestor = Investors.FirstOrDefault();
        Recalculate();
    }

    public ObservableCollection<string> Investors { get; }

    public ObservableCollection<PortfolioNodeViewModel> RootNodes { get; } = new();

    public ObservableCollection<CategorySummaryViewModel> Categories { get; } = new();

    public string? SelectedInvestor
    {
        get => _selectedInvestor;
        set
        {
            if (SetField(ref _selectedInvestor, value))
                Recalculate();
        }
    }

    public DateTime ReferenceDate
    {
        get => _referenceDate;
        set
        {
            if (SetField(ref _referenceDate, value))
                Recalculate();
        }
    }

    public string TotalValueText => _totalValue.ToString("C2", Culture);

    private void Recalculate()
    {
        RootNodes.Clear();
        Categories.Clear();

        if (_selectedInvestor is null)
        {
            _totalValue = 0m;
            OnPropertyChanged(nameof(TotalValueText));
            return;
        }

        DateOnly referenceDate = DateOnly.FromDateTime(_referenceDate);

        PortfolioBreakdown exposure = _calculator.CalculateBreakdown(
            _selectedInvestor,
            referenceDate,
            BreakdownMode.LookThrough);

        _totalValue = exposure.TotalValue;

        foreach (IGrouping<InvestmentType, AssetLine> group in exposure.Lines
                     .GroupBy(line => line.Type)
                     .OrderBy(group => group.Key))
        {
            Categories.Add(new CategorySummaryViewModel(
                group.Key,
                group.Sum(line => line.Value),
                group.Count(),
                exposure.TotalValue,
                Culture));
        }

        IReadOnlyList<PortfolioNode> ChildLoader(string ownerId, decimal weight) =>
            _calculator.GetChildren(ownerId, referenceDate, weight);

        foreach (PortfolioNode node in _calculator.GetChildren(_selectedInvestor, referenceDate, 1m)
            .OrderBy(node =>
            {
                string title = node.Title;
                int i = title.Length - 1;
                while (i >= 0 && char.IsDigit(title[i])) i--;
                return title[..(i + 1)];
            })
            .ThenBy(node =>
            {
                string title = node.Title;
                int i = title.Length - 1;
                while (i >= 0 && char.IsDigit(title[i])) i--;
                string tail = title[(i + 1)..];
                return int.TryParse(tail, out int number) ? number : 0;
            }))
        {
            RootNodes.Add(new PortfolioNodeViewModel(node, exposure.TotalValue, Culture, ChildLoader));
        }

        OnPropertyChanged(nameof(TotalValueText));
    }
}
