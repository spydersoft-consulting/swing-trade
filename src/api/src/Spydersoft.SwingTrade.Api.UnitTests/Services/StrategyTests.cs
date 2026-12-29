using Microsoft.EntityFrameworkCore;
using Spydersoft.SwingTrade.Api.Services;
using Spydersoft.SwingTrade.Api.UnitTests.Support;
using Spydersoft.SwingTrade.Contracts.Notes;
using Spydersoft.SwingTrade.Contracts.Sizer;
using Spydersoft.SwingTrade.Contracts.Strategies;
using Spydersoft.SwingTrade.Contracts.Trades;
using Spydersoft.SwingTrade.Data.Entities;
using Spydersoft.SwingTrade.Rules;

namespace Spydersoft.SwingTrade.Api.UnitTests.Services;

[TestFixture]
public class StrategyTests
{
    private TestHarness _ctx = null!;

    [SetUp]
    public async Task SetUp() => _ctx = await TestHarness.SeededAsync();

    [TearDown]
    public void TearDown() => _ctx.Dispose();

    private static CreateStrategyRequest Request(string key, Action<CreateStrategyRequest>? change = null)
    {
        var request = new CreateStrategyRequest
        {
            Key = key,
            Name = $"Strategy {key}",
            Active = true,
            EnforceCash = false,
            MaxOpenPositions = null,
            StartingCapital = 10_000m,
            StopLookback = 5,
            TargetLookback = 20
        };
        change?.Invoke(request);
        return request;
    }

    private async Task AddStrategyAsync(string key, Action<CreateStrategyRequest>? change = null) =>
        Assert.That((await _ctx.Strategies.CreateAsync(Request(key, change))).IsOk, Is.True);

    private static CreateTradeRequest Open(string? strategy, string ticker = "XLK", decimal stop = 9m, int shares = 10) => new()
    {
        Strategy = strategy,
        Ticker = ticker,
        Status = TradeStatus.Open,
        OpenDate = new DateOnly(2026, 10, 9),
        Shares = shares,
        EntryPrice = 10m,
        StopPrice = stop,
        TargetPrice = 13m
    };

    /// <summary>Completed closes ending before the fake clock's today, oldest first.</summary>
    private async Task AddBarsAsync(string ticker, params decimal[] closes)
    {
        for (var i = 0; i < closes.Length; i++)
        {
            _ctx.Db.PriceBars.Add(new PriceBar
            {
                Ticker = ticker,
                Date = new DateOnly(2026, 9, 1).AddDays(i),
                Open = closes[i],
                High = closes[i],
                Low = closes[i],
                Close = closes[i]
            });
        }

        await _ctx.Db.SaveChangesAsync();
    }

    [Test]
    public async Task Seed_HasOneDefaultStrategy_WithTodaysLimits()
    {
        var only = (await _ctx.Strategies.ListAsync()).Single();

        Assert.That(only, Is.EqualTo(new StrategyDto(
            "A", "Current rules", only.Description, true, true, 3, true, 2000m, 20, 20, null)));
    }

    [Test]
    public async Task Create_ValidatesAndRejectsDuplicates()
    {
        var bad = await _ctx.Strategies.CreateAsync(new CreateStrategyRequest
        {
            Key = "no spaces", StartingCapital = 0m, MaxOpenPositions = 0, StopLookback = 4, TargetLookback = 20, TargetRMultiple = 2m
        });
        var duplicate = await _ctx.Strategies.CreateAsync(Request("a"));

        Assert.That(bad.Errors.Keys, Is.EquivalentTo(new[] { "Key", "Name", "StartingCapital", "MaxOpenPositions", "StopLookback", "TargetLookback" }));
        Assert.That(duplicate.Kind, Is.EqualTo(ResultKind.Conflict));
    }

    [Test]
    public async Task Update_MovesTheDefault_AndTheDefaultCannotBeDroppedOrDeactivated()
    {
        await AddStrategyAsync("B");

        var dropped = await _ctx.Strategies.UpdateAsync("A", Request("A"));
        var inactive = await _ctx.Strategies.UpdateAsync("A", Request("A", r => { r.IsDefault = true; r.Active = false; }));
        var moved = await _ctx.Strategies.UpdateAsync("b", Request("B", r => r.IsDefault = true));

        Assert.That(dropped.Errors.Keys, Does.Contain("IsDefault"));
        Assert.That(inactive.Errors.Keys, Does.Contain("Active"));
        Assert.That(moved.IsOk, Is.True);
        Assert.That((await _ctx.Strategies.ListAsync()).Single(s => s.IsDefault).Key, Is.EqualTo("B"));
    }

