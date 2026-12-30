using System.IO.Compression;
using System.Security;
using System.Text;
using Spydersoft.SwingTrade.Api.Services;
using Spydersoft.SwingTrade.Api.Services.Holdings;
using Spydersoft.SwingTrade.Api.UnitTests.Support;
using Spydersoft.SwingTrade.Contracts.Holdings;
using Spydersoft.SwingTrade.Data.Entities;

namespace Spydersoft.SwingTrade.Api.UnitTests.Services;

/// <summary>All account numbers, symbols and amounts here are made up.</summary>
public class HoldingsServiceTests
{
    private TestHarness _ctx = null!;
    private HoldingsService _holdings = null!;

    [SetUp]
    public void SetUp()
    {
        _ctx = new TestHarness();
        _holdings = new HoldingsService(_ctx.Db, _ctx.Calendar, _ctx.Clock);
    }

    [TearDown]
    public void TearDown() => _ctx.Dispose();

    private const string PositionsHeader =
        "Account number,Account name,Symbol,Description,Quantity,Last price,Last price change,Current value,Today's gain/loss dollar,Today's gain/loss percent,Total gain/loss dollar,Total gain/loss percent,Percent of account,Cost basis total,Average cost basis,Type";

    private static HoldingsFile Positions(string quantity = "15", string date = "Oct-09-2026", params string[] extra) => Csv("positions.csv",
    [
        PositionsHeader,
        "Z00001111,Individual,CASH**,HELD IN MONEY MARKET,,,,$500.00,,,,,5%,,,Cash,",
        $"Z00001111,Individual,AAA,\"ALPHA CORP, COM\",{quantity},$20.00,-$0.10,$300.00,-$1.50,-0.50%,+$150.00,+100.00%,3%,$150.00,$10.00,Cash,",
        .. extra,
        "",
        "\"The data is provided for informational purposes only.\"",
        "",
        $"\"Date downloaded {date} 10:00 a.m ET\""
    ]);

    private static HoldingsFile Lots(string ticker = "AAA", string last4 = "1111", params string[] quantities) => Csv($"{ticker}_lots.csv",
    [
        $"{ticker} (ALPHA CORP COM)",
        $"Z0000{last4} (Individual - TOD)",
        "",
        "\"Acquired\",\"Term\",\"$ Total gain/loss\",\"% Total gain/loss\",\"Current value\",\"Quantity\",\"Average cost basis\",\"Cost basis total\",\"Share source\",\"Grant date\"",
        .. quantities.Select((q, i) => $"\"0{i + 1}/15/2025\",\"Long\",\"+$1.00\",\"+1.00%\",\"$100.00\",\"{q}\",\"$10.00\",\"$50.00\",\"Restricted stock\",\"01/15/2024\""),
        "\"The data is provided for informational purposes only.\""
    ]);

