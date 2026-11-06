using Portfolio.Domain;

namespace Portfolio.Infrastructure;

/// <summary>
/// One investment's transactions in date order with running totals per
/// type, so "the total up to a date" is a binary search and a lookup.
/// </summary>
internal sealed class TransactionLedger
{
    private static readonly int TypeCount = Enum.GetValues<TransactionType>().Length;

    private readonly DateOnly[] _dates;
    private readonly decimal[][] _runningTotals; // [type][transaction index]

    public TransactionLedger(IEnumerable<Transaction> transactions)
    {
        Transaction[] ordered = transactions.OrderBy(t => t.Date).ToArray();
        _dates = ordered.Select(t => t.Date).ToArray();
        _runningTotals = new decimal[TypeCount][];
        for (int type = 0; type < TypeCount; type++)
            _runningTotals[type] = new decimal[ordered.Length];

        var totals = new decimal[TypeCount];
        for (int i = 0; i < ordered.Length; i++)
        {
            totals[(int)ordered[i].Type] += ordered[i].Value;
            for (int type = 0; type < TypeCount; type++)
                _runningTotals[type][i] = totals[type];
        }
    }

    public decimal TotalUpTo(TransactionType type, DateOnly date)
    {
        int index = LastIndexOnOrBefore(_dates, date);
        return index < 0 ? 0m : _runningTotals[(int)type][index];
    }

    /// <summary>Index of the last element &lt;= <paramref name="date"/> in an ascending array, or -1.</summary>
    public static int LastIndexOnOrBefore(DateOnly[] dates, DateOnly date)
    {
        int low = 0, high = dates.Length - 1, result = -1;
        while (low <= high)
        {
            int middle = low + (high - low) / 2;
            if (dates[middle] <= date)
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
}
