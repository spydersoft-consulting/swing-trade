using System.Globalization;
using System.Text.RegularExpressions;
using System.Xml;
using Spydersoft.SwingTrade.Contracts.Holdings;

namespace Spydersoft.SwingTrade.Api.Services.Holdings;

internal sealed record ParsedLot(DateOnly Acquired, decimal Quantity, decimal? CostBasis, LotOrigin Origin, DateOnly? GrantDate);

internal sealed record ParsedPosition(
    string Ticker, string Description, PositionKind Kind, decimal? Quantity, decimal? CostBasis, decimal? Price, decimal Value,
    List<ParsedLot> Lots);

/// <summary>Positions of one account. <see cref="Last4"/> and <see cref="Name"/> are null when the file does not say.</summary>
internal sealed record ParsedAccount(Broker Broker, string? Last4, string? Name, DateOnly? AsOf, string Source, List<ParsedPosition> Positions);

internal sealed record ParsedLotFile(string FileName, string Last4, string Ticker, List<ParsedLot> Lots);

internal sealed class ParsedUpload
{
    public List<ParsedAccount> Accounts { get; } = [];
    public List<ParsedLotFile> LotFiles { get; } = [];
    public List<string> Warnings { get; } = [];
}

/// <summary>A file that does not match a known layout. The message is shown to the user.</summary>
public sealed class HoldingsFileException(string message) : Exception(message);

/// <summary>Recognises a broker download by its headers. Unknown layouts are rejected, not guessed at.</summary>
internal static partial class HoldingsFileParser
{
    private const string FidelityPositions = "fidelity-positions-csv";
    private const string ETradeStockPlan = "etrade-stock-plan-xlsx";
    private const string EmployeePlan = "employee-plan-portfolio-xlsx";
    private const string PortfolioSheet = "Portfolio details";
    private const string AllocationColumn = "Allocation date";
    private const string InstrumentTypeColumn = "Instrument type";
    private const string QuantityColumn = "Outstanding quantity";
    private const string ValueColumn = "Estimated current outstanding value";
    private const string SymbolColumn = "Symbol";
    private const string CostBasisColumn = "Cost basis total";

    public static void Parse(string fileName, byte[] content, string? symbol, ParsedUpload upload)
    {
        try
        {
            if (content is [(byte)'P', (byte)'K', ..])
            {
                if (TableReaders.Sheet(content, PortfolioSheet) is { } portfolio)
                    ParseEmployeePlan(portfolio, symbol, upload);
                else
                    ParseETrade(content, upload);
                return;
            }

            var rows = TableReaders.Csv(content);
            if (rows.Count > 0 && Has(rows[0], "Account number", SymbolColumn, "Current value", CostBasisColumn))
                ParseFidelityPositions(rows, upload);
            else if (rows.FindIndex(r => Has(r, "Acquired", "Quantity", CostBasisColumn, "Share source")) is var header and >= 2)
                ParseFidelityLots(fileName, rows, header, upload);
            else
                throw new HoldingsFileException("This is not a Fidelity positions or tax lot download, or a stock plan workbook.");
        }
        catch (Exception e) when (e is InvalidDataException or XmlException or FormatException or OverflowException or ArgumentException)
        {
            throw new HoldingsFileException("The file could not be read.");
        }
    }

    private static void ParseFidelityPositions(List<string[]> rows, ParsedUpload upload)
    {
        var columns = new Columns(rows[0]);
        var asOf = DownloadDate(rows);
        var byAccount = new Dictionary<(string Last4, string Name), List<ParsedPosition>>();

        foreach (var row in rows.Skip(1).TakeWhile(r => r.Any(c => c.Length > 0)))
        {
            if (FidelityPosition(columns, row, upload) is not { } position) continue;

            var account = (Last4(columns.Get(row, "Account number")), columns.Get(row, "Account name"));
            if (!byAccount.TryGetValue(account, out var positions))
                byAccount[account] = positions = [];
            Add(positions, position);
        }

        if (byAccount.Count == 0)
            throw new HoldingsFileException("The positions file has no positions.");

        foreach (var ((last4, name), positions) in byAccount)
            upload.Accounts.Add(new ParsedAccount(Broker.Fidelity, last4, name, asOf, FidelityPositions, positions));
    }

