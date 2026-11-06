// Reads "yyyy-MM-dd;InvestorId" queries from standard input, one per line,
// and prints the investor's portfolio value on that date. An empty line ends
// the program. The data directory defaults to Data/ next to the executable.
using System.Globalization;
using Portfolio.Application;
using Portfolio.Infrastructure;

string dataDirectory = args.Length > 0 ? args[0] : Path.Combine(AppContext.BaseDirectory, "Data");
var calculator = new PortfolioCalculator(CsvPortfolioRepository.Load(dataDirectory));

while (Console.ReadLine() is { } line && !string.IsNullOrWhiteSpace(line))
{
    if (!TryParseQuery(line, out DateOnly date, out string investorId))
    {
        Console.Error.WriteLine($"Invalid input: '{line}'. Expected: yyyy-MM-dd;InvestorId");
        continue;
    }

    Console.WriteLine(calculator.CalculatePortfolioValue(investorId, date).ToString("F2", CultureInfo.InvariantCulture));
}

static bool TryParseQuery(string line, out DateOnly date, out string investorId)
{
    date = default;
    investorId = string.Empty;

    string[] parts = line.Split(';', 2, StringSplitOptions.TrimEntries);
    if (parts.Length != 2 || parts[1].Length == 0)
        return false;

    // Only the documented format: a lenient parse would read 01.06.2020 as January 6th.
    if (!DateOnly.TryParseExact(parts[0], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out date))
        return false;

    investorId = parts[1];
    return true;
}
