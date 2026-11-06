namespace Portfolio.Domain;

public enum BreakdownMode
{
    /// <summary>Funds are resolved down to the stocks and real estate they hold.</summary>
    LookThrough,
    /// <summary>One line per position the investor holds directly, funds included.</summary>
    Direct
}

public sealed record AssetLine(InvestmentType Type, string Name, string? Detail, decimal Value);

public sealed record PortfolioBreakdown(
    string InvestorId,
    DateOnly ReferenceDate,
    BreakdownMode Mode,
    decimal TotalValue,
    IReadOnlyList<AssetLine> Lines);

public enum PortfolioNodeKind
{
    /// <summary>A stock or real estate position.</summary>
    Leaf,
    /// <summary>One position in a fund; its children are the fund's holdings, weighted by the owned share.</summary>
    FundHolding,
    /// <summary>Several positions in the same fund, grouped; its children are the positions.</summary>
    FundGroup
}

/// <summary>One row of the holdings tree. Values are already weighted by the share the investor owns.</summary>
public sealed record PortfolioNode
{
    public required PortfolioNodeKind Kind { get; init; }
    public required InvestmentType Type { get; init; }
    public required string Title { get; init; }
    public string? Detail { get; init; }
    public required decimal Value { get; init; }
    /// <summary>Owned share of the fund (fund nodes only).</summary>
    public decimal Percentage { get; init; }
    /// <summary>The fund whose holdings are this node's children (fund nodes only).</summary>
    public string? FundId { get; init; }
    /// <summary>Weight to apply to the fund's holdings to get this node's children.</summary>
    public decimal ChildWeight { get; init; }
    public IReadOnlyList<PortfolioNode> Children { get; init; } = [];
}
