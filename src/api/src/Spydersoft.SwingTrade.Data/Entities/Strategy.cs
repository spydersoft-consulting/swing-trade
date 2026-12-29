using Spydersoft.SwingTrade.Rules;

namespace Spydersoft.SwingTrade.Data.Entities;

/// <summary>A stop/target rule set with its own limits, capital and results. Deactivated, never deleted.</summary>
public class Strategy
{
    public const string DefaultKey = "A";

    public int Id { get; set; }
    public string Key { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public bool Active { get; set; }
    public bool IsDefault { get; set; }

    /// <summary>Null means no limit.</summary>
    public int? MaxOpenPositions { get; set; }
    public bool EnforceCash { get; set; }
    public decimal StartingCapital { get; set; }

    /// <summary>The stop is the lowest close in this many bars.</summary>
    public int StopLookback { get; set; }

    /// <summary>The target is the highest close in this many bars. Exactly one of this and <see cref="TargetRMultiple"/> is set.</summary>
    public int? TargetLookback { get; set; }

    /// <summary>The target is entry plus this many times the risk per share.</summary>
    public decimal? TargetRMultiple { get; set; }

    /// <summary>The seeded strategy: the plan's limits and the 20-bar swing low and prior high.</summary>
    public static Strategy CreateDefault() => new()
    {
        Key = DefaultKey,
        Name = "Current rules",
        Description = "Stop at the lowest close and target at the highest close of the last 20 bars.",
        Active = true,
        IsDefault = true,
        MaxOpenPositions = RulesSettings.Default.MaxOpenPositions,
        EnforceCash = true,
        StartingCapital = RulesSettings.Default.StartingCapital,
        StopLookback = SwingLevelCalculator.DefaultLookback,
        TargetLookback = SwingLevelCalculator.DefaultLookback
    };
}
