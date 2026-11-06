using System.Collections.ObjectModel;
using Portfolio.Application;
using Portfolio.Domain;
using Portfolio.Wpf.Mvvm;

namespace Portfolio.Wpf.ViewModels;

/// <summary>Investor and date selection, the exposure summary and the holdings tree.</summary>
public sealed class MainViewModel : ObservableObject
{
    private static readonly DateTime DefaultReferenceDate = new(2020, 6, 1);

    private readonly PortfolioCalculator _calculator;

    public MainViewModel(IPortfolioRepository repository, PortfolioCalculator calculator)
    {
        _calculator = calculator;
        Investors = new ObservableCollection<string>(repository.InvestorIds);
        SelectedInvestor = Investors.FirstOrDefault();
        ReferenceDate = DefaultReferenceDate;
        Recalculate();
    }

    public ObservableCollection<string> Investors { get; }

    public ObservableCollection<CategorySummaryViewModel> Categories { get; } = [];

    public ObservableCollection<PortfolioNodeViewModel> RootNodes { get; } = [];

    public string? SelectedInvestor
    {
        get => field;
        set
        {
            if (SetProperty(ref field, value))
                Recalculate();
        }
    }

    /// <summary>Null while the date picker is cleared; the last value stays in effect.</summary>
    public DateTime? ReferenceDate
    {
        get => field;
        set
        {
            if (SetProperty(ref field, value) && value is not null)
                Recalculate();
        }
    }

    public string TotalValueText
    {
        get => field;
        private set => SetProperty(ref field, value);
    } = Formatting.Money(0m);

    /// <summary>Why the portfolio could not be valued (a circular fund), or null.</summary>
    public string? ErrorMessage
    {
        get => field;
        private set
        {
            if (SetProperty(ref field, value))
                OnPropertyChanged(nameof(HasError));
        }
    }

    public bool HasError => ErrorMessage is not null;

    private void Recalculate()
    {
        RootNodes.Clear();
        Categories.Clear();
        ErrorMessage = null;

        if (SelectedInvestor is not { } investorId || ReferenceDate is not { } selectedDate)
        {
            TotalValueText = Formatting.Money(0m);
            return;
        }

        DateOnly date = DateOnly.FromDateTime(selectedDate);
        try
        {
            PortfolioBreakdown exposure = _calculator.CalculateBreakdown(investorId, date, BreakdownMode.LookThrough);
            decimal total = exposure.TotalValue;
            TotalValueText = Formatting.Money(total);

            foreach (IGrouping<InvestmentType, AssetLine> group in exposure.Lines.GroupBy(line => line.Type).OrderBy(group => group.Key))
                Categories.Add(new CategorySummaryViewModel(group.Key, group.Sum(line => line.Value), group.Count(), total));

            IReadOnlyList<PortfolioNode> LoadChildren(string ownerId, decimal weight) => _calculator.GetChildren(ownerId, date, weight);

            foreach (PortfolioNode node in _calculator.GetChildren(investorId, date, 1m).OrderBy(node => node.Title, NaturalStringComparer.Instance))
                RootNodes.Add(new PortfolioNodeViewModel(node, total, LoadChildren));
        }
        catch (InvalidOperationException exception)
        {
            TotalValueText = Formatting.Money(0m);
            ErrorMessage = exception.Message;
        }
    }
}
