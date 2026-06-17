namespace Portfolio.Domain;

public enum InvestmentType
{
    Stock,
    RealEstate,
    Fund
}

public sealed record Investment(
    string OwnerId,
    string InvestmentId,
    InvestmentType Type,
    string? Isin,
    string? City,
    string? FundOwnerId);

public sealed record Transaction(
    string InvestmentId,
    string Type,
    DateOnly Date,
    decimal Value);

public sealed record Quote(
    string Isin,
    DateOnly Date,
    decimal PricePerShare);
