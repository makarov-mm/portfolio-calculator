using System.Collections.ObjectModel;
using System.Globalization;
using Portfolio.Domain;
using Portfolio.Wpf.Mvvm;

namespace Portfolio.Wpf.ViewModels;

public sealed class PortfolioNodeViewModel : ObservableObject
{
    private readonly Func<string, decimal, IReadOnlyList<PortfolioNode>>? _loadChildren;
    private readonly PortfolioNodeKind _kind;
    private readonly string? _fundOwnerId;
    private readonly decimal _childWeight;
    private readonly decimal _total;
    private readonly CultureInfo _culture;

    private bool _isExpanded;
    private bool _childrenLoaded;

    public PortfolioNodeViewModel(
        PortfolioNode node,
        decimal total,
        CultureInfo culture,
        Func<string, decimal, IReadOnlyList<PortfolioNode>> loadChildren)
    {
        _kind = node.Kind;
        _loadChildren = loadChildren;
        _fundOwnerId = node.FundOwnerId;
        _childWeight = node.ChildWeight;
        _total = total;
        _culture = culture;

        Category = CategoryLabel.For(node.Type);
        Title = node.Title;
        Value = node.Value;
        ValueText = node.Value.ToString("C2", culture);
        ShareText = (total == 0m ? 0m : node.Value / total).ToString("P2", culture);
        IsFund = node.Kind != PortfolioNodeKind.Leaf;

        Detail = node.Kind switch
        {
            PortfolioNodeKind.FundGroup => $"{node.Children.Count} positions",
            PortfolioNodeKind.FundHolding => node.Percentage.ToString("P2", culture),
            _ => node.Detail ?? string.Empty
        };

        Children = new ObservableCollection<PortfolioNodeViewModel>();

        if (node.Kind == PortfolioNodeKind.FundGroup)
        {
            foreach (PortfolioNode holding in node.Children)
                Children.Add(new PortfolioNodeViewModel(holding, total, culture, loadChildren));
        }
        else if (node.Kind == PortfolioNodeKind.FundHolding && _fundOwnerId is not null)
        {
            Children.Add(CreatePlaceholder());
        }
    }

    private PortfolioNodeViewModel()
    {
        Category = string.Empty;
        Title = "…";
        Detail = string.Empty;
        ValueText = string.Empty;
        ShareText = string.Empty;
        Children = new ObservableCollection<PortfolioNodeViewModel>();
    }

    public string Category { get; }
    public string Title { get; }
    public string Detail { get; }
    public decimal Value { get; }
    public string ValueText { get; }
    public string ShareText { get; }
    public bool IsFund { get; }

    public ObservableCollection<PortfolioNodeViewModel> Children { get; }

    public bool IsExpanded
    {
        get => _isExpanded;
        set
        {
            if (SetField(ref _isExpanded, value) && value)
                EnsureChildrenLoaded();
        }
    }

    private void EnsureChildrenLoaded()
    {
        if (_childrenLoaded || _kind != PortfolioNodeKind.FundHolding || _loadChildren is null || _fundOwnerId is null)
            return;

        _childrenLoaded = true;
        Children.Clear();

        foreach (PortfolioNode child in _loadChildren(_fundOwnerId, _childWeight))
            Children.Add(new PortfolioNodeViewModel(child, _total, _culture, _loadChildren));
    }

    private static PortfolioNodeViewModel CreatePlaceholder() => new();
}
