# Holdings: proposal

Status: proposed, not built.

## Goal

Show what you currently own in Fidelity and E\*TRADE, what it is worth and how it has done. Swing Trade today covers only planned and journaled trades.

The first version imports the brokers' CSV downloads. Direct connectors can come later.

## Scope change

The [build plan](BUILD_PLAN.md) puts brokerage credentials, the E\*TRADE API and individual stocks out of scope. CSV import needs no credentials. It does bring in whatever you hold, including individual stocks and funds, so the last exclusion no longer applies to holdings. It still applies to trades and the watchlist.

## Rules

- Holdings are separate from trades. They have no stop or target.
- They do not count toward position sizing, the open-position limit, account value, the dashboard or the tax set-aside.
- Holding a ticker does not put it on the watchlist.
- The app never suggests buying or selling a holding.

## Data

| Entity | Fields |
|---|---|
| `Account` | broker, name you choose, last 4 digits of the account number, type (taxable, IRA, Roth, 401k, other) |
| `HoldingsImport` | account, as-of date, imported at, source (`fidelity-csv`, `etrade-csv`), row count |
| `Position` | import, ticker, description, quantity (decimal), cost basis (optional), file price, file value, kind (security or cash) |
| `Lot` | position, date acquired, quantity, cost basis (optional), origin (vest, ESPP, purchase, dividend reinvestment, unknown), status (held or unvested), vest date |

## Lots

- Lots are the detail behind a position. A position's quantity and cost basis are the sums of its held lots. A file without lot detail gives a position with no lots.
- Each lot shows its gain and whether it has been held more than a year. This is informational, not tax advice.
- Cost basis is shown as the broker reports it. For vested and ESPP shares that can differ from the tax basis.
- Unvested shares are listed separately and left out of value and gain totals.
- A broker may put lot detail in a different file from the positions download, such as a stock plan export. Each file type needs its own parser.

## Privacy

- Full account numbers are never stored, and the uploaded file is discarded after parsing.
- Imports are kept. The latest one per account is what you see; older ones allow a value history later and let you undo a bad upload.

## Import

1. Upload a file.
2. The app recognises the broker from its headers and shows a preview: accounts found, positions, totals, changes since the last import, and any rows it skipped with the reason.
3. You confirm. Each account in the file gets a new import. Accounts not in the file are untouched.

The as-of date comes from the file when it has one; otherwise you enter it.

A file that does not match a known layout is rejected, not guessed at.

## Valuation

- A position is valued at the latest stored close times quantity.
- The daily refresh also prices held tickers. Today it loads only active and benchmark instruments, so it needs a second ticker list.
- A ticker the data providers cannot price (some mutual funds and 401k funds) uses the file's value and is marked with its date.
- Every figure shows its as-of date. Quantities older than 45 days are flagged.
- Gain or loss appears only where the file gives a cost basis, and totals say how many positions lack one.

## API

| Route | Access |
|---|---|
| `GET /api/v1/holdings` (by account, with totals) | read |
| `POST /api/v1/holdings/imports/preview` | write |
| `POST /api/v1/holdings/imports` | write |
| `DELETE /api/v1/holdings/imports/{id}` | write |
| `PUT /api/v1/holdings/accounts/{id}` (name, type) | write |

Reading holdings requires the Trader or Admin role, unlike trades, which the Reader role can also see.

## Screens

A **Holdings** page: total value and gain, one section per account, positions that expand into their lots, an upload button with the preview step.

## Later, each on its own

1. **HomeLens widget.** Ticker, day change and weight by default; dollar amounts only with the existing "show amounts" setting on.
2. **MCP tool** so Claude can read holdings. Off by default.
3. **Connectors.** CSV parsers and connectors both produce the same list of accounts and positions, so a connector replaces only the upload step.

| Connector | Covers | Cost to you |
|---|---|---|
| SnapTrade | Fidelity (read-only) and E\*TRADE | A new account with a third party that can read your holdings |
| E\*TRADE API | E\*TRADE | A sign-in every day |

## Milestones

1. Data model, parsers, import and read endpoints, with tests on made-up files.
2. Holdings page.
3. Valuation from the daily refresh.

## Needed from you

- One download from each broker that shows lot detail (for stock plan shares, the expanded holdings export), to build the parsers from. I have not confirmed either broker's layout, or that both offer lots as a file (it may be XLSX, not CSV). Replace the account numbers, quantities and amounts with made-up values, keep the headers, footer text and row types, and do not commit the originals.
- Whether unvested shares should appear at all.
- Whether any account is a 401k or holds funds without a ticker.
- Whether the Reader role should see holdings.
