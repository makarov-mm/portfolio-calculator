using System.Globalization;
using Portfolio.Domain;

namespace Portfolio.Infrastructure;

public sealed class CsvPortfolioRepository : IPortfolioRepository
{
    private readonly Dictionary<string, List<Investment>> _investmentsByOwner;
    private readonly Dictionary<string, Transaction[]> _transactionsByInvestment;
    private readonly Dictionary<string, Quote[]> _quotesByIsin;

    private CsvPortfolioRepository(
        Dictionary<string, List<Investment>> investmentsByOwner,
        Dictionary<string, Transaction[]> transactionsByInvestment,
        Dictionary<string, Quote[]> quotesByIsin)
    {
        _investmentsByOwner = investmentsByOwner;
        _transactionsByInvestment = transactionsByInvestment;
        _quotesByIsin = quotesByIsin;
    }
    
    public static CsvPortfolioRepository Load(string dataDirectory)
    {
        return new CsvPortfolioRepository(
            LoadInvestments(Path.Combine(dataDirectory, "Investments.csv")),
            LoadTransactions(Path.Combine(dataDirectory, "Transactions.csv")),
            LoadQuotes(Path.Combine(dataDirectory, "Quotes.csv")));
    }

    public IReadOnlyList<Investment> GetInvestmentsByOwner(string ownerId)
    {
        return _investmentsByOwner.TryGetValue(ownerId, out List<Investment>? investments)
            ? investments
            : Array.Empty<Investment>();
    }

    public IReadOnlyList<Transaction> GetTransactions(string investmentId, DateOnly upTo)
    {
        if (!_transactionsByInvestment.TryGetValue(investmentId, out Transaction[]? transactions))
            return Array.Empty<Transaction>();

        int lastIndex = LastIndexOnOrBefore(transactions, upTo);

        return lastIndex < 0
            ? Array.Empty<Transaction>()
            : new ArraySegment<Transaction>(transactions, 0, lastIndex + 1);
    }

    public Quote? GetLatestPrice(string isin, DateOnly onOrBefore)
    {
        if (!_quotesByIsin.TryGetValue(isin, out Quote[]? quotes))
            return null;

        int low = 0;
        int high = quotes.Length - 1;
        int result = -1;

        while (low <= high)
        {
            int middle = low + (high - low) / 2;

            if (quotes[middle].Date <= onOrBefore)
            {
                result = middle;
                low = middle + 1;
            }
            else
            {
                high = middle - 1;
            }
        }

        return result < 0 ? null : quotes[result];
    }

    public IReadOnlyList<string> GetInvestorIds()
    {
        HashSet<string> fundOwnerIds = _investmentsByOwner.Values
            .SelectMany(investments => investments)
            .Where(investment => investment is { Type: InvestmentType.Fund, FundOwnerId: not null })
            .Select(investment => investment.FundOwnerId!)
            .ToHashSet(StringComparer.Ordinal);

        return _investmentsByOwner.Keys
            .Where(ownerId => !fundOwnerIds.Contains(ownerId))
            .OrderBy(SortKey)
            .ThenBy(ownerId => ownerId, StringComparer.Ordinal)
            .ToList();

        static int SortKey(string id)
        {
            int i = 0;
            while (i < id.Length && !char.IsDigit(id[i])) i++;
            return i < id.Length && int.TryParse(id.AsSpan(i), out int number) ? number : int.MaxValue;
        }
    }

    private static Dictionary<string, List<Investment>> LoadInvestments(string path)
    {
        var result = new Dictionary<string, List<Investment>>(StringComparer.Ordinal);

        foreach (CsvRow row in ReadCsv(path, expectedColumns: 6))
        {
            var investment = new Investment(
                OwnerId: row.Columns[0],
                InvestmentId: row.Columns[1],
                Type: ParseInvestmentType(row.Columns[2], row),
                Isin: NullIfEmpty(row.Columns[3]),
                City: NullIfEmpty(row.Columns[4]),
                FundOwnerId: NullIfEmpty(row.Columns[5]));

            AddToLookup(result, investment.OwnerId, investment);
        }

        return result;
    }

