using Portfolio.Application;
using Portfolio.Domain;
using Xunit;

namespace Portfolio.Tests;

public sealed class FakeRepository : IPortfolioRepository
{
    private readonly List<Investment> _investments = [];
    private readonly List<Transaction> _transactions = [];
    private readonly List<Quote> _quotes = [];

    public void AddInvestment(Investment investment) => _investments.Add(investment);
    public void AddTransaction(Transaction transaction) => _transactions.Add(transaction);
    public void AddQuote(string isin, DateOnly date, decimal price) => _quotes.Add(new Quote(isin, date, price));

    public IReadOnlyList<Investment> GetInvestmentsByOwner(string ownerId) =>
        _investments.Where(i => i.OwnerId == ownerId).ToList();

    public IReadOnlyList<Transaction> GetTransactions(string investmentId, DateOnly upTo) =>
        _transactions
            .Where(t => t.InvestmentId == investmentId && t.Date <= upTo)
            .OrderBy(t => t.Date)
            .ToList();

    public Quote? GetLatestPrice(string isin, DateOnly onOrBefore) =>
        _quotes
            .Where(q => q.Isin == isin && q.Date <= onOrBefore)
            .OrderByDescending(q => q.Date)
            .FirstOrDefault();

    public IReadOnlyList<string> GetInvestorIds()
    {
        HashSet<string> fundOwnerIds = _investments
            .Where(i => i.Type == InvestmentType.Fund && i.FundOwnerId is not null)
            .Select(i => i.FundOwnerId!)
            .ToHashSet(StringComparer.Ordinal);

        return _investments
            .Select(i => i.OwnerId)
            .Distinct()
            .Where(ownerId => !fundOwnerIds.Contains(ownerId))
            .OrderBy(ownerId => ownerId, StringComparer.Ordinal)
            .ToList();
    }
}

public sealed class PortfolioCalculatorTests
{
    private static readonly DateOnly RefDate = new(2020, 6, 1);

    [Fact]
    public void Stock_ValueIsSharesTimesLatestPrice()
    {
        var repo = new FakeRepository();
        repo.AddInvestment(new Investment("Investor1", "Inv1", InvestmentType.Stock, "ISIN1", null, null));
        repo.AddTransaction(new Transaction("Inv1", TransactionTypes.Shares, new DateOnly(2020, 1, 1), 10m));
        repo.AddQuote("ISIN1", new DateOnly(2020, 5, 31), 100m);

        decimal result = Calculate(repo, "Investor1");

        Assert.Equal(1_000m, result);
    }

    [Fact]
    public void Stock_UsesNetSharesBeforeReferenceDate()
    {
        var repo = new FakeRepository();
        repo.AddInvestment(new Investment("Investor1", "Inv1", InvestmentType.Stock, "ISIN1", null, null));
        repo.AddTransaction(new Transaction("Inv1", TransactionTypes.Shares, new DateOnly(2020, 1, 1), 10m));
        repo.AddTransaction(new Transaction("Inv1", TransactionTypes.Shares, new DateOnly(2020, 3, 1), -3m));
        repo.AddTransaction(new Transaction("Inv1", TransactionTypes.Shares, new DateOnly(2020, 6, 2), 100m));
        repo.AddQuote("ISIN1", RefDate, 50m);

        decimal result = Calculate(repo, "Investor1");

        Assert.Equal(350m, result);
    }

    [Fact]
    public void Stock_ReturnsZeroWhenNoQuoteExistsBeforeReferenceDate()
    {
        var repo = new FakeRepository();
        repo.AddInvestment(new Investment("Investor1", "Inv1", InvestmentType.Stock, "ISIN1", null, null));
        repo.AddTransaction(new Transaction("Inv1", TransactionTypes.Shares, new DateOnly(2020, 1, 1), 5m));
        repo.AddQuote("ISIN1", new DateOnly(2020, 6, 2), 100m);

        decimal result = Calculate(repo, "Investor1");

        Assert.Equal(0m, result);
    }

