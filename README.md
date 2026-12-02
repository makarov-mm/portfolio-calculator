# Portfolio Calculator

[![license MIT](https://img.shields.io/badge/license-MIT-blue)](LICENSE)
![C#](https://img.shields.io/badge/C%23-239120)
![.NET 11](https://img.shields.io/badge/.NET-11-512BD4?logo=dotnet&logoColor=white)
![WPF](https://img.shields.io/badge/WPF-512BD4)

[![GitHub Sponsors](https://img.shields.io/github/sponsors/makarov-mm?style=flat&logo=github)](https://github.com/sponsors/makarov-mm)
[![LinkedIn](https://img.shields.io/badge/LinkedIn-0A66C2?logo=linkedin&logoColor=white)](https://www.linkedin.com/in/makarov-mm/)
[![Threads](https://img.shields.io/badge/Threads-000000?logo=threads&logoColor=white)](https://www.threads.net/@m.m.makarov)
[![Instagram](https://img.shields.io/badge/Instagram-E4405F?logo=instagram&logoColor=white)](https://www.instagram.com/m.m.makarov/)

A small C# console and Windows (WPF) application that calculates the value of an investor's portfolio for a given reference date.

The portfolio may contain stocks, real estate investments and funds. Funds can contain other investments, including nested funds.

![Screenshot](screenshot.png)

## Requirements

- .NET 11 SDK (C# 14)

## Project structure

```text
Portfolio/
  Application/        PortfolioCalculator: valuation, breakdowns, the holdings tree
  Domain/             Investment types, transactions, quotes, repository interface, natural ordering
  Infrastructure/     CSV loading, per-investment transaction ledgers, quote lookup
  Data/               Input CSV files
  Program.cs          Console application entry point

Portfolio.Wpf/
  ViewModels/         Presentation logic (selection, exposure summary, lazy tree, formatting)
  Mvvm/               INotifyPropertyChanged base type
  MainWindow.xaml     Investor/date selection and expandable holdings tree
  App.xaml            Application entry point
```

## Input files

The application reads three semicolon-separated CSV files:

- `Investments.csv` — assigns investors and funds to their investments.
- `Transactions.csv` — contains investment transactions.
- `Quotes.csv` — contains historical stock prices.

By default, the application expects the `Data` directory to be available next to the compiled executable. The project file copies the CSV files from `Portfolio/Data` to the output directory during build.

A custom data directory can also be passed as the first command-line argument.

## Build

From the repository root:

```bash
dotnet build Portfolio.slnx
```

## Run

Using the default data directory:

```bash
dotnet run --project Portfolio
```

After the application starts, enter one query per line in the following format:

```text
yyyy-MM-dd;InvestorId
```

Example:

```text
2020-06-01;Investor1
```

The application prints one portfolio value per input line; a line that is not in this format is reported on standard error and skipped. An empty line terminates the program.

## Desktop viewer (WPF)

`Portfolio.Wpf` is an optional desktop front-end built on the same calculation core. It targets `net11.0-windows` and requires Windows.

Pick an investor and a reference date. The window shows the total portfolio value, a look-through exposure summary by asset class, and an expandable tree of holdings built on the same calculation core.

The tree mirrors the actual ownership structure. The top level lists the investor's direct holdings and one node per fund they own. When the same fund is held through several positions, that fund appears once and expands into its individual positions; each position then expands into the fund's underlying investments. Children are loaded lazily, so a fund is only resolved when opened. Every node shows its weighted value and its share of the portfolio, and the children of any node sum back to that node's value. A collapsed tree therefore shows holdings at fund level; expanding reveals the look-through down to individual stocks and real estate.

Run it with:

```bash
dotnet run --project Portfolio.Wpf
```

The same three CSV files are reused: the project links them from `Portfolio/Data` and copies them to its output directory. A different data directory can be passed as the first command-line argument. Money, percentages and the date picker all use German formatting (the data is in euros). If the data contains a circular fund reference, the window shows the error instead of a value.

## Calculation rules

The portfolio value is calculated using all transactions up to and including the reference date.

For stocks, the value is calculated as:

```text
number of shares * latest available stock price on or before the reference date
```

For real estate investments, the value is calculated as the sum of all `Estate` and `Building` transactions up to the reference date.

For funds, the value is calculated as:

```text
owned percentage share * total value of the fund's contained investments
```

Nested funds are supported. Circular fund references are detected and rejected.

## Implementation notes

- Monetary and numeric values are handled with `decimal`.
- Dates are parsed using the `yyyy-MM-dd` format only.
- CSV files are parsed using `;` as separator and invariant culture. Unknown investment or transaction types, missing ISIN/city/fund fields and malformed values are reported with file name and line number.
- Investments are modelled as `StockInvestment`, `RealEstateInvestment` and `FundInvestment`; transaction types are an enum.
- Each investment's transactions are kept in date order with running totals per type, so a "total up to date" lookup is a binary search; quotes are looked up the same way.
- Within one valuation each fund is valued once, however many positions refer to it.
- If an investor, investment, transaction or quote cannot be found, the missing part contributes `0` to the final portfolio value.
- Fund percentages are treated as decimal ratios as provided by the input data, for example `0.25` means 25%.

## Support

If you found this project interesting or useful, you can [support my work on GitHub Sponsors](https://github.com/sponsors/makarov-mm).