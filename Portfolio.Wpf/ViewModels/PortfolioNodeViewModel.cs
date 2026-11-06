using System.Collections.ObjectModel;
using Portfolio.Domain;
using Portfolio.Wpf.Mvvm;

namespace Portfolio.Wpf.ViewModels;

/// <summary>
/// A row of the holdings tree. A fund holding gets a placeholder child so
/// the expander shows; its real children are loaded the first time it is
/// expanded.
/// </summary>
public sealed class PortfolioNodeViewModel : ObservableObject
{
    private readonly Func<string, decimal, IReadOnlyList<PortfolioNode>>? _loadChildren;
    private readonly string? _fundId;
    private readonly decimal _childWeight;
    private readonly decimal _total;
    private bool _childrenLoaded;

    public PortfolioNodeViewModel(PortfolioNode node, decimal total, Func<string, decimal, IReadOnlyList<PortfolioNode>> loadChildren)
    {
        _total = total;
        Title = node.Title;
        Value = node.Value;
        ValueText = Formatting.Money(node.Value);
        ShareText = Formatting.Share(node.Value, total);
        IsFund = node.Kind != PortfolioNodeKind.Leaf;
        Detail = node.Kind switch
        {
            PortfolioNodeKind.FundGroup => $"{node.Children.Count} positions",
            PortfolioNodeKind.FundHolding => Formatting.Percent(node.Percentage),
            _ => node.Detail ?? string.Empty,
        };

        switch (node.Kind)
        {
            case PortfolioNodeKind.FundGroup:
                foreach (PortfolioNode holding in node.Children)
                    Children.Add(new PortfolioNodeViewModel(holding, total, loadChildren));
                _childrenLoaded = true;
                break;

            case PortfolioNodeKind.FundHolding when node.FundId is { } fundId:
                _loadChildren = loadChildren;
                _fundId = fundId;
                _childWeight = node.ChildWeight;
                Children.Add(Placeholder());
                break;

            default:
                _childrenLoaded = true;
                break;
        }
    }

    private PortfolioNodeViewModel()
    {
        Title = "…";
        Detail = ValueText = ShareText = string.Empty;
        _childrenLoaded = true;
    }

    public string Title { get; }
    public string Detail { get; }
    public decimal Value { get; }
    public string ValueText { get; }
    public string ShareText { get; }
    public bool IsFund { get; }

    public ObservableCollection<PortfolioNodeViewModel> Children { get; } = [];

    public bool IsExpanded
    {
        get => field;
        set
        {
            if (SetProperty(ref field, value) && value)
                EnsureChildrenLoaded();
        }
    }

    private void EnsureChildrenLoaded()
    {
        if (_childrenLoaded || _loadChildren is null || _fundId is null)
            return;

        _childrenLoaded = true;
        Children.Clear();
        foreach (PortfolioNode child in _loadChildren(_fundId, _childWeight))
            Children.Add(new PortfolioNodeViewModel(child, _total, _loadChildren));
    }

    private static PortfolioNodeViewModel Placeholder() => new();
}