    /// <summary>Null, with a warning, for a row that is not a position.</summary>
    private static ParsedPosition? FidelityPosition(Columns columns, string[] row, ParsedUpload upload)
    {
        var symbol = columns.Get(row, SymbolColumn);
        var cash = symbol.EndsWith("**", StringComparison.Ordinal);
        var ticker = symbol.TrimEnd('*').Trim().ToUpperInvariant();
        var usable = ticker.Length is > 0 and <= 16;
        var value = Number(columns.Get(row, "Current value"));
        var quantity = cash ? null : Number(columns.Get(row, "Quantity"));

        if (!usable || value is null || (!cash && quantity is null))
        {
            upload.Warnings.Add($"Skipped a row without a usable symbol, quantity and value{(usable ? $" ({ticker})" : "")}.");
            return null;
        }

        return new ParsedPosition(ticker, Trim(columns.Get(row, "Description")), cash ? PositionKind.Cash : PositionKind.Security,
            quantity, cash ? null : Number(columns.Get(row, CostBasisColumn)), cash ? null : Number(columns.Get(row, "Last price")),
            value.Value, []);
    }

    /// <summary>Fidelity can list one symbol twice in an account (for example cash and margin shares).</summary>
    private static void Add(List<ParsedPosition> positions, ParsedPosition position)
    {
        var existing = positions.FindIndex(p => p.Ticker == position.Ticker);
        if (existing < 0)
            positions.Add(position);
        else
            positions[existing] = position with
            {
                Quantity = positions[existing].Quantity + position.Quantity,
                CostBasis = positions[existing].CostBasis + position.CostBasis,
                Value = positions[existing].Value + position.Value
            };
    }

    private static void ParseFidelityLots(string fileName, List<string[]> rows, int header, ParsedUpload upload)
    {
        var columns = new Columns(rows[header]);
        var ticker = FirstWord(rows[0]).ToUpperInvariant();
        var last4 = Last4(FirstWord(rows[1]));
        var lots = new List<ParsedLot>();

        foreach (var row in rows.Skip(header + 1).TakeWhile(r => TryDate(r[0], out _)))
        {
            if (Number(columns.Get(row, "Quantity")) is not { } quantity)
                throw new HoldingsFileException("A tax lot has no quantity.");

            lots.Add(new ParsedLot(Date(columns.Get(row, "Acquired")), quantity, Number(columns.Get(row, CostBasisColumn)),
                Origin(columns.Get(row, "Share source")), TryDate(columns.Get(row, "Grant date"), out var granted) ? granted : null));
        }

        if (ticker.Length is 0 or > 16 || lots.Count == 0)
            throw new HoldingsFileException("The tax lot file has no symbol or no lots.");

        upload.LotFiles.Add(new ParsedLotFile(fileName, last4, ticker, lots));
    }