    private static Dictionary<string, Transaction[]> LoadTransactions(string path)
    {
        var grouped = new Dictionary<string, List<Transaction>>(StringComparer.Ordinal);

        foreach (CsvRow row in ReadCsv(path, expectedColumns: 4))
        {
            var transaction = new Transaction(
                InvestmentId: row.Columns[0],
                Type: row.Columns[1],
                Date: ParseDate(row.Columns[2], row),
                Value: ParseDecimal(row.Columns[3], row));

            AddToLookup(grouped, transaction.InvestmentId, transaction);
        }

        return grouped.ToDictionary(
            pair => pair.Key,
            pair => pair.Value.OrderBy(t => t.Date).ToArray(),
            StringComparer.Ordinal);
    }

    private static Dictionary<string, Quote[]> LoadQuotes(string path)
    {
        var result = new Dictionary<string, List<Quote>>(StringComparer.Ordinal);

        foreach (CsvRow row in ReadCsv(path, expectedColumns: 3))
        {
            var quote = new Quote(
                Isin: row.Columns[0],
                Date: ParseDate(row.Columns[1], row),
                PricePerShare: ParseDecimal(row.Columns[2], row));

            AddToLookup(result, quote.Isin, quote);
        }

        return result.ToDictionary(
            pair => pair.Key,
            pair => pair.Value.OrderBy(q => q.Date).ToArray(),
            StringComparer.Ordinal);
    }

    private static IEnumerable<CsvRow> ReadCsv(string path, int expectedColumns)
    {
        using var reader = new StreamReader(path);
        _ = reader.ReadLine();
        int lineNumber = 1;

        while (reader.ReadLine() is { } line)
        {
            lineNumber++;

            if (string.IsNullOrWhiteSpace(line))
                continue;

            string[] columns = line.Split(';', StringSplitOptions.TrimEntries);

            if (columns.Length != expectedColumns)
                throw new InvalidDataException($"{Path.GetFileName(path)} line {lineNumber}: expected {expectedColumns} columns, got {columns.Length}.");

            yield return new CsvRow(path, lineNumber, columns);
        }
    }

    private static InvestmentType ParseInvestmentType(string value, CsvRow row)
    {
        return value switch
        {
            "Stock" => InvestmentType.Stock,
            "RealEstate" => InvestmentType.RealEstate,
            "Fonds" => InvestmentType.Fund,
            _ => throw new InvalidDataException($"{Path.GetFileName(row.Path)} line {row.LineNumber}: unknown investment type '{value}'.")
        };
    }

    private static DateOnly ParseDate(string value, CsvRow row)
    {
        if (DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateOnly date))
            return date;

        throw new InvalidDataException($"{Path.GetFileName(row.Path)} line {row.LineNumber}: invalid date '{value}'.");
    }

    private static decimal ParseDecimal(string value, CsvRow row)
    {
        if (decimal.TryParse(value, NumberStyles.Number, CultureInfo.InvariantCulture, out decimal number))
            return number;

        throw new InvalidDataException($"{Path.GetFileName(row.Path)} line {row.LineNumber}: invalid decimal value '{value}'.");
    }

    private static void AddToLookup<TKey, TValue>(Dictionary<TKey, List<TValue>> lookup, TKey key, TValue value)
        where TKey : notnull
    {
        if (!lookup.TryGetValue(key, out List<TValue>? values))
        {
            values = [];
            lookup.Add(key, values);
        }

        values.Add(value);
    }

    private static int LastIndexOnOrBefore(Transaction[] transactions, DateOnly date)
    {
        int low = 0;
        int high = transactions.Length - 1;
        int result = -1;

        while (low <= high)
        {
            int middle = low + (high - low) / 2;

            if (transactions[middle].Date <= date)
            {
                result = middle;
                low = middle + 1;
            }
            else
            {
                high = middle - 1;
            }
        }

        return result;
    }

    private static string? NullIfEmpty(string value) => string.IsNullOrWhiteSpace(value) ? null : value;
    private sealed record CsvRow(string Path, int LineNumber, string[] Columns);
}
