using System.ComponentModel.DataAnnotations;

namespace Spydersoft.SwingTrade.Contracts.Strategies;

/// <summary>A stop/target rule set with its own limits and capital.</summary>
public sealed record StrategyDto(
    string Key,
    string Name,
    string? Description,
    bool Active,
    bool IsDefault,
    int? MaxOpenPositions,
    bool EnforceCash,
    decimal StartingCapital,
    int StopLookback,
    int? TargetLookback,
    decimal? TargetRMultiple);

/// <summary>Exactly one of TargetLookback and TargetRMultiple is given.</summary>
public class UpdateStrategyRequest
{
    [MaxLength(100)]
    public string Name { get; set; } = string.Empty;

    [MaxLength(500)]
    public string? Description { get; set; }

    public bool Active { get; set; } = true;

    /// <summary>True makes this the default strategy instead of the current one.</summary>
    public bool IsDefault { get; set; }

    /// <summary>Null means no limit.</summary>
    public int? MaxOpenPositions { get; set; }
    public bool EnforceCash { get; set; }
    public decimal StartingCapital { get; set; }
    public int StopLookback { get; set; }
    public int? TargetLookback { get; set; }
    public decimal? TargetRMultiple { get; set; }
}

public class CreateStrategyRequest : UpdateStrategyRequest
{
    /// <summary>Short unique code, for example B. It cannot be changed later.</summary>
    [MaxLength(16)]
    public string Key { get; set; } = string.Empty;
}

/// <summary>One strategy's results. Figures are never added across strategies.</summary>
public sealed record StrategyComparisonDto(
    string Key,
    string Name,
    bool Active,
    int ClosedTrades,
    int OpenTrades,
    decimal? WinRate,
    decimal? AvgR,
    decimal? ProfitFactor,
    decimal NetPnl,
    decimal? PlanAdherence);
