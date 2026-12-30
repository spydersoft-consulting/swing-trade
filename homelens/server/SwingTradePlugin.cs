using System.ComponentModel.DataAnnotations;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Spydersoft.HomeLens.Plugins;

namespace Spydersoft.SwingTrade.HomeLens;

public sealed class SwingTradeSettings
{
    [Connection(SwingTradePlugin.ConnectionType, Scopes = ["swingtrade.read", "offline_access"])]
    [Display(Name = "Swing Trade connection", Description = "An OpenID Connect sign-in connection to the Swing Trade API.")]
    public string? Connection { get; set; }

    [Display(Name = "Show amounts", Description = "Shares, position size, risk, profit and holding values. Every screen can read them.")]
    public bool ShowAmounts { get; set; }
}

public sealed class SwingTradeWidgetOptions
{
    [Display(Description = "Which trades the list shows.")]
    [AllowedValues("all", "open", "planned")]
    public string Show { get; set; } = "all";

    [Display(Description = "The chart's ticker. Empty shows the first open trade.")]
    public string? Ticker { get; set; }
}

public sealed record SwingTradeData(
    IReadOnlyList<TradeView> Trades,
    IReadOnlyDictionary<string, IReadOnlyList<Bar>> Series,
    IReadOnlyList<string> Problems,
    HoldingsView? Holdings,
    IReadOnlyList<WatchlistItem> Watchlist);

/// <summary>One watched ticker.</summary>
/// <param name="PercentVsMa20">The last close's distance from its 20-day average.</param>
public sealed record WatchlistItem(
    string Ticker, decimal? Last, decimal? PercentVsMa20, string? Trend, string? Signal, DateOnly? AsOf, bool Stale);

/// <param name="Value">Null, like the gains, unless the settings show amounts.</param>
/// <param name="Problem">Why there are no rows, when Swing Trade would not give them.</param>
public sealed record HoldingsView(IReadOnlyList<HoldingView> Rows, decimal? Value, decimal? Gain, string? Problem);

/// <summary>One symbol across all accounts.</summary>
/// <param name="Weight">Percent of the value of all holdings.</param>
/// <param name="AsOf">The date of the close, or of the broker's file when there is none.</param>
public sealed record HoldingView(
    string Ticker, bool Cash, decimal Weight, decimal? Price, decimal? ChangePercent, DateOnly AsOf, bool AtClose,
    decimal? Value, decimal? Gain);

public sealed record Holdings(IReadOnlyList<HoldingAccount> Accounts);

public sealed record HoldingAccount(IReadOnlyList<Position> Positions);

public sealed record Position(
    string Ticker, string Kind, decimal? Price, decimal Value, decimal? Gain, DateOnly PriceDate, bool AtClose, decimal? DayChangePercent);

/// <param name="Change">The last close against the one before it.</param>
/// <param name="ToStopPercent">From the last close to the stop.</param>
/// <param name="R">Open trades only: the move since entry in multiples of the risk per share.</param>
/// <param name="Shares">Null, like the other amounts, unless the settings show them.</param>
public sealed record TradeView(
    int Id, string Ticker, string Status, string Setup, DateOnly? OpenDate,
    decimal Entry, decimal Stop, decimal Target, decimal RewardRisk,
    decimal? Last, DateOnly? AsOf, decimal? Change, decimal? ChangePercent,
    decimal? FromEntryPercent, decimal? ToStopPercent, decimal? ToTargetPercent, decimal? R,
    string? Signal, bool Stale,
    int? Shares, decimal? Position, decimal? Risk, decimal? Gain);

public sealed record Strategy(string Key, bool IsDefault);

public sealed record Trade(
    int Id, string Ticker, string Strategy, string Status, string Setup, DateOnly? OpenDate, int Shares,
    decimal EntryPrice, decimal StopPrice, decimal TargetPrice,
    decimal Position, decimal RiskDollars, decimal PlannedRewardRisk);

public sealed record WatchlistRow(
    string Ticker, DateOnly? AsOfDate, decimal? Last, decimal? PctVs20, string? TrendText, string? SignalText, bool Stale);

public sealed record BarsReply(IReadOnlyList<Bar> Bars);

public sealed record Bar(DateOnly Date, decimal Close, decimal? Ma20, decimal? Ma50);

/// <summary>The default strategy's planned and open trades, with their daily closes, the watchlist and the holdings.</summary>
public sealed class SwingTradePlugin : IHomeLensPlugin
{
    /// <summary>The host's OpenID Connect sign-in connection type.</summary>
    public const string ConnectionType = "oauth2";

    private static readonly string[] Statuses = ["Open", "Planned"];

    public Type SettingsType => typeof(SwingTradeSettings);

    public Type WidgetOptionsType => typeof(SwingTradeWidgetOptions);

    public TimeSpan RefreshInterval => TimeSpan.FromMinutes(5);