    [Fact]
    public void RealEstate_SumsEstateAndBuildingValues()
    {
        var repo = new FakeRepository();
        repo.AddInvestment(new Investment("Investor1", "Inv1", InvestmentType.RealEstate, null, "Berlin", null));
        repo.AddTransaction(new Transaction("Inv1", TransactionTypes.Estate, new DateOnly(2019, 1, 1), 300_000m));
        repo.AddTransaction(new Transaction("Inv1", TransactionTypes.Estate, new DateOnly(2019, 6, 1), -1_000m));
        repo.AddTransaction(new Transaction("Inv1", TransactionTypes.Building, new DateOnly(2019, 1, 1), 400_000m));
        repo.AddTransaction(new Transaction("Inv1", TransactionTypes.Building, new DateOnly(2020, 1, 1), 2_000m));
        repo.AddTransaction(new Transaction("Inv1", TransactionTypes.Building, new DateOnly(2020, 6, 2), 999_999m));

        decimal result = Calculate(repo, "Investor1");

        Assert.Equal(701_000m, result);
    }

    [Fact]
    public void Fund_MultipliesShareByFundPortfolioValue()
    {
        var repo = new FakeRepository();
        repo.AddInvestment(new Investment("Investor1", "InvF", InvestmentType.Fund, null, null, "Fund1"));
        repo.AddTransaction(new Transaction("InvF", TransactionTypes.Percentage, new DateOnly(2019, 1, 1), 0.5m));

        repo.AddInvestment(new Investment("Fund1", "InvS", InvestmentType.Stock, "ISIN1", null, null));
        repo.AddTransaction(new Transaction("InvS", TransactionTypes.Shares, new DateOnly(2019, 1, 1), 100m));
        repo.AddQuote("ISIN1", RefDate, 100m);

        decimal result = Calculate(repo, "Investor1");

        Assert.Equal(5_000m, result);
    }

    [Fact]
    public void Fund_CanBeNested()
    {
        var repo = new FakeRepository();
        repo.AddInvestment(new Investment("Investor1", "InvF1", InvestmentType.Fund, null, null, "Fund1"));
        repo.AddTransaction(new Transaction("InvF1", TransactionTypes.Percentage, new DateOnly(2019, 1, 1), 1.0m));

        repo.AddInvestment(new Investment("Fund1", "InvF2", InvestmentType.Fund, null, null, "Fund2"));
        repo.AddTransaction(new Transaction("InvF2", TransactionTypes.Percentage, new DateOnly(2019, 1, 1), 0.5m));

        repo.AddInvestment(new Investment("Fund2", "InvS", InvestmentType.Stock, "ISIN1", null, null));
        repo.AddTransaction(new Transaction("InvS", TransactionTypes.Shares, new DateOnly(2019, 1, 1), 10m));
        repo.AddQuote("ISIN1", RefDate, 100m);

        decimal result = Calculate(repo, "Investor1");

        Assert.Equal(500m, result);
    }

    [Fact]
    public void InvestorPortfolio_SumsAllInvestments()
    {
        var repo = new FakeRepository();
        repo.AddInvestment(new Investment("Investor1", "Stock1", InvestmentType.Stock, "ISIN1", null, null));
        repo.AddTransaction(new Transaction("Stock1", TransactionTypes.Shares, new DateOnly(2019, 1, 1), 2m));
        repo.AddQuote("ISIN1", RefDate, 50m);

        repo.AddInvestment(new Investment("Investor1", "Estate1", InvestmentType.RealEstate, null, "Berlin", null));
        repo.AddTransaction(new Transaction("Estate1", TransactionTypes.Estate, new DateOnly(2019, 1, 1), 100m));
        repo.AddTransaction(new Transaction("Estate1", TransactionTypes.Building, new DateOnly(2019, 1, 1), 200m));

        decimal result = Calculate(repo, "Investor1");

        Assert.Equal(400m, result);
    }

    [Fact]
    public void EmptyPortfolio_ReturnsZero()
    {
        var repo = new FakeRepository();
        decimal result = Calculate(repo, "Investor9999");
        Assert.Equal(0m, result);
    }

