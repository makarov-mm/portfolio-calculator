namespace Portfolio.Domain;

public interface IPortfolioRepository
{
    /// <summary>Owners that are not themselves funds, in natural order.</summary>
    IReadOnlyList<string> InvestorIds { get; }

    /// <summary>Positions owned by an investor or a fund; empty for an unknown owner.</summary>
    IReadOnlyList<Investment> GetInvestmentsByOwner(string ownerId);

    /// <summary>Sum of the investment's transactions of one type up to and including <paramref name="upTo"/>.</summary>
    decimal GetTransactionTotal(string investmentId, TransactionType type, DateOnly upTo);

    /// <summary>The latest quote on or before the date, or null if there is none.</summary>
    Quote? GetLatestQuote(string isin, DateOnly onOrBefore);
}
