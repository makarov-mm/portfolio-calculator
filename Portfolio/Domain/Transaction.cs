namespace Portfolio.Domain;

public enum TransactionType
{
    /// <summary>Shares bought (positive) or sold (negative).</summary>
    Shares,
    /// <summary>Money paid for land.</summary>
    Estate,
    /// <summary>Money paid for a building.</summary>
    Building,
    /// <summary>Change of the owned share of a fund, as a ratio (0.25 = 25 %).</summary>
    Percentage
}

public sealed record Transaction(string InvestmentId, TransactionType Type, DateOnly Date, decimal Value);

public sealed record Quote(string Isin, DateOnly Date, decimal PricePerShare);