    private static HoldingsFile Csv(string name, string[] lines) =>
        new() { Name = name, Content = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(string.Join("\r\n", lines))).ToArray() };

    private static readonly string[] StockPlanHeader =
        ["Record Type", "Symbol", "Plan Type", "Date Acquired", "Sellable Qty.", "Tax Status", "Est. Market Value", "Est. Cost Basis (per share):", "Tax Status"];

    private static HoldingsFile StockPlan(string total = "90.00", string sheet = "Sellable") => Xlsx(sheet,
    [
        StockPlanHeader,
        ["Grant", "BBB", "Rest. Stock", "01-MAR-2025", "2.5", "Long Term", "$25.00", "$4.00", "Long Term"],
        ["Grant", "BBB", "Rest. Stock", "01-Sep-2026", "6.5", "Short Term", "65", "6", "Short Term"],
        ["Overall Total", "", "", "", "", "", total]
    ]);

    /// <summary>A workbook with one sheet, using shared strings the way Excel does.</summary>
    private static HoldingsFile Xlsx(string sheet, string[][] rows)
    {
        const string ns = "xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\" xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\"";
        var strings = new List<string>();
        var data = new StringBuilder();
        for (var r = 0; r < rows.Length; r++)
        {
            data.Append($"<row r=\"{r + 1}\">");
            for (var c = 0; c < rows[r].Length; c++)
            {
                if (rows[r][c].Length == 0) continue;
                data.Append($"<c r=\"{(char)('A' + c)}{r + 1}\" t=\"s\"><v>{strings.Count}</v></c>");
                strings.Add(rows[r][c]);
            }
            data.Append("</row>");
        }

        using var buffer = new MemoryStream();
        using (var zip = new ZipArchive(buffer, ZipArchiveMode.Create, leaveOpen: true))
        {
            Add("xl/workbook.xml", $"<workbook {ns}><sheets><sheet name=\"{sheet}\" sheetId=\"1\" r:id=\"rId1\"/></sheets></workbook>");
            Add("xl/_rels/workbook.xml.rels", "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"><Relationship Id=\"rId1\" Target=\"worksheets/sheet1.xml\"/></Relationships>");
            Add("xl/sharedStrings.xml", $"<sst {ns}>{string.Concat(strings.Select(s => $"<si><t>{SecurityElement.Escape(s)}</t></si>"))}</sst>");
            Add("xl/worksheets/sheet1.xml", $"<worksheet {ns}><sheetData>{data}</sheetData></worksheet>");

            void Add(string name, string xml)
            {
                using var writer = new StreamWriter(zip.CreateEntry(name).Open());
                writer.Write(xml);
            }
        }

        return new HoldingsFile { Name = "ByStatus.xlsx", Content = buffer.ToArray() };
    }

    private static HoldingsFile Portfolio() => Xlsx("Portfolio details",
    [
        ["As of date", "Oct 9, 2026, 9:30:00 AM EST"],
        [],
        ["Allocation date", "Plan", "Instrument type", "Instrument", "Contribution type", "Strike or acquisition price", "Market price", "Outstanding quantity", "Estimated current outstanding value"],
        ["45717", "US Plan", "shares of stock", "Employee Stock Purchase Plan Purchase", "Purchase", "8", "10", "4", "40"],
        ["46266", "US Plan", "shares of stock", "Employee Stock Purchase Plan Dividend", "Purchase", "9", "10", "0.5", "5"],
        ["46266", "US Plan", "shares of stock", "Employee Stock Purchase Plan Purchase", "Purchase", "9", "10", "0", "0"]
    ]);

    private static HoldingsImportRequest Upload(params HoldingsFile[] files) => new() { Files = [.. files] };

    private async Task<HoldingsDto> ImportAsync(params HoldingsFile[] files)
    {
        var result = await _holdings.ImportAsync(Upload(files));
        Assert.That(result.IsOk, Is.True, string.Join("; ", result.Errors.SelectMany(e => e.Value)));
        return result.Value!;
    }

    [Test]
    public async Task FidelityPositions_WithLots_AreImported()
    {
        var holdings = await ImportAsync(Lots("AAA", "1111", "10", "5"), Positions());

        var account = holdings.Accounts.Single();
        var alpha = account.Positions.Single(p => p.Ticker == "AAA");
        var cash = account.Positions.Single(p => p.Ticker == "CASH");
        Assert.Multiple(() =>
        {
            Assert.That((account.Broker, account.Name, account.Last4, account.AsOf), Is.EqualTo((Broker.Fidelity, "Individual", "1111", new DateOnly(2026, 10, 9))));
            Assert.That(alpha.Description, Is.EqualTo("ALPHA CORP, COM"));
            Assert.That((alpha.Quantity, alpha.Price, alpha.Value, alpha.CostBasis, alpha.Gain), Is.EqualTo((15m, 20m, 300m, 150m, 150m)));
            Assert.That(alpha.Lots.Select(l => (l.Quantity, l.Value, l.Origin, l.Term)),
                Is.EqualTo(new[] { (10m, (decimal?)200m, LotOrigin.Vest, HoldingTerm.Long), (5m, 100m, LotOrigin.Vest, HoldingTerm.Long) }));
            Assert.That(alpha.Lots[0].GrantDate, Is.EqualTo(new DateOnly(2024, 1, 15)));
            Assert.That((cash.Kind, cash.Value, cash.Quantity), Is.EqualTo((PositionKind.Cash, 500m, (decimal?)null)));
            Assert.That(holdings.Totals, Is.EqualTo(new HoldingsTotals(800m, 150m, 150m, 0)));
        });
    }

    [Test]
    public async Task EmployeePlanPortfolio_UsesTheGivenSymbol()
    {
        var request = Upload(Portfolio());
        request.Symbol = " ccc ";

        var result = await _holdings.ImportAsync(request);

        var account = result.Value!.Accounts.Single();
        var position = account.Positions.Single();
        Assert.Multiple(() =>
        {
            Assert.That((account.Broker, account.Type, account.Name, account.AsOf),
                Is.EqualTo((Broker.EmployeePlan, HoldingAccountType.StockPlan, "Employee stock plan", new DateOnly(2026, 10, 9))));
            Assert.That((position.Ticker, position.Quantity, position.Value, position.CostBasis, position.Price), Is.EqualTo(("CCC", 4.5m, 45m, 36.5m, 10m)));
            Assert.That(position.Lots.Select(l => (l.Acquired, l.Origin)), Is.EqualTo(new[]
            {
                (new DateOnly(2025, 3, 1), LotOrigin.Espp),
                (new DateOnly(2026, 9, 1), LotOrigin.DividendReinvestment)
            }));
        });
    }

    [Test]
    public async Task EmployeePlanPortfolio_WithoutASymbol_IsRejected()
    {
        var result = await _holdings.PreviewAsync(Upload(Portfolio()));

        Assert.That(result.Errors.Values.SelectMany(e => e).Single(), Does.Contain("Enter the stock symbol"));
    }

    [Test]
    public async Task ETradeStockPlan_BuildsPositionsFromLots()
    {
        var holdings = await ImportAsync(StockPlan());

        var account = holdings.Accounts.Single();
        var beta = account.Positions.Single();
        Assert.Multiple(() =>
        {
            Assert.That((account.Broker, account.Type, account.Last4), Is.EqualTo((Broker.ETrade, HoldingAccountType.StockPlan, (string?)null)));
            Assert.That(account.AsOf, Is.EqualTo(_ctx.Calendar.TodayNewYork));
            Assert.That((beta.Quantity, beta.Value, beta.CostBasis, beta.Price), Is.EqualTo((9m, 90m, 49m, 10m)));
            Assert.That(beta.Lots.Select(l => (l.Acquired, l.CostBasis, l.Term)), Is.EqualTo(new[]
            {
                (new DateOnly(2025, 3, 1), (decimal?)10m, HoldingTerm.Long),
                (new DateOnly(2026, 9, 1), 39m, HoldingTerm.Short)
            }));
        });
    }

    private static readonly string[] AddedTickers = ["CCC"];
    private static readonly string[] ChangedTickers = ["AAA"];

    [Test]
    public async Task Preview_SavesNothing_AndReportsWhatChanged()
    {
        await ImportAsync(Positions());

        var preview = await _holdings.PreviewAsync(Upload(Positions("16", "Oct-12-2026",
            "Z00001111,Individual,CCC,GAMMA,1,$5.00,,$5.00,,,,,,--,,Cash,")));

        var account = preview.Value!.Accounts.Single();
        Assert.Multiple(() =>
        {
            Assert.That(account.AccountId, Is.Not.Null);
            Assert.That(account.Added, Is.EqualTo(AddedTickers));
            Assert.That(account.Changed, Is.EqualTo(ChangedTickers));
            Assert.That(account.Removed, Is.Empty);
            Assert.That(account.Totals.PositionsWithoutCostBasis, Is.EqualTo(1));
            Assert.That(_ctx.Db.HoldingsImports.Count(), Is.EqualTo(1));
        });
    }

    [Test]
    public async Task ANewerPositionsFile_KeepsLots_OnlyWhileTheQuantityIsUnchanged()
    {
        await ImportAsync(Positions(), Lots("AAA", "1111", "15"));

        var same = await ImportAsync(Positions(date: "Oct-12-2026"));
        Assert.That(same.Accounts.Single().Positions.Single(p => p.Ticker == "AAA").Lots, Has.Count.EqualTo(1));

        var changed = await ImportAsync(Positions("20", "Oct-13-2026"));
        Assert.That(changed.Accounts.Single().Positions.Single(p => p.Ticker == "AAA").Lots, Is.Empty);
    }

    [Test]
    public async Task LotFiles_ThatDoNotFit_AreWarnedAboutAndLeftOut()
    {
        var preview = await _holdings.PreviewAsync(Upload(Positions(), Lots("AAA", "1111", "3"), Lots("ZZZ", "1111", "1")));

        Assert.Multiple(() =>
        {
            Assert.That(preview.Value!.Warnings, Has.Count.EqualTo(2));
            Assert.That(preview.Value!.Accounts.Single().Positions.SelectMany(p => p.Lots), Is.Empty);
        });
    }

    [Test]
    public async Task SeveralStockPlanAccounts_RequireAChoice()
    {
        await ImportAsync(StockPlan());
        var second = await _holdings.ImportAsync(new HoldingsImportRequest { Files = [StockPlan()], NewAccountName = "Second plan" });
        Assert.That(second.Value!.Accounts, Has.Count.EqualTo(2));

        var unchosen = await _holdings.PreviewAsync(Upload(StockPlan()));
        Assert.That(unchosen.Errors, Does.ContainKey(nameof(HoldingsImportRequest.AccountId)));

        var chosen = await _holdings.PreviewAsync(new HoldingsImportRequest
        {
            Files = [StockPlan()], AccountId = second.Value.Accounts.Single(a => a.Name == "Second plan").Id, AsOf = new DateOnly(2026, 10, 1)
        });
        Assert.That(chosen.Value!.Accounts.Single().Name, Is.EqualTo("Second plan"));
    }

    private static IEnumerable<HoldingsFile> Unreadable()
    {
        yield return Csv("other.csv", ["Date,Amount", "2026-01-01,5"]);
        yield return Csv("empty.csv", []);
        yield return Lots("AAA", "1111", "1");
        yield return Lots("AAA", "1111", "abc");
        yield return Positions("1e40");
        yield return StockPlan(total: "91.00");
        yield return StockPlan(sheet: "Unvested");
        yield return new HoldingsFile { Name = "broken.xlsx", Content = "PK\u0003\u0004 not a zip"u8.ToArray() };
        yield return new HoldingsFile { Name = "large.csv", Content = new byte[2 * 1024 * 1024] };
    }

    [TestCaseSource(nameof(Unreadable))]
    public async Task UnreadableFiles_AreRejected_AndSaveNothing(HoldingsFile file)
    {
        var result = await _holdings.ImportAsync(Upload(file));

        Assert.Multiple(() =>
        {
            Assert.That(result.Kind, Is.EqualTo(ResultKind.Invalid));
            Assert.That(_ctx.Db.HoldingAccounts.Count(), Is.Zero);
        });
    }

    [Test]
    public async Task DeletingAnImport_RestoresThePreviousOne_ThenRemovesTheAccount()
    {
        var first = (await ImportAsync(Positions())).Accounts.Single().ImportId;
        _ctx.Clock.UtcNow = _ctx.Clock.UtcNow.AddMinutes(1);
        var second = (await ImportAsync(Positions("20"))).Accounts.Single().ImportId;

        var restored = await _holdings.DeleteImportAsync(second);
        Assert.That(restored.Value!.Accounts.Single().ImportId, Is.EqualTo(first));

        var emptied = await _holdings.DeleteImportAsync(first);
        Assert.Multiple(() =>
        {
            Assert.That(emptied.Value!.Accounts, Is.Empty);
            Assert.That(_ctx.Db.HoldingAccounts.Count(), Is.Zero);
        });
        Assert.That((await _holdings.DeleteImportAsync(first)).Kind, Is.EqualTo(ResultKind.NotFound));
    }

    [TestCase(9, true, 450, 30)]
    [TestCase(8, false, 300, 20)]
    public async Task Positions_UseTheLatestClose_UnlessItIsOlderThanTheFile(int day, bool atClose, int value, int price)
    {
        await ImportAsync(Positions(), Lots("AAA", "1111", "10", "5"));
        _ctx.Db.PriceBars.Add(new PriceBar { Ticker = "AAA", Date = new DateOnly(2026, 10, day), Close = 30m });
        _ctx.Db.PriceBars.Add(new PriceBar { Ticker = "AAA", Date = new DateOnly(2026, 10, 1), Close = 1m });
        await _ctx.Db.SaveChangesAsync();

        var alpha = (await _holdings.GetAsync()).Accounts.Single().Positions.Single(p => p.Ticker == "AAA");

        Assert.Multiple(() =>
        {
            Assert.That((alpha.AtClose, alpha.Value, alpha.Price), Is.EqualTo((atClose, (decimal)value, (decimal?)price)));
            Assert.That(alpha.PriceDate, Is.EqualTo(new DateOnly(2026, 10, 9)));
            Assert.That(alpha.DayChangePercent, Is.EqualTo(atClose ? 2900m : (decimal?)null));
            Assert.That(alpha.Gain, Is.EqualTo(value - 150m));
            Assert.That(alpha.Lots.Sum(l => l.Value), Is.EqualTo((decimal)value));
        });
    }

    [Test]
    public async Task QuotedCells_AndAMissingFinalLineBreak_AreRead()
    {
        var file = Positions(extra: "Z00001111,Individual,DDD,\"THE \"\"D\"\" CO\",1,$5.00,,$5.00,,,,,,$4.00,$4.00,Cash,");
        file.Content = file.Content[..file.Content.AsSpan().IndexOf("\r\n\r\n"u8)];

        var preview = await _holdings.PreviewAsync(Upload(file));

        var positions = preview.Value!.Accounts.Single().Positions;
        Assert.That(positions.Single(p => p.Ticker == "DDD").Description, Is.EqualTo("THE \"D\" CO"));
    }

    [Test]
    public async Task AccountsCanBeRenamed()
    {
        var id = (await ImportAsync(StockPlan())).Accounts.Single().Id;

        var renamed = await _holdings.UpdateAccountAsync(id, new UpdateHoldingAccountRequest { Name = " Plan ", Type = HoldingAccountType.Other });
        var blank = await _holdings.UpdateAccountAsync(id, new UpdateHoldingAccountRequest { Name = " " });
        var missing = await _holdings.UpdateAccountAsync(id + 1, new UpdateHoldingAccountRequest { Name = "x" });

        Assert.Multiple(() =>
        {
            Assert.That(renamed.Value!.Accounts.Single().Name, Is.EqualTo("Plan"));
            Assert.That(blank.Kind, Is.EqualTo(ResultKind.Invalid));
            Assert.That(missing.Kind, Is.EqualTo(ResultKind.NotFound));
        });
    }
}