    public async Task<object?> FetchAsync(PluginContext context, CancellationToken cancellationToken)
    {
        var settings = context.SettingsAs<SwingTradeSettings>();
        var connection = context.Connection(settings.Connection)
            ?? throw new PluginConfigurationException("choose a Swing Trade connection");
        if (connection.AccessToken is null)
            throw new PluginConfigurationException($"connect the account on the connection '{connection.Name}'");

        var api = new Api(context.Http, connection);
        var trades = new List<Trade>();
        foreach (var status in Statuses)
            trades.AddRange(await api.GetAsync<List<Trade>>($"api/v1/trades?status={status}", cancellationToken));

        if (trades.Count > 0)
        {
            var strategies = await api.GetAsync<List<Strategy>>("api/v1/strategies", cancellationToken);
            var key = strategies.Single(s => s.IsDefault).Key;
            trades.RemoveAll(t => t.Strategy != key);
        }

        var problems = new List<string>();
        var series = new Dictionary<string, IReadOnlyList<Bar>>(StringComparer.Ordinal);
        var rows = new Dictionary<string, WatchlistRow>(StringComparer.Ordinal);
        var watchlist = await api.GetAsync<List<WatchlistRow>>("api/v1/watchlist", cancellationToken);
        foreach (var row in watchlist)
            rows[row.Ticker] = row;

        foreach (var ticker in trades.Select(t => t.Ticker).Distinct(StringComparer.Ordinal))
        {
            try
            {
                var reply = await api.GetAsync<BarsReply>(
                    $"api/v1/instruments/{Uri.EscapeDataString(ticker)}/bars", cancellationToken);
                series[ticker] = reply.Bars;
            }
            catch (Exception ex) when (ex is HttpRequestException or JsonException)
            {
                problems.Add($"No prices for {ticker}");
            }
        }

        return new SwingTradeData(
            [.. trades.Select(t => View(t, series.GetValueOrDefault(t.Ticker), rows.GetValueOrDefault(t.Ticker), settings.ShowAmounts))],
            series,
            problems,
            await HoldingsAsync(api, settings.ShowAmounts, cancellationToken),
            [.. watchlist.Select(View)]);
    }

    public static TradeView View(Trade trade, IReadOnlyList<Bar>? bars, WatchlistRow? row, bool amounts)
    {
        var latest = bars is { Count: > 0 } ? bars[^1] : null;
        var previous = bars is { Count: > 1 } ? bars[^2] : null;
        decimal? last = latest?.Close;
        decimal? change = last - previous?.Close;
        var open = trade.Status == "Open";
        var risk = trade.EntryPrice - trade.StopPrice;

        return new TradeView(
            trade.Id, trade.Ticker, trade.Status, trade.Setup, trade.OpenDate,
            trade.EntryPrice, trade.StopPrice, trade.TargetPrice, trade.PlannedRewardRisk,
            last, latest?.Date, change, Percent(change, previous?.Close),
            Percent(last - trade.EntryPrice, trade.EntryPrice),
            Percent(trade.StopPrice - last, last),
            Percent(trade.TargetPrice - last, last),
            open && risk != 0 ? (last - trade.EntryPrice) / risk : null,
            row?.SignalText, row?.Stale ?? false,
            amounts ? trade.Shares : null,
            amounts ? trade.Position : null,
            amounts ? trade.RiskDollars : null,
            amounts && open ? (last - trade.EntryPrice) * trade.Shares : null);
    }

    public static WatchlistItem View(WatchlistRow row) =>
        new(row.Ticker, row.Last, row.PctVs20 * 100, row.TrendText, row.SignalText, row.AsOfDate, row.Stale);

    public static HoldingsView View(Holdings holdings, bool amounts)
    {
        var positions = holdings.Accounts.SelectMany(a => a.Positions).ToList();
        var total = positions.Sum(p => p.Value);
        var rows = positions
            .GroupBy(p => (p.Ticker, Cash: p.Kind == "Cash"))
            .Select(g =>
            {
                var latest = g.MaxBy(p => p.PriceDate)!;
                var value = g.Sum(p => p.Value);
                return (Value: value, Row: new HoldingView(
                    g.Key.Ticker, g.Key.Cash, total == 0 ? 0 : value / total * 100,
                    latest.Price, latest.DayChangePercent, latest.PriceDate, latest.AtClose,
                    amounts ? value : null,
                    amounts && g.Any(p => p.Gain is not null) ? g.Sum(p => p.Gain) : null));
            })
            .OrderByDescending(r => r.Value)
            .Select(r => r.Row)
            .ToList();

        return new HoldingsView(
            rows,
            amounts ? total : null,
            amounts && !rows.TrueForAll(r => r.Gain is null) ? rows.Sum(r => r.Gain) : null,
            null);
    }

    /// <summary>A failure here leaves the trades: holdings need a role the trades do not.</summary>
    private static async Task<HoldingsView> HoldingsAsync(Api api, bool amounts, CancellationToken cancellationToken)
    {
        try
        {
            return View(await api.GetAsync<Holdings>("api/v1/holdings", cancellationToken), amounts);
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or PluginConfigurationException)
        {
            var problem = ex is PluginConfigurationException ? "This account cannot read holdings" : "No holdings from Swing Trade";
            return new HoldingsView([], null, null, problem);
        }
    }

    private static decimal? Percent(decimal? part, decimal? whole) => whole is null or 0 ? null : part / whole * 100;

    private sealed class Api(HttpClient http, PluginConnection connection)
    {
        public async Task<T> GetAsync<T>(string path, CancellationToken cancellationToken)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, connection.Address(path));
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", connection.AccessToken);
            using var response = await http.SendAsync(request, cancellationToken);
            if (response.StatusCode == HttpStatusCode.Unauthorized)
                throw new PluginConfigurationException("Swing Trade refused the sign-in; connect the account again");
            if (response.StatusCode == HttpStatusCode.Forbidden)
                throw new PluginConfigurationException("this account has no access to Swing Trade");

            response.EnsureSuccessStatusCode();
            return await response.Content.ReadFromJsonAsync<T>(JsonSerializerOptions.Web, cancellationToken)
                ?? throw new JsonException("Empty reply.");
        }
    }
}