    private static void ParseETrade(byte[] content, ParsedUpload upload)
    {
        var rows = TableReaders.Sheet(content, "Sellable");
        if (rows is not { Count: > 1 }
            || !Has(rows[0], SymbolColumn, "Plan Type", "Date Acquired", "Sellable Qty.", "Est. Cost Basis (per share):", "Est. Market Value"))
            throw new HoldingsFileException("This workbook is not an E*TRADE \"By Status, expanded\" stock plan download.");

        var columns = new Columns(rows[0]);
        var lots = new List<(string Ticker, ParsedLot Lot, decimal Value)>();
        decimal? total = null;

        foreach (var row in rows.Skip(1))
        {
            if (row.Length > 0 && row[0] == "Overall Total")
                total = Number(columns.Get(row, "Est. Market Value"));
            else
                lots.Add(StockPlanLot(columns, row));
        }

        // Each cell is rounded to the cent, so the sum may drift by a cent per lot.
        if (lots.Count == 0 || total is null || Math.Abs(lots.Sum(l => l.Value) - total.Value) > 0.01m * lots.Count)
            throw new HoldingsFileException("The lots do not add up to the file's total.");

        var positions = lots.GroupBy(l => l.Ticker).Select(group =>
        {
            var quantity = group.Sum(l => l.Lot.Quantity);
            var value = group.Sum(l => l.Value);
            return new ParsedPosition(group.Key, group.Key, PositionKind.Security, quantity,
                group.All(l => l.Lot.CostBasis is not null) ? group.Sum(l => l.Lot.CostBasis) : null,
                quantity == 0 ? null : Math.Round(value / quantity, 4), value, group.Select(l => l.Lot).ToList());
        }).ToList();

        upload.Accounts.Add(new ParsedAccount(Broker.ETrade, null, null, null, ETradeStockPlan, positions));
    }

    private static (string Ticker, ParsedLot Lot, decimal Value) StockPlanLot(Columns columns, string[] row)
    {
        var ticker = columns.Get(row, SymbolColumn).ToUpperInvariant();
        var quantity = Number(columns.Get(row, "Sellable Qty."));
        var value = Number(columns.Get(row, "Est. Market Value"));
        if (ticker.Length is 0 or > 16 || quantity is null || value is null)
            throw new HoldingsFileException("A row of the Sellable sheet has no symbol, quantity or value.");

        var basis = Number(columns.Get(row, "Est. Cost Basis (per share):"));
        return (ticker, new ParsedLot(Date(columns.Get(row, "Date Acquired")), quantity.Value, basis * quantity,
            Origin(columns.Get(row, "Plan Type")), null), value.Value);
    }

    private static void ParseEmployeePlan(List<string[]> rows, string? symbol, ParsedUpload upload)
    {
        var header = rows.FindIndex(r => Has(r, AllocationColumn, InstrumentTypeColumn, "Strike or acquisition price", "Market price", QuantityColumn, ValueColumn));
        if (header < 0)
            throw new HoldingsFileException("This workbook is not an employee stock plan \"Portfolio details\" download.");

        var ticker = symbol?.Trim().ToUpperInvariant();
        if (ticker is not { Length: > 0 and <= 16 })
            throw new HoldingsFileException("This file does not name its stock. Enter the stock symbol and preview again.");

        var columns = new Columns(rows[header]);
        var lots = new List<(ParsedLot Lot, decimal Value)>();

        foreach (var row in rows.Skip(header + 1).Where(r => r.Any(c => c.Length > 0)))
        {
            if (!columns.Get(row, InstrumentTypeColumn).Equals("shares of stock", StringComparison.OrdinalIgnoreCase))
            {
                upload.Warnings.Add("Skipped a row that is not shares of stock.");
                continue;
            }

            var quantity = Number(columns.Get(row, QuantityColumn));
            var value = Number(columns.Get(row, ValueColumn));
            if (quantity is null || value is null)
                throw new HoldingsFileException("A lot has no quantity or value.");
            if (quantity <= 0) continue;

            var shares = Math.Round(quantity.Value, 6);
            var price = Number(columns.Get(row, "Strike or acquisition price"));
            lots.Add((new ParsedLot(SerialDate(columns.Get(row, AllocationColumn)), shares,
                price is null ? null : Math.Round(price.Value * shares, 4),
                Origin(columns.Get(row, "Instrument")), null), Math.Round(value.Value, 2)));
        }

        if (lots.Count == 0)
            throw new HoldingsFileException("The workbook has no shares.");

        var total = lots.Sum(l => l.Value);
        var held = lots.Sum(l => l.Lot.Quantity);
        var position = new ParsedPosition(ticker, ticker, PositionKind.Security, held,
            lots.TrueForAll(l => l.Lot.CostBasis is not null) ? lots.Sum(l => l.Lot.CostBasis) : null,
            Math.Round(total / held, 4), total, lots.Select(l => l.Lot).ToList());

        upload.Accounts.Add(new ParsedAccount(Broker.EmployeePlan, null, null, ReportDate(rows.Take(header)), EmployeePlan, [position]));
    }

