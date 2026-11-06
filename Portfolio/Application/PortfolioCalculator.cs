using System.Runtime.InteropServices;
using Portfolio.Domain;

namespace Portfolio.Application;

/// <summary>
/// Values portfolios as of a reference date: stocks at the latest quote,
/// real estate at cost, funds as the owned share of the fund's own portfolio,
/// recursively. A fund that (indirectly) contains itself is an error.
/// </summary>
public sealed class PortfolioCalculator(IPortfolioRepository repository)
{
    public decimal CalculatePortfolioValue(string investorId, DateOnly referenceDate)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(investorId);
        return new Valuation(repository, referenceDate).OwnerValue(investorId);
    }

    public PortfolioBreakdown CalculateBreakdown(string investorId, DateOnly referenceDate, BreakdownMode mode)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(investorId);
        var valuation = new Valuation(repository, referenceDate);

        List<AssetLine> lines = mode == BreakdownMode.Direct
            ? DirectLines(valuation, investorId)
            : LookThroughLines(valuation, investorId);

        return new PortfolioBreakdown(
            investorId,
            referenceDate,
            mode,
            lines.Sum(line => line.Value),
            lines.OrderByDescending(line => line.Value).ToList());
    }

    /// <summary>
    /// The rows under an owner in the holdings tree, each value multiplied by
    /// <paramref name="weight"/> (the share of the owner the investor holds).
    /// Several positions in the same fund are grouped under one node.
    /// </summary>
    public IReadOnlyList<PortfolioNode> GetChildren(string ownerId, DateOnly referenceDate, decimal weight)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(ownerId);
        var valuation = new Valuation(repository, referenceDate);
        var nodes = new List<PortfolioNode>();
        var fundHoldings = new Dictionary<string, List<FundInvestment>>(StringComparer.Ordinal);

        foreach (Investment investment in repository.GetInvestmentsByOwner(ownerId))
        {
            switch (investment)
            {
                case FundInvestment fund:
                    (CollectionsMarshal.GetValueRefOrAddDefault(fundHoldings, fund.FundId, out _) ??= []).Add(fund);
                    break;

                default:
                    nodes.Add(new PortfolioNode
                    {
                        Kind = PortfolioNodeKind.Leaf,
                        Type = investment.Type,
                        Title = investment.InvestmentId,
                        Detail = investment.Detail,
                        Value = valuation.DirectValue(investment) * weight,
                    });
                    break;
            }
        }

        foreach ((string fundId, List<FundInvestment> holdings) in fundHoldings)
        {
            decimal fundValue = valuation.OwnerValue(fundId);

            if (holdings.Count == 1)
            {
                nodes.Add(HoldingNode(valuation, holdings[0], fundValue, weight, title: fundId));
                continue;
            }

            List<PortfolioNode> holdingNodes = holdings
                .Select(holding => HoldingNode(valuation, holding, fundValue, weight, title: holding.InvestmentId))
                .OrderByDescending(node => node.Value)
                .ToList();

            nodes.Add(new PortfolioNode
            {
                Kind = PortfolioNodeKind.FundGroup,
                Type = InvestmentType.Fund,
                Title = fundId,
                Value = holdingNodes.Sum(node => node.Value),
                Percentage = holdingNodes.Sum(node => node.Percentage),
                FundId = fundId,
                Children = holdingNodes,
            });
        }

        return nodes.OrderByDescending(node => node.Value).ToList();
    }

    private static PortfolioNode HoldingNode(Valuation valuation, FundInvestment holding, decimal fundValue, decimal weight, string title)
    {
        decimal percentage = valuation.FundShare(holding);
        return new PortfolioNode
        {
            Kind = PortfolioNodeKind.FundHolding,
            Type = InvestmentType.Fund,
            Title = title,
            Value = percentage * fundValue * weight,
            Percentage = percentage,
            FundId = holding.FundId,
            ChildWeight = weight * percentage,
        };
    }

    private static List<AssetLine> DirectLines(Valuation valuation, string investorId)
    {
        var lines = new List<AssetLine>();
        foreach (Investment investment in valuation.Repository.GetInvestmentsByOwner(investorId))
        {
            decimal value = valuation.InvestmentValue(investment);
            if (value != 0m)
                lines.Add(new AssetLine(investment.Type, investment.InvestmentId, investment.Detail, value));
        }
        return lines;
    }

    private static List<AssetLine> LookThroughLines(Valuation valuation, string investorId)
    {
        // Stocks merge by ISIN across positions and funds; real estate stays per property.
        var stocks = new Dictionary<string, decimal>(StringComparer.Ordinal);
        var realEstate = new Dictionary<string, (string City, decimal Value)>(StringComparer.Ordinal);

        valuation.ForEachUnderlying(investorId, 1m, (investment, value) =>
        {
            switch (investment)
            {
                case StockInvestment stock:
                    stocks[stock.Isin] = stocks.GetValueOrDefault(stock.Isin) + value;
                    break;
                case RealEstateInvestment estate:
                    realEstate[estate.InvestmentId] = (estate.City, realEstate.GetValueOrDefault(estate.InvestmentId).Value + value);
                    break;
            }
        });

        var lines = new List<AssetLine>();
        foreach ((string isin, decimal value) in stocks)
            if (value != 0m)
                lines.Add(new AssetLine(InvestmentType.Stock, isin, null, value));
        foreach ((string id, (string city, decimal value)) in realEstate)
            if (value != 0m)
                lines.Add(new AssetLine(InvestmentType.RealEstate, id, city, value));
        return lines;
    }

    /// <summary>
    /// One reference date's worth of lookups: caches each owner's value and
    /// tracks the chain of funds being resolved to catch cycles.
    /// </summary>
    private sealed class Valuation(IPortfolioRepository repository, DateOnly date)
    {
        private readonly Dictionary<string, decimal> _ownerValues = new(StringComparer.Ordinal);
        private readonly HashSet<string> _fundsInProgress = new(StringComparer.Ordinal);

        public IPortfolioRepository Repository => repository;

        public decimal OwnerValue(string ownerId)
        {
            if (_ownerValues.TryGetValue(ownerId, out decimal cached))
                return cached;

            decimal total = 0m;
            foreach (Investment investment in repository.GetInvestmentsByOwner(ownerId))
                total += InvestmentValue(investment);

            _ownerValues[ownerId] = total;
            return total;
        }

        public decimal InvestmentValue(Investment investment) => investment switch
        {
            FundInvestment fund => FundShare(fund) * ResolveFund(fund.FundId),
            _ => DirectValue(investment),
        };

        /// <summary>Value of a stock or real estate position (0 for a fund).</summary>
        public decimal DirectValue(Investment investment) => investment switch
        {
            StockInvestment stock => repository.GetLatestQuote(stock.Isin, date) is { } quote
                ? repository.GetTransactionTotal(stock.InvestmentId, TransactionType.Shares, date) * quote.PricePerShare
                : 0m,
            RealEstateInvestment estate =>
                repository.GetTransactionTotal(estate.InvestmentId, TransactionType.Estate, date)
                + repository.GetTransactionTotal(estate.InvestmentId, TransactionType.Building, date),
            _ => 0m,
        };

        /// <summary>The share of the fund this position owns, as a ratio.</summary>
        public decimal FundShare(FundInvestment fund) =>
            repository.GetTransactionTotal(fund.InvestmentId, TransactionType.Percentage, date);

        /// <summary>
        /// Visits every stock and real estate position reachable from the
        /// owner, through funds, with its value weighted by the owned shares.
        /// </summary>
        public void ForEachUnderlying(string ownerId, decimal weight, Action<Investment, decimal> visit)
        {
            foreach (Investment investment in repository.GetInvestmentsByOwner(ownerId))
            {
                if (investment is FundInvestment fund)
                {
                    EnterFund(fund.FundId);
                    try
                    {
                        ForEachUnderlying(fund.FundId, weight * FundShare(fund), visit);
                    }
                    finally
                    {
                        _fundsInProgress.Remove(fund.FundId);
                    }
                }
                else
                {
                    visit(investment, DirectValue(investment) * weight);
                }
            }
        }

        private decimal ResolveFund(string fundId)
        {
            EnterFund(fundId);
            try
            {
                return OwnerValue(fundId);
            }
            finally
            {
                _fundsInProgress.Remove(fundId);
            }
        }

        private void EnterFund(string fundId)
        {
            if (!_fundsInProgress.Add(fundId))
                throw new InvalidOperationException($"Circular fund reference detected for '{fundId}'.");
        }
    }
}
