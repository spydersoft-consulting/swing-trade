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

    [Display(Name = "Show amounts", Description = "Shares, position size, risk and profit. Every screen can read them.")]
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
    IReadOnlyList<string> Problems);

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

public sealed record Trade(
    int Id, string Ticker, string Status, string Setup, DateOnly? OpenDate, int Shares,
    decimal EntryPrice, decimal StopPrice, decimal TargetPrice,
    decimal Position, decimal RiskDollars, decimal PlannedRewardRisk);

public sealed record WatchlistRow(string Ticker, string? SignalText, bool Stale);

public sealed record BarsReply(IReadOnlyList<Bar> Bars);

public sealed record Bar(DateOnly Date, decimal Close, decimal? Ma20, decimal? Ma50);

/// <summary>Planned and open trades from the Swing Trade API, with their daily closes.</summary>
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

        var problems = new List<string>();
        var series = new Dictionary<string, IReadOnlyList<Bar>>(StringComparer.Ordinal);
        var rows = new Dictionary<string, WatchlistRow>(StringComparer.Ordinal);
        if (trades.Count > 0)
        {
            foreach (var row in await api.GetAsync<List<WatchlistRow>>("api/v1/watchlist", cancellationToken))
                rows[row.Ticker] = row;
        }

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
            problems);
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
