using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using NUnit.Framework;
using Spydersoft.HomeLens.Plugins;

namespace Spydersoft.SwingTrade.HomeLens.UnitTests;

public class SwingTradePluginTests
{
    private const string OpenTrade =
        """[{"id":1,"ticker":"AAA","strategy":"A","status":"Open","setup":"Pullback","openDate":"2026-01-05","shares":10,"entryPrice":100,"stopPrice":90,"targetPrice":130,"position":1000,"riskDollars":100,"plannedRewardRisk":3}]""";

    private const string PlannedTrade =
        """[{"id":2,"ticker":"BBB","strategy":"A","status":"Planned","setup":"Breakout","openDate":null,"shares":5,"entryPrice":50,"stopPrice":45,"targetPrice":65,"position":250,"riskDollars":25,"plannedRewardRisk":3}]""";

    private const string Strategies = """[{"key":"A","isDefault":true},{"key":"T","isDefault":false}]""";

    private const string Watchlist = """[{"ticker":"AAA","asOfDate":"2026-01-09","last":110,"pctVs20":0.1,"trendText":"Uptrend","signalText":"Watch","stale":true}]""";

    private const string AaaBars =
        """{"ticker":"AAA","days":2,"bars":[{"date":"2026-01-08","close":100,"ma20":99,"ma50":null},{"date":"2026-01-09","close":110,"ma20":100,"ma50":null}]}""";

    private const string HoldingsReply =
        """
        {"accounts":[
          {"positions":[
            {"ticker":"AAA","kind":"Security","price":110,"value":300,"gain":100,"priceDate":"2026-01-09","atClose":true,"dayChangePercent":10},
            {"ticker":"MMF","kind":"Cash","value":200,"gain":null,"priceDate":"2026-01-05","atClose":false,"dayChangePercent":null}]},
          {"positions":[
            {"ticker":"AAA","kind":"Security","price":110,"value":500,"gain":-20,"priceDate":"2026-01-09","atClose":true,"dayChangePercent":10}]}]}
        """;

    private sealed class FakeApi : HttpMessageHandler
    {
        public Dictionary<string, (HttpStatusCode Status, string Body)> Replies { get; } = new()
        {
            ["/api/v1/trades?status=Open"] = (HttpStatusCode.OK, OpenTrade),
            ["/api/v1/trades?status=Planned"] = (HttpStatusCode.OK, PlannedTrade),
            ["/api/v1/strategies"] = (HttpStatusCode.OK, Strategies),
            ["/api/v1/watchlist"] = (HttpStatusCode.OK, Watchlist),
            ["/api/v1/holdings"] = (HttpStatusCode.OK, HoldingsReply),
            ["/api/v1/instruments/AAA/bars"] = (HttpStatusCode.OK, AaaBars),
            ["/api/v1/instruments/BBB/bars"] = (HttpStatusCode.NotFound, ""),
        };

        public List<string?> Authorizations { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Authorizations.Add(request.Headers.Authorization?.ToString());
            var (status, body) = Replies[request.RequestUri!.PathAndQuery];
            return Task.FromResult(new HttpResponseMessage(status)
            {
                Content = new StringContent(body, Encoding.UTF8, "application/json")
            });
        }
    }

    private static PluginContext Context(FakeApi api, bool amounts = false, string? token = "token-1", string? chosen = "c1") =>
        new(NullLogger.Instance, TimeProvider.System, new HttpClient(api),
            new SwingTradeSettings { Connection = chosen, ShowAmounts = amounts })
        {
            Connections = new Dictionary<string, PluginConnection>
            {
                ["c1"] = new("c1", "oauth2", "Swing Trade", new Dictionary<string, string> { ["url"] = "https://swing.example.test/" })
                {
                    AccessToken = token
                }
            }
        };

    private static async Task<SwingTradeData> FetchAsync(PluginContext context) =>
        (SwingTradeData)(await new SwingTradePlugin().FetchAsync(context, CancellationToken.None))!;

    [Test]
    public async Task Fetch_JoinsTradesWithPrices_OpenFirst()
    {
        var api = new FakeApi();

        var data = await FetchAsync(Context(api));

        var open = data.Trades[0];
        Assert.Multiple(() =>
        {
            Assert.That(data.Trades.Select(t => t.Ticker), Is.EqualTo(new[] { "AAA", "BBB" }));
            Assert.That((open.Last, open.Change, open.ChangePercent), Is.EqualTo(((decimal?)110, (decimal?)10, (decimal?)10)));
            Assert.That(open.FromEntryPercent, Is.EqualTo(10));
            Assert.That(open.R, Is.EqualTo(1));
            Assert.That(open.ToStopPercent, Is.EqualTo(-18.18m).Within(0.01m));
            Assert.That(open.ToTargetPercent, Is.EqualTo(18.18m).Within(0.01m));
            Assert.That((open.Signal, open.Stale), Is.EqualTo(("Watch", true)));
            Assert.That(data.Series["AAA"], Has.Count.EqualTo(2));
            Assert.That(api.Authorizations, Is.All.EqualTo("Bearer token-1"));
        });
    }

    [Test]
    public async Task Fetch_AddsUpEachHoldingAcrossAccounts_WithoutAmounts()
    {
        var holdings = (await FetchAsync(Context(new FakeApi()))).Holdings!;

        Assert.Multiple(() =>
        {
            Assert.That(holdings.Rows.Select(r => (r.Ticker, r.Weight)), Is.EqualTo(new[] { ("AAA", 80m), ("MMF", 20m) }));
            Assert.That(holdings.Rows[0].ChangePercent, Is.EqualTo(10));
            Assert.That(holdings.Rows.Select(r => r.Price), Is.EqualTo(new decimal?[] { 110, null }));
            Assert.That(holdings.Rows[1].Cash, Is.True);
            Assert.That((holdings.Value, holdings.Gain, holdings.Rows[0].Value, holdings.Rows[0].Gain), Is.EqualTo(((decimal?)null, (decimal?)null, (decimal?)null, (decimal?)null)));
        });
    }

