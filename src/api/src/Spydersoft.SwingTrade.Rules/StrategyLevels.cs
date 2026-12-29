namespace Spydersoft.SwingTrade.Rules;

/// <summary>How a strategy places its stop and target. Exactly one of the two target rules is set.</summary>
public sealed record StrategyRules(int StopLookback, int? TargetLookback, decimal? TargetRMultiple);

public static class StrategyLevels
{
    /// <summary>Lowest completed close in the stop lookback, the signal day's close included.</summary>
    public static decimal Stop(IReadOnlyList<decimal> closesOldestFirst, StrategyRules rules)
    {
        ArgumentNullException.ThrowIfNull(rules);
        return SwingLevelCalculator.Calculate(closesOldestFirst, rules.StopLookback).SwingLow;
    }

    /// <summary>
    /// The highest completed close in the target lookback, or entry plus a multiple of the risk, rounded up to the next
    /// cent so rounding cannot fail a reward:risk check. A stop at or above the entry gives a target at or below it.
    /// </summary>
    public static decimal Target(IReadOnlyList<decimal> closesOldestFirst, StrategyRules rules, decimal entry, decimal stop)
    {
        ArgumentNullException.ThrowIfNull(rules);
        if (rules.TargetRMultiple is { } r)
            return Math.Ceiling((entry + r * (entry - stop)) * 100m) / 100m;

        return SwingLevelCalculator.Calculate(closesOldestFirst, rules.TargetLookback ?? SwingLevelCalculator.DefaultLookback).PriorHigh;
    }
}
