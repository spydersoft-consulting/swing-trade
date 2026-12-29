using Spydersoft.SwingTrade.Contracts.Settings;
using Spydersoft.SwingTrade.Data.Entities;
using Spydersoft.SwingTrade.Rules;

namespace Spydersoft.SwingTrade.Api.Services;

internal static class SettingsMapping
{
    /// <summary>The global thresholds; capital and limits are the plan defaults until a strategy is applied.</summary>
    public static RulesSettings ToRules(Settings s) => RulesSettings.Default with
    {
        MaxRiskPct = s.MaxRiskPct,
        MinRewardRisk = s.MinRewardRisk,
        TaxSetAsideRate = s.TaxSetAsideRate,
        WashSaleWindowDays = s.WashSaleWindowDays,
        MaxPositionPct = s.MaxPositionPct,
        PullbackBandLow = s.PullbackBandLow,
        PullbackBandHigh = s.PullbackBandHigh,
        ExtendedThreshold = s.ExtendedThreshold,
        RiskBasis = s.RiskBasis
    };

    public static RulesSettings Apply(RulesSettings s, Strategy strategy) => s with
    {
        StartingCapital = strategy.StartingCapital,
        MaxOpenPositions = strategy.MaxOpenPositions,
        EnforceCash = strategy.EnforceCash
    };

    public static SettingsDto ToDto(RulesSettings s) => new(
        s.StartingCapital, s.MaxRiskPct, s.MaxOpenPositions, s.MinRewardRisk, s.TaxSetAsideRate,
        s.WashSaleWindowDays, s.MaxPositionPct, s.PullbackBandLow, s.PullbackBandHigh,
        s.ExtendedThreshold, s.RiskBasis);
}