    [Fact]
    public void Breakdown_LookThrough_TotalEqualsPortfolioValue()
    {
        var repo = new FakeRepository();
        repo.AddInvestment(new Investment("Investor1", "InvF", InvestmentType.Fund, null, null, "Fund1"));
        repo.AddTransaction(new Transaction("InvF", TransactionTypes.Percentage, new DateOnly(2019, 1, 1), 0.5m));
        repo.AddInvestment(new Investment("Fund1", "InvS", InvestmentType.Stock, "ISIN1", null, null));
        repo.AddTransaction(new Transaction("InvS", TransactionTypes.Shares, new DateOnly(2019, 1, 1), 100m));
        repo.AddQuote("ISIN1", RefDate, 100m);

        var calculator = new PortfolioCalculator(repo);
        decimal total = calculator.CalculatePortfolioValue("Investor1", RefDate);
        PortfolioBreakdown breakdown = calculator.CalculateBreakdown("Investor1", RefDate, BreakdownMode.LookThrough);

        Assert.Equal(total, breakdown.TotalValue);
        Assert.Equal(5_000m, breakdown.TotalValue);
    }

    [Fact]
    public void Breakdown_LookThrough_AggregatesStockExposureAcrossFunds()
    {
        var repo = new FakeRepository();
        repo.AddInvestment(new Investment("Investor1", "InvFa", InvestmentType.Fund, null, null, "FundA"));
        repo.AddTransaction(new Transaction("InvFa", TransactionTypes.Percentage, new DateOnly(2019, 1, 1), 0.5m));
        repo.AddInvestment(new Investment("Investor1", "InvFb", InvestmentType.Fund, null, null, "FundB"));
        repo.AddTransaction(new Transaction("InvFb", TransactionTypes.Percentage, new DateOnly(2019, 1, 1), 0.25m));

        repo.AddInvestment(new Investment("FundA", "StockA", InvestmentType.Stock, "ISIN1", null, null));
        repo.AddTransaction(new Transaction("StockA", TransactionTypes.Shares, new DateOnly(2019, 1, 1), 10m));
        repo.AddInvestment(new Investment("FundB", "StockB", InvestmentType.Stock, "ISIN1", null, null));
        repo.AddTransaction(new Transaction("StockB", TransactionTypes.Shares, new DateOnly(2019, 1, 1), 20m));
        repo.AddQuote("ISIN1", RefDate, 100m);

        var calculator = new PortfolioCalculator(repo);
        PortfolioBreakdown breakdown = calculator.CalculateBreakdown("Investor1", RefDate, BreakdownMode.LookThrough);

        AssetLine line = Assert.Single(breakdown.Lines);
        Assert.Equal(InvestmentType.Stock, line.Type);
        Assert.Equal("ISIN1", line.Name);
        Assert.Equal(1_000m, line.Value);
        Assert.Equal(1_000m, breakdown.TotalValue);
    }

    [Fact]
    public void GetChildren_ReconcilesWithPortfolioValueAtEachLevel()
    {
        var repo = new FakeRepository();
        repo.AddInvestment(new Investment("Investor1", "InvF", InvestmentType.Fund, null, null, "Fund1"));
        repo.AddTransaction(new Transaction("InvF", TransactionTypes.Percentage, new DateOnly(2019, 1, 1), 0.5m));
        repo.AddInvestment(new Investment("Investor1", "InvDirect", InvestmentType.Stock, "ISIN2", null, null));
        repo.AddTransaction(new Transaction("InvDirect", TransactionTypes.Shares, new DateOnly(2019, 1, 1), 5m));
        repo.AddQuote("ISIN2", RefDate, 100m);
        repo.AddInvestment(new Investment("Fund1", "InvS", InvestmentType.Stock, "ISIN1", null, null));
        repo.AddTransaction(new Transaction("InvS", TransactionTypes.Shares, new DateOnly(2019, 1, 1), 100m));
        repo.AddQuote("ISIN1", RefDate, 100m);

        var calculator = new PortfolioCalculator(repo);
        decimal total = calculator.CalculatePortfolioValue("Investor1", RefDate);
        IReadOnlyList<PortfolioNode> roots = calculator.GetChildren("Investor1", RefDate, 1m);

        Assert.Equal(total, roots.Sum(node => node.Value));
        Assert.Equal(5_500m, total);

        PortfolioNode fundNode = roots.Single(node => node.Type == InvestmentType.Fund);
        IReadOnlyList<PortfolioNode> fundChildren = calculator.GetChildren(fundNode.FundOwnerId!, RefDate, fundNode.ChildWeight);
        Assert.Equal(fundNode.Value, fundChildren.Sum(node => node.Value));
    }

    private static decimal Calculate(FakeRepository repo, string ownerId) => new PortfolioCalculator(repo).CalculatePortfolioValue(ownerId, RefDate);
}
