using Microsoft.EntityFrameworkCore;
using Spydersoft.SwingTrade.Contracts.Dashboard;
using Spydersoft.SwingTrade.Contracts.Strategies;
using Spydersoft.SwingTrade.Data;
using Spydersoft.SwingTrade.Data.Entities;
using Spydersoft.SwingTrade.Rules;

namespace Spydersoft.SwingTrade.Api.Services;

public class DashboardService(SwingTradeDbContext db, SettingsService settings, StrategyService strategies)
{
    /// <summary>The default strategy's dashboard.</summary>
    public async Task<DashboardDto> GetAsync(CancellationToken ct = default) =>
        await GetAsync(await strategies.FindAsync(null, ct), ct);

    public async Task<ServiceResult<DashboardDto>> GetForAsync(string? strategyKey, CancellationToken ct = default)
    {
        var strategy = await strategies.FindAsync(strategyKey, ct);
        return strategy is null && !string.IsNullOrWhiteSpace(strategyKey)
            ? ServiceResult<DashboardDto>.NotFound()
            : ServiceResult<DashboardDto>.Ok(await GetAsync(strategy, ct));
    }

    /// <summary>A strategy's dashboard over its own trades only.</summary>
    public async Task<DashboardDto> GetAsync(Strategy? strategy, CancellationToken ct)
    {
        var s = await settings.GetRulesAsync(ct, strategy);
        var id = strategy?.Id;
        var trades = await db.Trades.AsNoTracking().Where(t => t.StrategyId == id).ToListAsync(ct);
        var benchmark = await LoadBenchmarkAsync(trades, ct);

        var metrics = DashboardCalculator.Compute(trades.Select(TradeMapping.ToDashboardTrade).ToList(), s, benchmark);
        return ToDto(metrics);
    }

    /// <summary>One row per strategy. Nothing is added up across them.</summary>
    public async Task<List<StrategyComparisonDto>> CompareAsync(CancellationToken ct = default)
    {
        var all = await db.Strategies.AsNoTracking().OrderBy(s => s.Key).ToListAsync(ct);
        var trades = await db.Trades.AsNoTracking().ToListAsync(ct);
        var rows = new List<StrategyComparisonDto>();
        foreach (var strategy in all)
        {
            var own = trades.Where(t => t.StrategyId == strategy.Id).Select(TradeMapping.ToDashboardTrade).ToList();
            var m = DashboardCalculator.Compute(own, await settings.GetRulesAsync(ct, strategy), null);
            rows.Add(new StrategyComparisonDto(strategy.Key, strategy.Name, strategy.Active, m.ClosedCount, m.OpenCount,
                m.WinRate, m.AvgR, m.ProfitFactor, m.RealizedPnl, m.PlanAdherence));
        }

        return rows;
    }

    /// <summary>Benchmark close on (or just before) the first open date, and the latest benchmark close.</summary>
    private async Task<BenchmarkPrices?> LoadBenchmarkAsync(List<Trade> trades, CancellationToken ct)
    {
        DateOnly? firstOpen = trades
            .Where(t => t.Status is TradeStatus.Open or TradeStatus.Closed && t.OpenDate is not null)
            .Select(t => t.OpenDate!.Value)
            .Order()
            .Select(d => (DateOnly?)d)
            .FirstOrDefault();
        if (firstOpen is null)
            return null;

        var ticker = await db.Instruments.Where(i => i.IsBenchmark).Select(i => i.Ticker).FirstOrDefaultAsync(ct);
        if (ticker is null)
            return null;

        var bars = db.PriceBars.AsNoTracking().Where(b => b.Ticker == ticker);
        var atFirst = await bars.Where(b => b.Date <= firstOpen.Value).OrderByDescending(b => b.Date).FirstOrDefaultAsync(ct);
        var latest = await bars.OrderByDescending(b => b.Date).FirstOrDefaultAsync(ct);
        return atFirst is null || latest is null ? null : new BenchmarkPrices(atFirst.Close, latest.Close);
    }

    private static DashboardDto ToDto(DashboardMetrics m) => new(
        m.RealizedPnl, m.AccountValue, m.ReturnPct, m.TaxSetAside, m.AfterTaxPnl, m.OpenCount, m.OpenCountOverLimit,
        m.CapitalAtWork, m.CapitalAtWorkPct, m.RiskAtStops, m.RiskAtStopsPct, m.ReservedByPlanned, m.AvailableCash,
        m.ClosedCount, m.WinRate, m.AvgWin, m.AvgLoss, m.ProfitFactor, m.AvgR, m.PlanAdherence, m.AvgDaysHeld,
        m.BySetup.ToDictionary(e => e.Key.ToString(), e => new SetupStatsDto(e.Value.Trades, e.Value.WinRate, e.Value.NetPnl)),
        m.SpyReturnPct, m.YouMinusSpy,
        m.EquityCurve.Select(p => new EquityPointDto(p.Date, p.AccountValue)).ToList());
}
