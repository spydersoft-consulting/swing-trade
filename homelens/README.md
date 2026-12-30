# Swing Trade for HomeLens

A [HomeLens](https://github.com/spydersoft-consulting/homelens) plugin showing the default strategy's planned and open trades, and the holdings, in Swing Trade.

| Widget | Shows | Options |
| --- | --- | --- |
| `trades` | Each trade's last close, entry, stop and target. Tapping one opens its chart | **Show**: all, open or planned |
| `trade-chart` | One trade's closes with MA20, MA50 and its levels | **Ticker**: empty shows the first open trade |
| `holdings` | Each symbol held, its price, weight and the day's change. Needs the Trader or Admin role | |
| `watchlist` | Each watched ticker's signal, trend, last close and distance from MA20, pullback candidates first | |

Prices are Swing Trade's **end-of-day closes**, not live quotes. Shares, position size, risk, profit and holding values leave the server only with **Show amounts** on, and every screen can then read them. Held symbols and their weights are sent whether or not the `holdings` widget is placed.

## Install

Needs a HomeLens with the **OpenID Connect sign-in** connection type, and a Swing Trade API that knows the `swingtrade.read` scope.

1. Create the scope and client on the identity server: [read-only scope and the HomeLens client](../docs/IDENTITY_SETUP.md#read-only-scope-and-the-homelens-client).
2. In HomeLens, on **Plugins**, install `Spydersoft.SwingTrade.HomeLens` from the feed `https://nuget.pkg.github.com/spydersoft-consulting/index.json`, or upload the zip or nupkg; then restart.
3. On **Connections**, add an **OpenID Connect sign-in** connection, save, and click **Connect account**.

| Field | Value |
| --- | --- |
| Address | In the same cluster, the API's service: `http://<release>-api.<namespace>`. Outside it, `https://swingtrade-api.mattgerega.com` |
| Authority | `https://auth.mattgerega.com` |
| Client ID, secret | Of the client from step 1 |

4. In the plugin's settings, choose the connection.

> Not the UI host: its `/api/v1` goes through the BFF, which wants its own session cookie. The `swingtrade-api` host exists only with the chart's [`api-rest` route](../charts/swing-trade/README.md) enabled; it allows `GET` only.

## Build

```powershell
./build.ps1
```

This runs the tests and writes `swing-trade-homelens.zip` and a `.nupkg` to `../artifacts/`. It needs PowerShell 7, a .NET 10 or later SDK, Node, and a clone of HomeLens beside this repository (or `-HomeLensRepo`).

The clone is there because `Spydersoft.HomeLens.Plugins.Abstractions` and `@spydersoft/homelens-sdk` are not published yet. Once they are: remove the packing and copying in `build.ps1` and the local feed in `nuget.config`, set both versions, and drop the HomeLens checkout from the pipeline.

The `homelens_plugin` stage of `.devops/pipeline-ci.yml` runs the same script and, from `main` and tags, pushes the nupkg to GitHub Packages with the build's version.

To work on the widgets alone, run `build.ps1` once, then `corepack yarn dev` in `web/`; the harness draws them with made-up trades.
