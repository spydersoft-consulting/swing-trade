using Microsoft.EntityFrameworkCore;
using Spydersoft.SwingTrade.Contracts.Settings;
using Spydersoft.SwingTrade.Data;
using Spydersoft.SwingTrade.Data.Entities;
using Spydersoft.SwingTrade.Rules;

namespace Spydersoft.SwingTrade.Api.Services;

public class SettingsService(SwingTradeDbContext db)
{
    /// <summary>
    /// The thresholds every rule reads, with the capital and limits of <paramref name="strategy"/> (the default strategy
    /// when omitted). Falls back to the plan defaults if a row is missing.
    /// </summary>
    public async Task<RulesSettings> GetRulesAsync(CancellationToken ct = default, Strategy? strategy = null)
    {
        var row = await db.Settings.AsNoTracking().FirstOrDefaultAsync(ct);
        var rules = row is null ? RulesSettings.Default : SettingsMapping.ToRules(row);
        strategy ??= await db.Strategies.AsNoTracking().FirstOrDefaultAsync(s => s.IsDefault, ct);
        return strategy is null ? rules : SettingsMapping.Apply(rules, strategy);
    }

    public async Task<SettingsDto> GetAsync(CancellationToken ct = default, Strategy? strategy = null) =>
        SettingsMapping.ToDto(await GetRulesAsync(ct, strategy));

    public async Task<ServiceResult<SettingsDto>> UpdateAsync(UpdateSettingsRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var errors = Validate(request);
        if (errors.Any)
            return errors.ToResult<SettingsDto>();

        var row = await db.Settings.FirstOrDefaultAsync(ct);
        if (row is null)
        {
            row = new Settings { Id = Settings.SingletonId };
            db.Settings.Add(row);
        }

        row.MaxRiskPct = request.MaxRiskPct;
        row.MinRewardRisk = request.MinRewardRisk;
        row.TaxSetAsideRate = request.TaxSetAsideRate;
        row.WashSaleWindowDays = request.WashSaleWindowDays;
        row.MaxPositionPct = request.MaxPositionPct;
        row.PullbackBandLow = request.PullbackBandLow;
        row.PullbackBandHigh = request.PullbackBandHigh;
        row.ExtendedThreshold = request.ExtendedThreshold;
        row.RiskBasis = request.RiskBasis;
        await db.SaveChangesAsync(ct);

        return ServiceResult<SettingsDto>.Ok(await GetAsync(ct));
    }

    private static ValidationErrors Validate(UpdateSettingsRequest r)
    {
        var e = new ValidationErrors();
        if (r.MaxRiskPct is <= 0m or > 1m) e.Add(nameof(r.MaxRiskPct), "Max risk must be a fraction above 0 and at most 1.");
        if (r.MinRewardRisk <= 0m) e.Add(nameof(r.MinRewardRisk), "Minimum reward:risk must be greater than zero.");
        if (r.TaxSetAsideRate is < 0m or > 1m) e.Add(nameof(r.TaxSetAsideRate), "Tax set-aside rate must be a fraction from 0 to 1.");
        if (r.WashSaleWindowDays < 0) e.Add(nameof(r.WashSaleWindowDays), "Wash-sale window cannot be negative.");
        if (r.MaxPositionPct is <= 0m or > 1m) e.Add(nameof(r.MaxPositionPct), "Position cap must be a fraction above 0 and at most 1.");
        if (r.PullbackBandLow > r.PullbackBandHigh) e.Add(nameof(r.PullbackBandLow), "Pullback band low cannot exceed the band high.");
        e.MaxAmount(nameof(r.MinRewardRisk), r.MinRewardRisk, 99_999m);
        e.MaxAmount(nameof(r.PullbackBandHigh), r.PullbackBandHigh, 999m);
        e.MaxAmount(nameof(r.ExtendedThreshold), r.ExtendedThreshold, 999m);
        if (r.PullbackBandLow < -999m) e.Add(nameof(r.PullbackBandLow), "Pullback band low cannot be below -999.");
        if (!Enum.IsDefined(r.RiskBasis)) e.Add(nameof(r.RiskBasis), "Unknown risk basis.");
        return e;
    }
}
