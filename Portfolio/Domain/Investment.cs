namespace Portfolio.Domain;

public enum InvestmentType
{
    Stock,
    RealEstate,
    Fund
}

/// <summary>
/// A position in an owner's portfolio. The owner is an investor or a fund;
/// the concrete type says how the position is valued.
/// </summary>
public abstract record Investment(string OwnerId, string InvestmentId)
{
    public abstract InvestmentType Type { get; }

    /// <summary>What distinguishes this position besides its id: ISIN, city or fund.</summary>
    public abstract string Detail { get; }
}

/// <summary>Shares of a listed stock, valued at the latest quote.</summary>
public sealed record StockInvestment(string OwnerId, string InvestmentId, string Isin) : Investment(OwnerId, InvestmentId)
{
    public override InvestmentType Type => InvestmentType.Stock;
    public override string Detail => Isin;
}

/// <summary>Land and buildings, valued at the sum of what was paid for them.</summary>
public sealed record RealEstateInvestment(string OwnerId, string InvestmentId, string City) : Investment(OwnerId, InvestmentId)
{
    public override InvestmentType Type => InvestmentType.RealEstate;
    public override string Detail => City;
}

/// <summary>A percentage of another owner's whole portfolio (the fund).</summary>
public sealed record FundInvestment(string OwnerId, string InvestmentId, string FundId) : Investment(OwnerId, InvestmentId)
{
    public override InvestmentType Type => InvestmentType.Fund;
    public override string Detail => FundId;
}
