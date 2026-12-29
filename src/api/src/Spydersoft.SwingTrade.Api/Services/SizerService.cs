using Microsoft.EntityFrameworkCore;
using Spydersoft.SwingTrade.Contracts.Bars;
using Spydersoft.SwingTrade.Contracts.Sizer;
using Spydersoft.SwingTrade.Data;
using Spydersoft.SwingTrade.Data.Entities;
using Spydersoft.SwingTrade.Rules;

namespace Spydersoft.SwingTrade.Api.Services;

/// <summary>Pure calculation over the Rules library; saves nothing.</summary>
public class SizerService(
    SwingTradeDbContext db, SettingsService settings, DashboardService dashboard, StrategyService strategies, BarService bars)
{
    public async Task<ServiceResult<SizerResultDto>> SizeAsync(SizerRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var errors = new ValidationErrors();
        if (request.Entry <= 0m) errors.Add(nameof(request.Entry), "Entry must be greater than zero.");
        if (request.Stop <= 0m) errors.Add(nameof(request.Stop), "Stop must be greater than zero.");
        if (request.Target <= 0m) errors.Add(nameof(request.Target), "Target must be greater than zero.");

        if (string.IsNullOrWhiteSpace(request.Ticker))
        {
            if (request.Stop is null) errors.Add(nameof(request.Stop), "Stop is required without a ticker.");
            if (request.Target is null) errors.Add(nameof(request.Target), "Target is required without a ticker.");
        }

        string? ticker = null;
        if (!string.IsNullOrWhiteSpace(request.Ticker))
        {
            ticker = InstrumentService.Normalize(request.Ticker);
            if (!await db.Instruments.AnyAsync(i => i.Ticker == ticker, ct))
                errors.Add(nameof(request.Ticker), $"Unknown ticker {ticker}.");
        }

        var strategy = await strategies.FindAsync(request.Strategy, ct);
        if (strategy is null)
            errors.Add(nameof(request.Strategy), "Unknown strategy.");
        else if (!strategy.Active)
            errors.Add(nameof(request.Strategy), $"Strategy {strategy.Key} is not active.");

        if (errors.Any)
            return errors.ToResult<SizerResultDto>();

        var levels = await LevelsAsync(request, ticker, strategy!, errors, ct);
        if (levels is not { } level)
            return errors.ToResult<SizerResultDto>();

        var s = await settings.GetRulesAsync(ct, strategy);
        var d = await dashboard.GetAsync(strategy, ct);
        var r = PositionSizer.Size(
            new SizerInput(request.Entry, level.Stop, level.Target, s.EnforceCash ? d.AvailableCash : null, d.OpenCount, d.AccountValue), s);

        var warning = r.OpenPositionWarning
            ? $"{d.OpenCount} open position(s); the limit is {s.MaxOpenPositions}."
            : null;

        return ServiceResult<SizerResultDto>.Ok(new SizerResultDto(
            ticker, request.Entry, level.Stop, level.Target, r.Capital, r.RiskBudget, r.RiskPerShare,
            r.SharesByRisk, r.SharesByCap, r.SharesByCash, r.Shares, r.PositionCost, r.RiskDollars, r.RiskPct,
            r.RewardRisk, r.MaxEntryForMinRewardRisk, r.Verdict, r.Verdict == PositionSizer.VerdictOk, warning,
            d.AvailableCash, d.OpenCount, strategy!.Key));
    }

    /// <summary>The given stop and target, with a missing one filled from the strategy's rule.</summary>
    private async Task<(decimal Stop, decimal Target)?> LevelsAsync(
        SizerRequest request, string? ticker, Strategy strategy, ValidationErrors errors, CancellationToken ct)
    {
        if (request.Stop is { } givenStop && request.Target is { } givenTarget)
            return (givenStop, givenTarget);

        var missing = request.Stop is null ? nameof(request.Stop) : nameof(request.Target);
        var reply = await bars.GetAsync(ticker!, new BarsQuery { Days = BarsQuery.MaxDays }, ct);
        var closes = reply.Value!.Bars.Select(b => b.Close).ToList();
        if (closes.Count == 0)
        {
            errors.Add(missing, $"No completed bars are available for {ticker}; give a {missing.ToLowerInvariant()}.");
            return null;
        }

        var rules = StrategyService.RulesOf(strategy);
        var stop = request.Stop ?? StrategyLevels.Stop(closes, rules);
        var target = request.Target ?? StrategyLevels.Target(closes, rules, request.Entry, stop);
        return (stop, target);
    }
}
