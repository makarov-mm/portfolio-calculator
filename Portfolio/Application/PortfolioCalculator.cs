using Portfolio.Domain;

namespace Portfolio.Application;

public sealed class PortfolioCalculator(IPortfolioRepository repository)
{
    public decimal CalculatePortfolioValue(string investorId, DateOnly referenceDate)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(investorId);
        var visitedFunds = new HashSet<string>(StringComparer.Ordinal);
        var ownerValueCache = new Dictionary<string, decimal>(StringComparer.Ordinal);
        return CalculateOwnerValue(investorId, referenceDate, visitedFunds, ownerValueCache);
    }

    private decimal CalculateOwnerValue(string ownerId, DateOnly referenceDate, HashSet<string> visitedFunds, Dictionary<string, decimal> cache)
    {
        if (cache.TryGetValue(ownerId, out decimal cached))
            return cached;
            
        decimal result = 0m;

        foreach (Investment investment in repository.GetInvestmentsByOwner(ownerId))
        {
            result += investment.Type switch
            {
                InvestmentType.Stock => CalculateStockValue(investment, referenceDate),
                InvestmentType.RealEstate => CalculateRealEstateValue(investment, referenceDate),
                InvestmentType.Fund => CalculateFundValue(investment, referenceDate, visitedFunds, cache),
                _ => throw new InvalidOperationException($"Unknown investment type '{investment.Type}'.")
            };
        }

        cache[ownerId] = result;
        return result;
    }

    private decimal CalculateStockValue(Investment investment, DateOnly referenceDate)
    {
        if (investment.Isin is null)
            return 0m;

        Quote? quote = repository.GetLatestPrice(investment.Isin, referenceDate);

        if (quote is null)
            return 0m;

        decimal shares = repository.GetTransactions(investment.InvestmentId, referenceDate)
            .Where(t => t.Type == TransactionTypes.Shares)
            .Sum(t => t.Value);

        return shares * quote.PricePerShare;
    }

    private decimal CalculateRealEstateValue(Investment investment, DateOnly referenceDate)
    {
        IReadOnlyList<Transaction> transactions = repository.GetTransactions(investment.InvestmentId, referenceDate);

        return transactions
            .Where(t => t.Type is TransactionTypes.Estate or TransactionTypes.Building)
            .Sum(t => t.Value);
    }

    private decimal CalculateFundValue(Investment investment, DateOnly referenceDate, HashSet<string> visitedFunds, Dictionary<string, decimal> cache)
    {
        if (investment.FundOwnerId is null)
            return 0m;

        if (!visitedFunds.Add(investment.FundOwnerId))
            throw new InvalidOperationException($"Circular fund reference detected for '{investment.FundOwnerId}'.");

        try
        {
            decimal percentage = GetFundPercentage(investment, referenceDate);

            return percentage * CalculateOwnerValue(investment.FundOwnerId, referenceDate, visitedFunds, cache);
        }
        finally
        {
            visitedFunds.Remove(investment.FundOwnerId);
        }
    }

    public PortfolioBreakdown CalculateBreakdown(string investorId, DateOnly referenceDate, BreakdownMode mode)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(investorId);

        List<AssetLine> lines = mode == BreakdownMode.Direct
            ? BuildDirectLines(investorId, referenceDate)
            : BuildLookThroughLines(investorId, referenceDate);

        decimal total = lines.Sum(line => line.Value);

        return new PortfolioBreakdown(
            investorId,
            referenceDate,
            mode,
            total,
            lines.OrderByDescending(line => line.Value).ToList());
    }

    public IReadOnlyList<PortfolioNode> GetChildren(string ownerId, DateOnly referenceDate, decimal weight)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(ownerId);

        var visitedFunds = new HashSet<string>(StringComparer.Ordinal);
        var cache = new Dictionary<string, decimal>(StringComparer.Ordinal);
        var nodes = new List<PortfolioNode>();
        var fundHoldings = new Dictionary<string, List<Investment>>(StringComparer.Ordinal);

        foreach (Investment investment in repository.GetInvestmentsByOwner(ownerId))
        {
            switch (investment.Type)
            {
                case InvestmentType.Stock:
                    nodes.Add(new PortfolioNode(
                        PortfolioNodeKind.Leaf, InvestmentType.Stock,
                        investment.InvestmentId, investment.Isin,
                        CalculateStockValue(investment, referenceDate) * weight,
                        0m, null, 0m, []));
                    break;

                case InvestmentType.RealEstate:
                    nodes.Add(new PortfolioNode(
                        PortfolioNodeKind.Leaf, InvestmentType.RealEstate,
                        investment.InvestmentId, investment.City,
                        CalculateRealEstateValue(investment, referenceDate) * weight,
                        0m, null, 0m, []));
                    break;

                case InvestmentType.Fund when investment.FundOwnerId is { } fundOwnerId:
                    if (!fundHoldings.TryGetValue(fundOwnerId, out List<Investment>? holdings))
                    {
                        holdings = new List<Investment>();
                        fundHoldings[fundOwnerId] = holdings;
                    }

                    holdings.Add(investment);
                    break;
            }
        }

        foreach ((string fundOwnerId, List<Investment> holdings) in fundHoldings)
        {
            decimal fundValue = CalculateOwnerValue(fundOwnerId, referenceDate, visitedFunds, cache);

            if (holdings.Count == 1)
            {
                nodes.Add(CreateHolding(holdings[0], fundOwnerId, fundValue, weight, referenceDate, fundOwnerId));
                continue;
            }

            List<PortfolioNode> holdingNodes = holdings
                .Select(holding => CreateHolding(holding, fundOwnerId, fundValue, weight, referenceDate, holding.InvestmentId))
                .OrderByDescending(node => node.Value)
                .ToList();

            nodes.Add(new PortfolioNode(
                PortfolioNodeKind.FundGroup,
                InvestmentType.Fund,
                fundOwnerId,
                null,
                holdingNodes.Sum(node => node.Value),
                holdingNodes.Sum(node => node.Percentage),
                fundOwnerId,
                0m,
                holdingNodes));
        }

        return nodes
            .OrderByDescending(node => node.Value)
            .ToList();
    }

    private PortfolioNode CreateHolding(Investment investment, string fundOwnerId, decimal fundValue, decimal weight, DateOnly referenceDate, string title)
    {
        decimal percentage = GetFundPercentage(investment, referenceDate);

        return new PortfolioNode(
            PortfolioNodeKind.FundHolding,
            InvestmentType.Fund,
            title,
            null,
            percentage * fundValue * weight,
            percentage,
            fundOwnerId,
            weight * percentage,
            []);
    }

    private List<AssetLine> BuildDirectLines(string investorId, DateOnly referenceDate)
    {
        var lines = new List<AssetLine>();
        var visitedFunds = new HashSet<string>(StringComparer.Ordinal);
        var cache = new Dictionary<string, decimal>(StringComparer.Ordinal);

        foreach (Investment investment in repository.GetInvestmentsByOwner(investorId))
        {
            decimal value = investment.Type switch
            {
                InvestmentType.Stock => CalculateStockValue(investment, referenceDate),
                InvestmentType.RealEstate => CalculateRealEstateValue(investment, referenceDate),
                InvestmentType.Fund => CalculateFundValue(investment, referenceDate, visitedFunds, cache),
                _ => throw new InvalidOperationException($"Unknown investment type '{investment.Type}'.")
            };

            if (value != 0m)
                lines.Add(new AssetLine(investment.Type, investment.InvestmentId, DescribeInvestment(investment), value));
        }

        return lines;
    }

    private List<AssetLine> BuildLookThroughLines(string investorId, DateOnly referenceDate)
    {
        var stocks = new Dictionary<string, decimal>(StringComparer.Ordinal);
        var realEstate = new Dictionary<string, (string? City, decimal Value)>(StringComparer.Ordinal);
        var visitedFunds = new HashSet<string>(StringComparer.Ordinal);

        AccumulateLookThrough(investorId, referenceDate, 1m, visitedFunds, stocks, realEstate);

        var lines = new List<AssetLine>();

        foreach (KeyValuePair<string, decimal> stock in stocks)
        {
            if (stock.Value != 0m)
                lines.Add(new AssetLine(InvestmentType.Stock, stock.Key, null, stock.Value));
        }

        foreach (KeyValuePair<string, (string? City, decimal Value)> estate in realEstate)
        {
            if (estate.Value.Value != 0m)
                lines.Add(new AssetLine(InvestmentType.RealEstate, estate.Key, estate.Value.City, estate.Value.Value));
        }

        return lines;
    }

    private void AccumulateLookThrough(
        string ownerId,
        DateOnly referenceDate,
        decimal weight,
        HashSet<string> visitedFunds,
        Dictionary<string, decimal> stocks,
        Dictionary<string, (string? City, decimal Value)> realEstate)
    {
        foreach (Investment investment in repository.GetInvestmentsByOwner(ownerId))
        {
            switch (investment.Type)
            {
                case InvestmentType.Stock when investment.Isin is { } isin:
                    decimal stockValue = CalculateStockValue(investment, referenceDate) * weight;
                    stocks[isin] = stocks.GetValueOrDefault(isin) + stockValue;
                    break;

                case InvestmentType.RealEstate:
                    decimal estateValue = CalculateRealEstateValue(investment, referenceDate) * weight;
                    decimal accumulated = realEstate.TryGetValue(investment.InvestmentId, out (string? City, decimal Value) current)
                        ? current.Value
                        : 0m;
                    realEstate[investment.InvestmentId] = (investment.City, accumulated + estateValue);
                    break;

                case InvestmentType.Fund when investment.FundOwnerId is { } fundOwnerId:
                    if (!visitedFunds.Add(fundOwnerId))
                        throw new InvalidOperationException($"Circular fund reference detected for '{fundOwnerId}'.");

                    try
                    {
                        decimal percentage = GetFundPercentage(investment, referenceDate);
                        AccumulateLookThrough(fundOwnerId, referenceDate, weight * percentage, visitedFunds, stocks, realEstate);
                    }
                    finally
                    {
                        visitedFunds.Remove(fundOwnerId);
                    }

                    break;
            }
        }
    }

    private decimal GetFundPercentage(Investment investment, DateOnly referenceDate) =>
        repository.GetTransactions(investment.InvestmentId, referenceDate)
            .Where(t => t.Type == TransactionTypes.Percentage)
            .Sum(t => t.Value);

    private static string? DescribeInvestment(Investment investment) => investment.Type switch
    {
        InvestmentType.Stock => investment.Isin,
        InvestmentType.RealEstate => investment.City,
        InvestmentType.Fund => investment.FundOwnerId,
        _ => null
    };
}

public static class TransactionTypes
{
    public const string Shares = "Shares";
    public const string Estate = "Estate";
    public const string Building = "Building";
    public const string Percentage = "Percentage";
}