    /// <summary>A date cell holding Excel's day number.</summary>
    private static DateOnly SerialDate(string text) =>
        DateOnly.FromDateTime(DateTime.FromOADate(double.Parse(text, CultureInfo.InvariantCulture)));

    /// <summary>"As of date" is written like "Jan 5, 2026, 9:30:00 AM EST".</summary>
    private static DateOnly? ReportDate(IEnumerable<string[]> rows)
    {
        var text = rows.FirstOrDefault(r => r.Length > 1 && r[0].Trim().Equals("As of date", StringComparison.OrdinalIgnoreCase))?[1];
        return text?.Split(',') is [var day, var year, ..]
            && DateOnly.TryParseExact($"{day.Trim()} {year.Trim()}", "MMM d yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
                ? date
                : null;
    }

    private sealed class Columns(string[] header)
    {
        /// <summary>The first column of this name; some layouts repeat names.</summary>
        public string Get(string[] row, string name)
        {
            var index = Array.FindIndex(header, h => h.Trim().Equals(name, StringComparison.OrdinalIgnoreCase));
            return index >= 0 && index < row.Length ? row[index].Trim() : string.Empty;
        }
    }

    private static bool Has(string[] header, params string[] names) =>
        names.All(n => header.Any(h => h.Trim().Equals(n, StringComparison.OrdinalIgnoreCase)));

    private static string Trim(string description) => description.Length > 200 ? description[..200] : description;

    private static string Last4(string account) => account.Length > 4 ? account[^4..] : account;

    private static string FirstWord(string[] row) => row.Length == 0 ? string.Empty : row[0].Split(' ', 2)[0].Trim();

    private static decimal? Number(string text)
    {
        var cleaned = text.Replace("$", "").Replace(",", "").Replace("%", "").Replace("+", "").Trim();
        if (cleaned is "" or "--" || cleaned.Equals("n/a", StringComparison.OrdinalIgnoreCase)) return null;

        var number = decimal.Parse(cleaned, NumberStyles.Float, CultureInfo.InvariantCulture);
        // Bounds what the database columns hold.
        if (Math.Abs(number) >= 1_000_000_000_000m) throw new OverflowException();
        return number;
    }

    private static bool TryDate(string text, out DateOnly date) =>
        DateOnly.TryParseExact(text.Trim(), ["MM/dd/yyyy", "dd-MMM-yyyy", "MMM-dd-yyyy"], CultureInfo.InvariantCulture, DateTimeStyles.None, out date);

    private static DateOnly Date(string text) => TryDate(text, out var date) ? date : throw new FormatException();

    private static DateOnly? DownloadDate(List<string[]> rows) =>
        rows.Where(r => r.Length > 0)
            .Select(r => DownloadedOn().Match(r[0]))
            .Where(m => m.Success)
            .Select(m => TryDate(m.Groups[1].Value, out var date) ? date : (DateOnly?)null)
            .FirstOrDefault();

    private static LotOrigin Origin(string source)
    {
        if (Contains("dividend") || Contains("reinvest")) return LotOrigin.DividendReinvestment;
        if (Contains("restricted") || Contains("rest. stock") || Contains("vest")) return LotOrigin.Vest;
        if (Contains("espp") || Contains("employee stock purchase")) return LotOrigin.Espp;
        return Contains("bought") || Contains("purchase") ? LotOrigin.Purchase : LotOrigin.Unknown;

        bool Contains(string word) => source.Contains(word, StringComparison.OrdinalIgnoreCase);
    }

    [GeneratedRegex(@"Date downloaded ([A-Za-z]{3}-\d{2}-\d{4})", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex DownloadedOn();
}
