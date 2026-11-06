using System.Globalization;
using Portfolio.Domain;

namespace Portfolio.Infrastructure;

/// <summary>
/// Loads Investments.csv, Transactions.csv and Quotes.csv from a directory
/// into lookups keyed for the calculator's queries.
/// </summary>
public sealed class CsvPortfolioRepository : IPortfolioRepository
{
    private readonly Dictionary<string, Investment[]> _investmentsByOwner;
    private readonly Dictionary<string, TransactionLedger> _ledgers;
    private readonly Dictionary<string, (DateOnly[] Dates, Quote[] Quotes)> _quotesByIsin;

    private CsvPortfolioRepository(
        Dictionary<string, Investment[]> investmentsByOwner,
        Dictionary<string, TransactionLedger> ledgers,
        Dictionary<string, (DateOnly[], Quote[])> quotesByIsin)
    {
        _investmentsByOwner = investmentsByOwner;
        _ledgers = ledgers;
        _quotesByIsin = quotesByIsin;

        HashSet<string> fundIds = investmentsByOwner.Values
            .SelectMany(investments => investments)
            .OfType<FundInvestment>()
            .Select(fund => fund.FundId)
            .ToHashSet(StringComparer.Ordinal);
        InvestorIds = investmentsByOwner.Keys
            .Where(ownerId => !fundIds.Contains(ownerId))
            .Order(NaturalStringComparer.Instance)
            .ToArray();
    }

    public static CsvPortfolioRepository Load(string dataDirectory) => new(
        LoadInvestments(Path.Combine(dataDirectory, "Investments.csv")),
        LoadTransactions(Path.Combine(dataDirectory, "Transactions.csv")),
        LoadQuotes(Path.Combine(dataDirectory, "Quotes.csv")));

    public IReadOnlyList<string> InvestorIds { get; }

    public IReadOnlyList<Investment> GetInvestmentsByOwner(string ownerId) =>
        _investmentsByOwner.GetValueOrDefault(ownerId, []);

    public decimal GetTransactionTotal(string investmentId, TransactionType type, DateOnly upTo) =>
        _ledgers.TryGetValue(investmentId, out TransactionLedger? ledger) ? ledger.TotalUpTo(type, upTo) : 0m;

    public Quote? GetLatestQuote(string isin, DateOnly onOrBefore)
    {
        if (!_quotesByIsin.TryGetValue(isin, out (DateOnly[] Dates, Quote[] Quotes) series))
            return null;

        int index = TransactionLedger.LastIndexOnOrBefore(series.Dates, onOrBefore);
        return index < 0 ? null : series.Quotes[index];
    }

    private static Dictionary<string, Investment[]> LoadInvestments(string path) =>
        CsvFile.Read(path, columns: 6)
            .Select(row =>
            {
                string ownerId = row[0], investmentId = row[1];
                Investment investment = row[2] switch
                {
                    "Stock" => new StockInvestment(ownerId, investmentId, Required(row, 3, "ISIN")),
                    "RealEstate" => new RealEstateInvestment(ownerId, investmentId, Required(row, 4, "city")),
                    "Fonds" => new FundInvestment(ownerId, investmentId, Required(row, 5, "fund")),
                    var type => throw row.Error($"unknown investment type '{type}'."),
                };
                return investment;
            })
            .GroupBy(investment => investment.OwnerId, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.ToArray(), StringComparer.Ordinal);

    private static Dictionary<string, TransactionLedger> LoadTransactions(string path) =>
        CsvFile.Read(path, columns: 4)
            .Select(row => new Transaction(row[0], ParseTransactionType(row, 1), ParseDate(row, 2), ParseDecimal(row, 3)))
            .GroupBy(transaction => transaction.InvestmentId, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => new TransactionLedger(group), StringComparer.Ordinal);

    private static Dictionary<string, (DateOnly[], Quote[])> LoadQuotes(string path) =>
        CsvFile.Read(path, columns: 3)
            .Select(row => new Quote(row[0], ParseDate(row, 1), ParseDecimal(row, 2)))
            .GroupBy(quote => quote.Isin, StringComparer.Ordinal)
            .ToDictionary(
                group => group.Key,
                group =>
                {
                    Quote[] quotes = group.OrderBy(quote => quote.Date).ToArray();
                    return (quotes.Select(quote => quote.Date).ToArray(), quotes);
                },
                StringComparer.Ordinal);

    private static string Required(CsvRow row, int column, string what) =>
        row[column].Length > 0 ? row[column] : throw row.Error($"missing {what}.");

    private static TransactionType ParseTransactionType(CsvRow row, int column) =>
        Enum.TryParse(row[column], ignoreCase: false, out TransactionType type)
            ? type
            : throw row.Error($"unknown transaction type '{row[column]}'.");

    private static DateOnly ParseDate(CsvRow row, int column) =>
        DateOnly.TryParseExact(row[column], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateOnly date)
            ? date
            : throw row.Error($"invalid date '{row[column]}'.");

    private static decimal ParseDecimal(CsvRow row, int column) =>
        decimal.TryParse(row[column], NumberStyles.Number, CultureInfo.InvariantCulture, out decimal value)
            ? value
            : throw row.Error($"invalid decimal value '{row[column]}'.");
}
