namespace Portfolio.Domain;

public interface IPortfolioRepository
{
    IReadOnlyList<string> GetInvestorIds();
    IReadOnlyList<Investment> GetInvestmentsByOwner(string ownerId);
    IReadOnlyList<Transaction> GetTransactions(string investmentId, DateOnly upTo);
    Quote? GetLatestPrice(string isin, DateOnly onOrBefore);
}
