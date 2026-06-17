using Portfolio.Application;
using Portfolio.Infrastructure;
using System.Globalization;

string dataDirectory = args.Length > 0 ? args[0] : Path.Combine(AppContext.BaseDirectory, "Data");
var repository = CsvPortfolioRepository.Load(dataDirectory);
var calculator = new PortfolioCalculator(repository);

while (Console.ReadLine() is { } line)
{
    if (string.IsNullOrWhiteSpace(line))
        break;

    if (!TryReadQuery(line, out DateOnly date, out string investorId))
    {
        Console.Error.WriteLine($"Invalid input: '{line}'. Expected: yyyy-MM-dd;InvestorId");
        continue;
    }

    decimal value = calculator.CalculatePortfolioValue(investorId, date);
    Console.WriteLine(value.ToString("F2", CultureInfo.InvariantCulture));
}

static bool TryReadQuery(string line, out DateOnly date, out string investorId)
{
    date = default;
    investorId = string.Empty;

    string[] parts = line.Split(';', 2, StringSplitOptions.TrimEntries);

    if (parts.Length != 2 || parts[1].Length == 0)
        return false;

    if (!DateOnly.TryParseExact(parts[0], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out date)
        &&
        !DateOnly.TryParse(parts[0], CultureInfo.InvariantCulture, DateTimeStyles.None, out date))
    {
        return false;
    }
    
    investorId = parts[1];
    return true;
}
