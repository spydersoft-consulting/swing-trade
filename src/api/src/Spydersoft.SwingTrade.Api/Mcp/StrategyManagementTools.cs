using System.ComponentModel;
using ModelContextProtocol;
using ModelContextProtocol.Server;
using Spydersoft.SwingTrade.Api.Services;
using Spydersoft.SwingTrade.Contracts.Strategies;

namespace Spydersoft.SwingTrade.Api.Mcp;

/// <summary>
/// Adds and edits strategies; deactivating one is an edit, and none is deleted. Registered only when
/// <c>Mcp:EnableStrategyManagement</c> is on, and then only for callers who also hold <c>swingtrade.trader</c>.
/// </summary>
[McpServerToolType]
public class StrategyManagementTools(StrategyService strategies)
{
    public const string CreateStrategyToolName = "create_strategy";
    public const string UpdateStrategyToolName = "update_strategy";

    [McpServerTool(Name = CreateStrategyToolName, ReadOnly = false, Destructive = false, Idempotent = false, OpenWorld = false)]
    [Microsoft.AspNetCore.Authorization.Authorize(Policy = SwingTradeAuth.Policies.McpWrite)]
    [Description("Adds a strategy: a stop and target rule with its own limits and capital. Give exactly one of targetLookback and targetRMultiple. Fails if the key already exists. Needs the trader role as well as the MCP role." + JournalTools.Notice)]
    public async Task<string> CreateStrategy(
        [Description("Short unique code of up to 16 letters, digits, dash or underscore, for example B. It cannot be changed later.")] string key,
        [Description("Display name.")] string name,
        [Description("Starting capital, above zero.")] decimal startingCapital,
        [Description("The stop is the lowest close of this many bars (5 to 120).")] int stopLookback,
        [Description("The target is the highest close of this many bars (5 to 120).")] int? targetLookback = null,
        [Description("The target is the entry plus this multiple of the risk (above 0, at most 100).")] decimal? targetRMultiple = null,
        [Description("Open-position limit. Omit for no limit.")] int? maxOpenPositions = null,
        [Description("True to limit shares to the strategy's available cash.")] bool enforceCash = false,
        [Description("Optional description.")] string? description = null,
        [Description("True to make it the default strategy instead of the current one.")] bool isDefault = false,
        CancellationToken ct = default)
    {
        var request = new CreateStrategyRequest
        {
            Key = key,
            Name = name,
            Description = description,
            Active = true,
            IsDefault = isDefault,
            MaxOpenPositions = maxOpenPositions,
            EnforceCash = enforceCash,
            StartingCapital = startingCapital,
            StopLookback = stopLookback,
            TargetLookback = targetLookback,
            TargetRMultiple = targetRMultiple
        };
        return Serialize(McpEnvelopeFactory.Unwrap(await strategies.CreateAsync(request, ct), "Strategy"));
    }

    [McpServerTool(Name = UpdateStrategyToolName, ReadOnly = false, Destructive = false, Idempotent = true, OpenWorld = false)]
    [Microsoft.AspNetCore.Authorization.Authorize(Policy = SwingTradeAuth.Policies.McpWrite)]
    [Description("Edits a strategy. Omitted values stay as they are. active false deactivates it (strategies are never deleted; the default cannot be deactivated). Giving one target rule replaces the other. Needs the trader role as well as the MCP role." + JournalTools.Notice)]
    public async Task<string> UpdateStrategy(
        [Description("Strategy key from list_strategies.")] string key,
        [Description("Display name.")] string? name = null,
        [Description("Description; an empty string clears it.")] string? description = null,
        [Description("False to deactivate, true to reactivate.")] bool? active = null,
        [Description("True to make it the default. To change the default, set it on the other strategy.")] bool? isDefault = null,
        [Description("Open-position limit.")] int? maxOpenPositions = null,
        [Description("True to remove the open-position limit.")] bool noPositionLimit = false,
        [Description("True to limit shares to the strategy's available cash.")] bool? enforceCash = null,
        [Description("Starting capital, above zero.")] decimal? startingCapital = null,
        [Description("The stop is the lowest close of this many bars (5 to 120).")] int? stopLookback = null,
        [Description("The target is the highest close of this many bars (5 to 120).")] int? targetLookback = null,
        [Description("The target is the entry plus this multiple of the risk (above 0, at most 100).")] decimal? targetRMultiple = null,
        CancellationToken ct = default)
    {
        if (noPositionLimit && maxOpenPositions is not null)
            throw new McpException("Give either maxOpenPositions or noPositionLimit, not both.");

        var wanted = StrategyService.Normalize(key);
        var current = (await strategies.ListAsync(ct)).FirstOrDefault(s => s.Key == wanted)
            ?? throw new McpException($"Strategy {wanted} was not found.");
        var newTarget = targetLookback is not null || targetRMultiple is not null;
        var request = new UpdateStrategyRequest
        {
            Name = name ?? current.Name,
            Description = description ?? current.Description,
            Active = active ?? current.Active,
            IsDefault = isDefault ?? current.IsDefault,
            MaxOpenPositions = noPositionLimit ? null : maxOpenPositions ?? current.MaxOpenPositions,
            EnforceCash = enforceCash ?? current.EnforceCash,
            StartingCapital = startingCapital ?? current.StartingCapital,
            StopLookback = stopLookback ?? current.StopLookback,
            TargetLookback = newTarget ? targetLookback : current.TargetLookback,
            TargetRMultiple = newTarget ? targetRMultiple : current.TargetRMultiple
        };
        return Serialize(McpEnvelopeFactory.Unwrap(await strategies.UpdateAsync(wanted, request, ct), $"Strategy {wanted}"));
    }

    private static string Serialize(StrategyDto dto) => System.Text.Json.JsonSerializer.Serialize(dto, McpEnvelopeFactory.Json);
}