    [Test]
    public async Task OneLiveTradePerTickerPerStrategy()
    {
        await AddStrategyAsync("B");
        await AddStrategyAsync("C");

        var a = await _ctx.Trades.CreateAsync(Open(null));
        var b = await _ctx.Trades.CreateAsync(Open("B", stop: 9.5m, shares: 20));
        var c = await _ctx.Trades.CreateAsync(Open("c", stop: 8m, shares: 5));
        var again = await _ctx.Trades.CreateAsync(Open("B"));

        Assert.That(new[] { a.Value!.Strategy, b.Value!.Strategy, c.Value!.Strategy }, Is.EqualTo(new[] { "A", "B", "C" }));
        Assert.That(again.Errors.Keys, Does.Contain("Ticker"));
        Assert.That((await _ctx.Trades.ListAsync(new TradeListQuery { Strategy = "b" })).Single().Shares, Is.EqualTo(20));
        Assert.That(await _ctx.Trades.ListAsync(new TradeListQuery { Ticker = "XLK" }), Has.Count.EqualTo(3));
        Assert.That(await _ctx.Trades.ListAsync(new TradeListQuery { Strategy = "nope" }), Is.Empty);
    }

    [Test]
    public async Task ClosingUnderOneStrategy_ChangesNoOtherResults()
    {
        await AddStrategyAsync("B");
        var before = await _ctx.Dashboard.GetAsync();
        var trade = (await _ctx.Trades.CreateAsync(Open("B"))).Value!;

        await _ctx.Trades.CloseAsync(trade.Id, new CloseTradeRequest { ExitPrice = 8m, ExitDate = new DateOnly(2026, 10, 12) });

        var after = await _ctx.Dashboard.GetAsync();
        var b = (await _ctx.Dashboard.GetForAsync("B")).Value!;
        Assert.That((after.RealizedPnl, after.AccountValue, after.AvailableCash, after.ClosedCount),
            Is.EqualTo((before.RealizedPnl, before.AccountValue, before.AvailableCash, before.ClosedCount)));
        Assert.That((b.RealizedPnl, b.AccountValue, b.ClosedCount), Is.EqualTo((-20m, 9980m, 1)));

        var rows = await _ctx.Dashboard.CompareAsync();
        Assert.That(rows.Select(r => (r.Key, r.ClosedTrades, r.NetPnl)), Is.EqualTo(new[] { ("A", 1, before.RealizedPnl), ("B", 1, -20m) }));
    }

    [Test]
    public async Task Dashboard_UnknownStrategyIsNotFound() =>
        Assert.That((await _ctx.Dashboard.GetForAsync("Z")).Kind, Is.EqualTo(ResultKind.NotFound));

    [Test]
    public async Task WashSale_IsPerStrategy()
    {
        await AddStrategyAsync("B");
        await _ctx.AddClosedAsync("XLK", entry: 100m, exit: 95m, open: new DateOnly(2026, 10, 1), close: new DateOnly(2026, 10, 5));

        var a = (await _ctx.Trades.CreateAsync(Open("A"))).Value!;
        var b = (await _ctx.Trades.CreateAsync(Open("B"))).Value!;

        Assert.That(a.WashSaleFlag, Is.True);
        Assert.That(b.WashSaleFlag, Is.False);
    }

    [Test]
    public async Task Sizer_DerivesStopAndTargetFromTheStrategy()
    {
        await AddStrategyAsync("B");
        await AddStrategyAsync("R", r => { r.StopLookback = 20; r.TargetLookback = null; r.TargetRMultiple = 2m; });
        await AddBarsAsync("XLK", 90m, 110m, 100m, 101m, 99m, 100m, 98m, 100m);

        var a = (await _ctx.Sizer.SizeAsync(new SizerRequest { Ticker = "XLK", Entry = 100m })).Value!;
        var b = (await _ctx.Sizer.SizeAsync(new SizerRequest { Ticker = "XLK", Entry = 100m, Strategy = "B" })).Value!;
        var r2 = (await _ctx.Sizer.SizeAsync(new SizerRequest { Ticker = "XLK", Entry = 100.015m, Strategy = "R" })).Value!;

        Assert.That((a.Stop, a.Target, a.Strategy), Is.EqualTo((90m, 110m, "A")));
        Assert.That((b.Stop, b.Target), Is.EqualTo((98m, 110m)));
        // 100.015 + 2 x 10.015 = 120.045, rounded up so the 2:1 check still passes.
        Assert.That((r2.Stop, r2.Target, r2.Verdict), Is.EqualTo((90m, 120.05m, PositionSizer.VerdictOk)));
    }

