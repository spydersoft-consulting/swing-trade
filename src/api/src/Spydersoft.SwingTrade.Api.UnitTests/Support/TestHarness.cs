using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Spydersoft.SwingTrade.Api.Refresh;
using Spydersoft.SwingTrade.Api.Services;
using Spydersoft.SwingTrade.Data;
using Spydersoft.SwingTrade.Data.Entities;
using Spydersoft.SwingTrade.Rules;

namespace Spydersoft.SwingTrade.Api.UnitTests.Support;

/// <summary>An in-memory database with the real services wired to it.</summary>
internal sealed class TestHarness : IDisposable
{
    public TestHarness()
    {
        var options = new DbContextOptionsBuilder<SwingTradeDbContext>()
            .UseInMemoryDatabase($"swingtrade-tests-{Guid.NewGuid()}")
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options;

        Db = new SwingTradeDbContext(options);
        Clock = new FakeTimeProvider();
        Settings = new SettingsService(Db);
        Instruments = new InstrumentService(Db);
        Strategies = new StrategyService(Db);
        Trades = new TradeService(Db, Settings, Strategies, Clock);
        Notes = new NoteService(Db, Strategies);
        Dashboard = new DashboardService(Db, Settings, Strategies);
        Calendar = new MarketCalendar(Clock);
        Watchlist = new WatchlistService(Db, Settings, Trades, Calendar);
        Bars = new BarService(Db, Clock);
        Sizer = new SizerService(Db, Settings, Dashboard, Strategies, Bars);
        Export = new ExportService(Trades, Clock);
    }

    public SwingTradeDbContext Db { get; }
    public FakeTimeProvider Clock { get; }
    public SettingsService Settings { get; }
    public InstrumentService Instruments { get; }
    public StrategyService Strategies { get; }
    public TradeService Trades { get; }
    public NoteService Notes { get; }
    public DashboardService Dashboard { get; }
    public MarketCalendar Calendar { get; }
    public WatchlistService Watchlist { get; }
    public BarService Bars { get; }
    public SizerService Sizer { get; }
    public ExportService Export { get; }

    public static async Task<TestHarness> SeededAsync()
    {
        var ctx = new TestHarness();
        await DatabaseSeeder.SeedAsync(ctx.Db, ctx.Clock);
        return ctx;
    }

    /// <summary>Adds a closed trade directly (the API cannot create one in a single call).</summary>
    public async Task<Trade> AddClosedAsync(string ticker, decimal entry, decimal exit, DateOnly open, DateOnly close, int shares = 10, decimal stop = 0m, int? strategyId = null)
    {
        var trade = new Trade
        {
            StrategyId = strategyId ?? (await DefaultStrategyAsync()).Id,
            Ticker = ticker,
            Status = TradeStatus.Closed,
            Setup = TradeSetup.Pullback,
            OpenDate = open,
            Shares = shares,
            EntryPrice = entry,
            StopPrice = stop == 0m ? entry - 1m : stop,
            TargetPrice = entry + 5m,
            ExitPrice = exit,
            ExitDate = close,
            CreatedAt = Clock.UtcNow,
            UpdatedAt = Clock.UtcNow
        };
        Db.Trades.Add(trade);
        await Db.SaveChangesAsync();
        return trade;
    }

    public Task<Strategy> DefaultStrategyAsync() => Db.Strategies.SingleAsync(s => s.IsDefault);

    public async Task ChangeDefaultStrategyAsync(Action<Strategy> change)
    {
        change(await DefaultStrategyAsync());
        await Db.SaveChangesAsync();
    }

    public void Dispose() => Db.Dispose();
}
