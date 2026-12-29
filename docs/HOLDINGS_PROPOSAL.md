# Holdings: proposal

Status: proposed, not built.

## Goal

Show what you currently own in Fidelity and E\*TRADE, what it is worth and how it has done. Swing Trade today covers only planned and journaled trades.

The first version imports the brokers' downloaded files. Direct connectors can come later.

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
| `Account` | broker, name you choose, last 4 digits of the account number (optional), type (taxable, IRA, Roth, 401k, stock plan, other) |
| `HoldingsImport` | account, as-of date, imported at, source (`fidelity-positions-csv`, `fidelity-lots-csv`, `etrade-stock-plan-xlsx`), row count |
| `Position` | import, ticker, description, quantity (decimal), cost basis (optional), file price, file value, kind (security or cash) |
| `Lot` | position, date acquired, quantity, cost basis (optional), origin (vest, ESPP, purchase, dividend reinvestment, unknown) |

## Lots

- Lots are the detail behind a position. A position's quantity and cost basis are the sums of its held lots. A file without lot detail gives a position with no lots.
- Each lot shows its gain and whether it has been held more than a year. This is informational, not tax advice.
- Cost basis is shown as the broker reports it. For vested and ESPP shares that can differ from the tax basis.
- Only vested shares are held. Unvested rows in a file are skipped and listed as skipped in the preview.
- A broker may put lot detail in a different file from the positions download, such as a stock plan export. Each file type needs its own parser.

## Privacy

- Full account numbers are never stored, and the uploaded file is discarded after parsing.
- Imports are kept. The latest one per account is what you see; older ones allow a value history later and let you undo a bad upload.

## Import

1. Upload a file.
2. The app recognises the broker from its headers and shows a preview: accounts found, positions, totals, changes since the last import, and any rows it skipped with the reason.
3. You confirm. Each account in the file gets a new import. Accounts not in the file are untouched.

The as-of date and the account come from the file when it has them; otherwise you choose them on upload.

A file that does not match a known layout is rejected, not guessed at.

## E\*TRADE stock plan file

Checked against a real "By Status, expanded" download. It is XLSX, not CSV.

- Two sheets, `Sellable` and `Unvested`. Only `Sellable` is read.
- One row per lot, plus an `Overall Total` row. There are no position rows; positions are summed from lots.
- Used columns: `Symbol`, `Plan Type`, `Date Acquired`, `Sellable Qty.`, `Est. Cost Basis (per share):`, `Est. Market Value`, `Tax Status`.
- Some header names appear twice, so columns are matched by name and the first match is used.
- It has no account number and no as-of date.
- The lot values must add to the total row, or the upload is rejected.

## Fidelity positions file

Checked against a real "Portfolio Positions" CSV.

- UTF-8 with a BOM. One header row, one row per account and symbol, a blank line, then a disclaimer footer.
- Used columns: `Account number`, `Account name`, `Symbol`, `Description`, `Quantity`, `Last price`, `Current value`, `Cost basis total`, `Average cost basis`.
- It has no lots; those come from the tax lot files below.
- A money market row has a symbol ending in `**` and only a current value. It is stored as cash.
- The as-of date is in the footer line `Date downloaded`.
- The `Type` column is not the kind of security and is ignored.

## Fidelity tax lot files

Checked against two real downloads. Each covers one symbol in one account.

- Line 1 is the symbol and name, line 2 the account number and name, then a blank line, the header, one row per lot and the disclaimer footer. There is no total row.
- Used columns: `Acquired`, `Term`, `Current value`, `Quantity`, `Average cost basis`, `Cost basis total`, `Share source`, `Grant date`.
- `Share source` gives the lot's origin.
- They are optional. A lot file attaches to the position with the same account and symbol, and several files can be uploaded at once with the positions file.
- A position shows its lots only if their quantities add up to it. Otherwise the preview says they do not match and the lots are not imported.
- A newer positions file without a lot file keeps the earlier lots only if the quantity is unchanged.

## Valuation

- A position is valued at the latest stored close times quantity, if that close is not older than the file.
- A split after the file's date makes the value wrong until the next upload.
- The daily refresh also prices held tickers. Today it loads only active and benchmark instruments, so it needs a second ticker list.
- Refresh logs, which the Reader role can see, count held tickers that fail but never name them.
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

1. **HomeLens widget** (built). Ticker, day change and weight by default; dollar amounts only with the existing "show amounts" setting on.
2. **MCP tool** (built) so Claude can read holdings. Off by default: `Mcp__EnableHoldings`.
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

- Whether you have other Fidelity account types to include. The sample had one account.
- Whether you hold anything at E\*TRADE outside the stock plan. The file above covers only the plan, so that would need a second download.
- Whether any account is a 401k or holds funds without a ticker.
