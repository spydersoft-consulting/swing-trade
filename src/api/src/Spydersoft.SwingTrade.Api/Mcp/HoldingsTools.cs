using System.ComponentModel;
using ModelContextProtocol.Server;
using Spydersoft.SwingTrade.Api.Services.Holdings;

namespace Spydersoft.SwingTrade.Api.Mcp;

/// <summary>
/// Read-only, registered only when <c>Mcp:EnableHoldings</c> is on, and then only for callers who also hold
/// <c>swingtrade.trader</c>, as holdings are not shown to the Reader role.
/// </summary>
[McpServerToolType]
public class HoldingsTools(HoldingsService holdings, McpEnvelopeFactory envelope)
{
    public const string ToolName = "get_holdings";

    [McpServerTool(Name = ToolName, ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Microsoft.AspNetCore.Authorization.Authorize(Policy = SwingTradeAuth.Policies.McpWrite)]
    [Description("What the owner holds at the brokers, from their uploaded files: accounts, positions, value, cost basis, gain and the day's change, with totals. A position is priced at the last close when atClose is true, otherwise at the file's value on priceDate. Holdings are not trades: they have no stop or target and do not count toward sizing or account value. Never suggest buying or selling a holding." + JournalTools.Notice)]
    public async Task<string> GetHoldings(
        [Description("Also list each position's tax lots (default false).")] bool includeLots = false,
        CancellationToken ct = default)
    {
        var data = await holdings.GetAsync(ct);
        if (!includeLots)
            data = data with { Accounts = data.Accounts.Select(a => a with { Positions = a.Positions.Select(p => p with { Lots = [] }).ToList() }).ToList() };
        return await envelope.WrapAsync(data, ct: ct);
    }
}
