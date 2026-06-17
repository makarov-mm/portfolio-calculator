namespace Portfolio.Domain;

public enum BreakdownMode
{
    LookThrough,
    Direct
}

public sealed record AssetLine(
    InvestmentType Type,
    string Name,
    string? Detail,
    decimal Value);

public sealed record PortfolioBreakdown(
    string InvestorId,
    DateOnly ReferenceDate,
    BreakdownMode Mode,
    decimal TotalValue,
    IReadOnlyList<AssetLine> Lines);

public enum PortfolioNodeKind
{
    Leaf,
    FundHolding,
    FundGroup
}

public sealed record PortfolioNode(
    PortfolioNodeKind Kind,
    InvestmentType Type,
    string Title,
    string? Detail,
    decimal Value,
    decimal Percentage,
    string? FundOwnerId,
    decimal ChildWeight,
    IReadOnlyList<PortfolioNode> Children);