    [Test]
    public async Task Sizer_SkipsWhenTheDerivedStopIsNotBelowTheEntry()
    {
        await AddBarsAsync("XLK", 90m, 110m);

        var result = (await _ctx.Sizer.SizeAsync(new SizerRequest { Ticker = "XLK", Entry = 90m })).Value!;

        Assert.That(result.Verdict, Is.EqualTo(PositionSizer.VerdictStopAboveEntry));
    }

    [Test]
    public async Task Sizer_WithoutCashEnforcementOrLimit_IgnoresBoth()
    {
        // 190 of the 200 starting capital is already committed.
        await AddStrategyAsync("B", r => r.StartingCapital = 200m);
        await _ctx.Trades.CreateAsync(Open("B", shares: 19));

        var free = (await _ctx.Sizer.SizeAsync(new SizerRequest { Entry = 10m, Stop = 9.9m, Target = 11m, Strategy = "B" })).Value!;
        await _ctx.Strategies.UpdateAsync("B", Request("B", r => { r.StartingCapital = 200m; r.EnforceCash = true; r.MaxOpenPositions = 1; }));
        var limited = (await _ctx.Sizer.SizeAsync(new SizerRequest { Entry = 10m, Stop = 9.9m, Target = 11m, Strategy = "B" })).Value!;

        Assert.That((free.SharesByCash, free.Shares, free.Warning), Is.EqualTo(((int?)null, 10, (string?)null)));
        Assert.That((limited.SharesByCash, limited.Shares), Is.EqualTo(((int?)1, 1)));
        Assert.That(limited.Warning, Is.Not.Null);
    }

    [Test]
    public async Task InactiveStrategy_TakesNoNewTradesButKeepsItsHistory()
    {
        await AddStrategyAsync("B");
        await _ctx.Trades.CreateAsync(Open("B"));
        await _ctx.Strategies.UpdateAsync("B", Request("B", r => r.Active = false));

        var create = await _ctx.Trades.CreateAsync(Open("B", "SPY"));
        var size = await _ctx.Sizer.SizeAsync(new SizerRequest { Entry = 10m, Stop = 9m, Target = 13m, Strategy = "B" });

        Assert.That(create.Errors.Keys, Does.Contain("Strategy"));
        Assert.That(size.Errors.Keys, Does.Contain("Strategy"));
        Assert.That(await _ctx.Trades.ListAsync(new TradeListQuery { Strategy = "B" }), Has.Count.EqualTo(1));
    }

    [Test]
    public async Task Notes_DefaultWhenOmitted_AndFilterByStrategy()
    {
        await AddStrategyAsync("B");
        var date = new DateOnly(2026, 10, 9);

        var omitted = (await _ctx.Notes.CreateAsync(new CreateNoteRequest { Date = date, Text = "one" })).Value!;
        await _ctx.Notes.CreateAsync(new CreateNoteRequest { Date = date, Text = "two", Strategy = "B", Kind = NoteKind.Pass });
        var unknown = await _ctx.Notes.CreateAsync(new CreateNoteRequest { Date = date, Text = "no", Strategy = "Z" });

        Assert.That(omitted.Strategy, Is.EqualTo("A"));
        Assert.That(unknown.Errors.Keys, Does.Contain("Strategy"));
        Assert.That((await _ctx.Notes.ListAsync(new NoteListQuery { Strategy = "b" })).Select(n => n.Text), Is.EqualTo(new[] { "two" }));
        Assert.That(await _ctx.Notes.ListAsync(new NoteListQuery()), Has.Count.EqualTo(2));
    }

    [Test]
    public async Task Update_CanMoveATradeToAnotherStrategy_ButNotOntoALiveOne()
    {
        await AddStrategyAsync("B");
        var a = (await _ctx.Trades.CreateAsync(Open("A"))).Value!;
        await _ctx.Trades.CreateAsync(Open("B"));
        UpdateTradeRequest Edit(string? strategy) => new()
        {
            Strategy = strategy, Ticker = "XLK", OpenDate = a.OpenDate, Shares = a.Shares, EntryPrice = a.EntryPrice,
            StopPrice = a.StopPrice, TargetPrice = a.TargetPrice
        };

        var clash = await _ctx.Trades.UpdateAsync(a.Id, Edit("B"));
        var kept = await _ctx.Trades.UpdateAsync(a.Id, Edit(null));

        Assert.That(clash.Errors.Keys, Does.Contain("Ticker"));
        Assert.That(kept.Value!.Strategy, Is.EqualTo("A"));
        Assert.That(await _ctx.Db.Trades.CountAsync(t => t.Ticker == "XLK"), Is.EqualTo(2));
    }
}
