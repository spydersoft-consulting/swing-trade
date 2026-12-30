using System.ComponentModel.DataAnnotations;

namespace Spydersoft.SwingTrade.Contracts.Holdings;

public class HoldingsFile
{
    [MaxLength(200)]
    public string Name { get; set; } = string.Empty;

    /// <summary>The file's bytes, base64 in JSON.</summary>
    public byte[] Content { get; set; } = [];
}

/// <summary>The same request previews and then commits an upload.</summary>
public class HoldingsImportRequest
{
    public List<HoldingsFile> Files { get; set; } = [];

    /// <summary>The account for a file that names none (E*TRADE). Omitted: the only E*TRADE account, or a new one.</summary>
    public int? AccountId { get; set; }

    [MaxLength(100)]
    public string? NewAccountName { get; set; }

    /// <summary>The as-of date for a file that has none. Omitted: today in New York.</summary>
    public DateOnly? AsOf { get; set; }

    /// <summary>The stock symbol for a file that names none (an employee plan's "Portfolio details").</summary>
    [MaxLength(16)]
    public string? Symbol { get; set; }
}

public class UpdateHoldingAccountRequest
{
    [MaxLength(100)]
    public string Name { get; set; } = string.Empty;

    public HoldingAccountType Type { get; set; }
}

public sealed record LotDto(
    DateOnly Acquired, decimal Quantity, decimal? CostBasis, LotOrigin Origin, DateOnly? GrantDate,
    HoldingTerm Term, decimal? Value, decimal? Gain);

/// <summary><see cref="AtClose"/>: price and value come from the stored close of <see cref="PriceDate"/>, not the file.</summary>
/// <param name="DayChangePercent">That close against the one before it; null without both.</param>
public sealed record PositionDto(
    string Ticker, string Description, PositionKind Kind, decimal? Quantity, decimal? Price, decimal Value,
    decimal? CostBasis, decimal? Gain, DateOnly PriceDate, bool AtClose, decimal? DayChangePercent, List<LotDto> Lots);

/// <summary>Gain and cost basis cover only the securities that have a cost basis.</summary>
public sealed record HoldingsTotals(decimal Value, decimal CostBasis, decimal Gain, int PositionsWithoutCostBasis);

public sealed record HoldingAccountDto(
    int Id, Broker Broker, string Name, string? Last4, HoldingAccountType Type, int ImportId, DateOnly AsOf,
    HoldingsTotals Totals, List<PositionDto> Positions);

public sealed record HoldingsDto(HoldingsTotals Totals, List<HoldingAccountDto> Accounts);

public sealed record AccountPreviewDto(
    int? AccountId, Broker Broker, string Name, string? Last4, DateOnly AsOf, HoldingsTotals Totals,
    List<PositionDto> Positions, List<string> Added, List<string> Removed, List<string> Changed);

public sealed record HoldingsImportPreviewDto(List<AccountPreviewDto> Accounts, List<string> Warnings);