    [Test]
    public async Task Fetch_ShowsHoldingAmounts_WhenTheSettingsDo()
    {
        var holdings = (await FetchAsync(Context(new FakeApi(), amounts: true))).Holdings!;

        Assert.Multiple(() =>
        {
            Assert.That((holdings.Value, holdings.Gain), Is.EqualTo(((decimal?)1000, (decimal?)80)));
            Assert.That((holdings.Rows[0].Value, holdings.Rows[0].Gain), Is.EqualTo(((decimal?)800, (decimal?)80)));
        });
    }

    [TestCase(HttpStatusCode.Forbidden, "This account cannot read holdings")]
    [TestCase(HttpStatusCode.NotFound, "No holdings from Swing Trade")]
    public async Task Fetch_KeepsTheTrades_WhenHoldingsAreRefused(HttpStatusCode status, string problem)
    {
        var api = new FakeApi();
        api.Replies["/api/v1/holdings"] = (status, "");

        var data = await FetchAsync(Context(api));

        Assert.Multiple(() =>
        {
            Assert.That(data.Trades, Has.Count.EqualTo(2));
            Assert.That((data.Holdings!.Problem, data.Holdings.Rows.Count), Is.EqualTo((problem, 0)));
        });
    }

    [Test]
    public async Task Fetch_KeepsATradeWhosePricesFail_AndSaysSo()
    {
        var data = await FetchAsync(Context(new FakeApi()));

        var planned = data.Trades[1];
        Assert.Multiple(() =>
        {
            Assert.That(planned.Last, Is.Null);
            Assert.That(planned.ToStopPercent, Is.Null);
            Assert.That(data.Problems, Is.EqualTo(new[] { "No prices for BBB" }));
        });
    }

    [Test]
    public async Task Amounts_AreNotSentUnlessSettingsShowThem()
    {
        var hidden = JsonSerializer.Serialize(await FetchAsync(Context(new FakeApi())), JsonSerializerOptions.Web);
        var shown = (await FetchAsync(Context(new FakeApi(), amounts: true))).Trades;

        Assert.Multiple(() =>
        {
            foreach (var name in new[] { "shares", "position", "risk", "gain" })
                Assert.That(hidden, Does.Contain($"\"{name}\":null").And.Not.Match($"\"{name}\":[0-9]"), name);
            Assert.That((shown[0].Shares, shown[0].Position, shown[0].Risk, shown[0].Gain),
                Is.EqualTo(((int?)10, (decimal?)1000, (decimal?)100, (decimal?)100)));
            Assert.That(shown[1].Gain, Is.Null, "a planned trade has no profit");
        });
    }

    [Test]
    public async Task Fetch_ShowsOnlyTheDefaultStrategysTrades()
    {
        var api = new FakeApi();
        api.Replies["/api/v1/trades?status=Open"] = (HttpStatusCode.OK, OpenTrade.Replace("\"A\"", "\"T\""));

        var data = await FetchAsync(Context(api));

        Assert.That(data.Trades.Select(t => t.Ticker), Is.EqualTo(new[] { "BBB" }));
        Assert.That(data.Series, Does.Not.ContainKey("AAA"));
    }

    [Test]
    public async Task NoTrades_AsksForNoStrategiesOrPrices()
    {
        var api = new FakeApi();
        api.Replies["/api/v1/trades?status=Open"] = (HttpStatusCode.OK, "[]");
        api.Replies["/api/v1/trades?status=Planned"] = (HttpStatusCode.OK, "[]");

        var data = await FetchAsync(Context(api));

        Assert.That(data.Trades, Is.Empty);
        Assert.That(api.Authorizations, Has.Count.EqualTo(4));
        Assert.That(data.Watchlist, Has.Count.EqualTo(1));
    }

    [Test]
    public async Task Fetch_SendsTheWatchlist_WithTheDistanceAsAPercent()
    {
        var watched = (await FetchAsync(Context(new FakeApi()))).Watchlist;

        Assert.That(watched, Is.EqualTo(new[]
        {
            new WatchlistItem("AAA", 110, 10, "Uptrend", "Watch", new DateOnly(2026, 1, 9), true)
        }));
    }

    [TestCase(null, "token", "choose a Swing Trade connection")]
    [TestCase("gone", "token", "choose a Swing Trade connection")]
    [TestCase("c1", null, "connect the account on the connection 'Swing Trade'")]
    public void Fetch_SaysWhatToSetUp(string? chosen, string? token, string message) =>
        Assert.That(async () => await FetchAsync(Context(new FakeApi(), token: token, chosen: chosen)),
            Throws.TypeOf<PluginConfigurationException>().With.Message.EqualTo(message));

    [TestCase(HttpStatusCode.Unauthorized)]
    [TestCase(HttpStatusCode.Forbidden)]
    public void Fetch_ExplainsARefusal(HttpStatusCode status)
    {
        var api = new FakeApi();
        api.Replies["/api/v1/trades?status=Open"] = (status, "");

        Assert.That(async () => await FetchAsync(Context(api)), Throws.TypeOf<PluginConfigurationException>());
    }

    [Test]
    public void Fetch_FailsWhenTheApiDoes_SoTheHostKeepsOldData()
    {
        var api = new FakeApi();
        api.Replies["/api/v1/trades?status=Open"] = (HttpStatusCode.InternalServerError, "");

        Assert.That(async () => await FetchAsync(Context(api)), Throws.TypeOf<HttpRequestException>());
    }
}
