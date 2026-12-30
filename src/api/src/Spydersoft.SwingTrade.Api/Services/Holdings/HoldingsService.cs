using Microsoft.EntityFrameworkCore;
using Spydersoft.SwingTrade.Api.Refresh;
using Spydersoft.SwingTrade.Contracts.Holdings;
using Spydersoft.SwingTrade.Data;
using Spydersoft.SwingTrade.Data.Entities;

namespace Spydersoft.SwingTrade.Api.Services.Holdings;

public class HoldingsService(SwingTradeDbContext db, MarketCalendar calendar, TimeProvider time)
{
    private const int MaxFiles = 20;
    private const int MaxFileBytes = 1024 * 1024;
    private const string DefaultETradeName = "E*TRADE stock plan";
    private const string DefaultEmployeePlanName = "Employee stock plan";

    private sealed record Planned(HoldingAccount Account, HoldingsImport Import, HoldingsImport? Previous);

    private sealed record Plan(List<Planned> Accounts, List<string> Warnings);

    private sealed record Close(DateOnly Date, decimal Price, decimal? Previous);

    public async Task<HoldingsDto> GetAsync(CancellationToken ct = default)
    {
        var accounts = await db.HoldingAccounts.AsNoTracking().OrderBy(a => a.Broker).ThenBy(a => a.Name).ToListAsync(ct);
        var result = new List<HoldingAccountDto>();
        var all = new List<PositionDto>();
        var closes = new Dictionary<string, Close>();

        foreach (var account in accounts)
        {
            if (await LatestAsync(account.Id, ct) is not { } import) continue;

            await AddClosesAsync(closes, import, ct);
            var positions = ToDtos(import, closes);
            all.AddRange(positions);
            result.Add(new HoldingAccountDto(account.Id, account.Broker, account.Name, account.Last4, account.Type,
                import.Id, import.AsOf, Totals(positions), positions));
        }

        return new HoldingsDto(Totals(all), result);
    }

    public async Task<ServiceResult<HoldingsImportPreviewDto>> PreviewAsync(HoldingsImportRequest request, CancellationToken ct = default)
    {
        var plan = await PlanAsync(request, ct);
        if (!plan.IsOk) return ServiceResult<HoldingsImportPreviewDto>.Invalid(plan.Errors);

        var accounts = plan.Value!.Accounts.Select(p =>
        {
            var positions = ToDtos(p.Import, []);
            var before = p.Previous?.Positions.ToDictionary(x => x.Ticker) ?? [];
            return new AccountPreviewDto(
                p.Account.Id == 0 ? null : p.Account.Id, p.Account.Broker, p.Account.Name, p.Account.Last4, p.Import.AsOf,
                Totals(positions), positions,
                positions.Where(x => !before.ContainsKey(x.Ticker)).Select(x => x.Ticker).ToList(),
                before.Keys.Except(positions.Select(x => x.Ticker)).Order().ToList(),
                positions.Where(x => before.TryGetValue(x.Ticker, out var old) && old.Quantity != x.Quantity).Select(x => x.Ticker).ToList());
        }).ToList();

        return ServiceResult<HoldingsImportPreviewDto>.Ok(new HoldingsImportPreviewDto(accounts, plan.Value.Warnings));
    }

    public async Task<ServiceResult<HoldingsDto>> ImportAsync(HoldingsImportRequest request, CancellationToken ct = default)
    {
        var plan = await PlanAsync(request, ct);
        if (!plan.IsOk) return ServiceResult<HoldingsDto>.Invalid(plan.Errors);

        foreach (var (account, import, _) in plan.Value!.Accounts)
        {
            account.Imports.Add(import);
            if (account.Id == 0) db.HoldingAccounts.Add(account);
            else db.HoldingsImports.Add(import);
        }

        await db.SaveChangesAsync(ct);
        return ServiceResult<HoldingsDto>.Ok(await GetAsync(ct));
    }

    /// <summary>Undoes an upload. An account with no upload left is removed.</summary>
    public async Task<ServiceResult<HoldingsDto>> DeleteImportAsync(int id, CancellationToken ct = default)
    {
        var import = await db.HoldingsImports.Include(i => i.Positions).ThenInclude(p => p.Lots).FirstOrDefaultAsync(i => i.Id == id, ct);
        if (import is null) return ServiceResult<HoldingsDto>.NotFound();

        db.HoldingsImports.Remove(import);
        if (!await db.HoldingsImports.AnyAsync(i => i.AccountId == import.AccountId && i.Id != id, ct))
            db.HoldingAccounts.Remove(await db.HoldingAccounts.FirstAsync(a => a.Id == import.AccountId, ct));

        await db.SaveChangesAsync(ct);
        return ServiceResult<HoldingsDto>.Ok(await GetAsync(ct));
    }

    public async Task<ServiceResult<HoldingsDto>> UpdateAccountAsync(int id, UpdateHoldingAccountRequest request, CancellationToken ct = default)
    {
        var account = await db.HoldingAccounts.FirstOrDefaultAsync(a => a.Id == id, ct);
        if (account is null) return ServiceResult<HoldingsDto>.NotFound();

        var errors = new ValidationErrors();
        if (string.IsNullOrWhiteSpace(request.Name)) errors.Add(nameof(request.Name), "Name is required.");
        errors.MaxLength(nameof(request.Name), request.Name, 100);
        if (!Enum.IsDefined(request.Type)) errors.Add(nameof(request.Type), "Unknown account type.");
        if (errors.Any) return errors.ToResult<HoldingsDto>();

        account.Name = request.Name.Trim();
        account.Type = request.Type;
        await db.SaveChangesAsync(ct);
        return ServiceResult<HoldingsDto>.Ok(await GetAsync(ct));
    }

    /// <summary>Parses an upload and builds what it would save, without saving.</summary>
    private async Task<ServiceResult<Plan>> PlanAsync(HoldingsImportRequest request, CancellationToken ct)
    {
        var errors = new ValidationErrors();
        errors.MaxLength(nameof(request.NewAccountName), request.NewAccountName, 100);
        if (request.Files is not { Count: > 0 and <= MaxFiles })
            errors.Add(nameof(request.Files), $"Upload between 1 and {MaxFiles} files.");
        if (errors.Any) return errors.ToResult<Plan>();

        var upload = Parse(request.Files, request.Symbol, errors);
        if (errors.Any) return errors.ToResult<Plan>();

        var existing = await db.HoldingAccounts.ToListAsync(ct);
        var planned = new List<Planned>();
        var usedLotFiles = new HashSet<ParsedLotFile>(ReferenceEqualityComparer.Instance);

        foreach (var parsed in upload.Accounts)
        {
            var account = Match(parsed, existing, request, errors);
            if (account is null) continue;

            if (account.Id != 0 && planned.Any(p => p.Account.Id == account.Id))
                errors.Add(nameof(request.Files), $"Two files describe the account {account.Name}.");
            else
                planned.Add(await PlanAccountAsync(account, parsed, request.AsOf, upload, usedLotFiles, ct));
        }

        foreach (var file in upload.LotFiles.Where(f => !usedLotFiles.Contains(f)))
            upload.Warnings.Add($"{file.FileName}: no {file.Ticker} position in an account ending {file.Last4}, so it was not imported.");

        return errors.Any ? errors.ToResult<Plan>() : ServiceResult<Plan>.Ok(new Plan(planned, upload.Warnings));
    }

    private static ParsedUpload Parse(List<HoldingsFile> files, string? symbol, ValidationErrors errors)
    {
        const string field = nameof(HoldingsImportRequest.Files);
        var upload = new ParsedUpload();
        foreach (var file in files)
        {
            var name = Path.GetFileName(file.Name ?? string.Empty);
            if (file.Content is not { Length: > 0 and <= MaxFileBytes })
            {
                errors.Add(field, $"{name}: the file is empty or larger than 1 MB.");
                continue;
            }

            try
            {
                HoldingsFileParser.Parse(name, file.Content, symbol, upload);
            }
            catch (HoldingsFileException e)
            {
                errors.Add(field, $"{name}: {e.Message}");
            }
        }

        if (!errors.Any && upload.Accounts.Count == 0)
            errors.Add(field, "Upload tax lot files together with the positions file.");
        if (upload.Accounts.GroupBy(a => (a.Broker, a.Last4, a.Name)).Any(g => g.Count() > 1))
            errors.Add(field, "Two files describe the same account.");
        return upload;
    }

    private async Task<Planned> PlanAccountAsync(
        HoldingAccount account, ParsedAccount parsed, DateOnly? asOf, ParsedUpload upload, HashSet<ParsedLotFile> usedLotFiles,
        CancellationToken ct)
    {
        var previous = account.Id == 0 ? null : await LatestAsync(account.Id, ct);
        var import = BuildImport(account, parsed, asOf);
        AttachLots(account, import, previous, upload, usedLotFiles);

        if (previous is not null && import.AsOf < previous.AsOf)
            upload.Warnings.Add($"{account.Name}: this file is older ({import.AsOf:yyyy-MM-dd}) than the current one ({previous.AsOf:yyyy-MM-dd}).");

        return new Planned(account, import, previous);
    }

    private HoldingsImport BuildImport(HoldingAccount account, ParsedAccount parsed, DateOnly? asOf) => new()
    {
        AccountId = account.Id,
        AsOf = parsed.AsOf ?? asOf ?? calendar.TodayNewYork,
        ImportedAt = time.GetUtcNow().UtcDateTime,
        Source = parsed.Source,
        Positions = parsed.Positions.Select(p => new Position
        {
            Ticker = p.Ticker,
            Description = p.Description,
            Kind = p.Kind,
            Quantity = p.Quantity,
            CostBasis = p.CostBasis,
            FilePrice = p.Price,
            FileValue = p.Value,
            Lots = p.Lots.Select(ToEntity).ToList()
        }).ToList()
    };

    /// <summary>Lots from an uploaded lot file, or else the previous ones while the quantity is unchanged.</summary>
    private static void AttachLots(
        HoldingAccount account, HoldingsImport import, HoldingsImport? previous, ParsedUpload upload, HashSet<ParsedLotFile> used)
    {
        foreach (var position in import.Positions.Where(p => p.Lots.Count == 0 && p.Kind == PositionKind.Security))
        {
            var file = upload.LotFiles.FirstOrDefault(f => f.Last4 == account.Last4 && f.Ticker == position.Ticker);
            if (file is null)
            {
                var old = previous?.Positions.FirstOrDefault(p => p.Ticker == position.Ticker);
                if (old is not null && old.Quantity == position.Quantity)
                    position.Lots = old.Lots.Select(l => ToEntity(new ParsedLot(l.Acquired, l.Quantity, l.CostBasis, l.Origin, l.GrantDate))).ToList();
                continue;
            }

            used.Add(file);
            if (Math.Abs(file.Lots.Sum(l => l.Quantity) - position.Quantity!.Value) < 0.001m)
                position.Lots = file.Lots.Select(ToEntity).ToList();
            else
                upload.Warnings.Add($"{file.FileName}: the lots do not add up to the {position.Ticker} quantity, so they were not imported.");
        }
    }

    private static HoldingAccount? Match(ParsedAccount parsed, List<HoldingAccount> existing, HoldingsImportRequest request, ValidationErrors errors)
    {
        var sameBroker = existing.Where(a => a.Broker == parsed.Broker).ToList();

        if (parsed.Last4 is not null)
        {
            var named = sameBroker.Where(a => a.Last4 == parsed.Last4).ToList();
            return named.Count == 1 ? named[0]
                : named.FirstOrDefault(a => a.Name == parsed.Name) ?? NewAccount(parsed, parsed.Name ?? parsed.Last4);
        }

        if (request.AccountId is { } id)
        {
            var chosen = sameBroker.FirstOrDefault(a => a.Id == id);
            if (chosen is null) errors.Add(nameof(request.AccountId), "No such account for this broker.");
            return chosen;
        }

        if (!string.IsNullOrWhiteSpace(request.NewAccountName))
            return NewAccount(parsed, request.NewAccountName.Trim());

        if (sameBroker.Count > 1)
            errors.Add(nameof(request.AccountId), "Choose which account this file is for.");
        if (sameBroker.Count > 0) return sameBroker[0];
        return NewAccount(parsed, parsed.Broker == Broker.ETrade ? DefaultETradeName : DefaultEmployeePlanName);
    }

    private static HoldingAccount NewAccount(ParsedAccount parsed, string name) => new()
    {
        Broker = parsed.Broker,
        Name = name.Length > 100 ? name[..100] : name,
        Last4 = parsed.Last4,
        Type = parsed.Broker == Broker.Fidelity ? HoldingAccountType.Taxable : HoldingAccountType.StockPlan
    };

    private Task<HoldingsImport?> LatestAsync(int accountId, CancellationToken ct) =>
        db.HoldingsImports.AsNoTracking()
            .Include(i => i.Positions).ThenInclude(p => p.Lots)
            .Where(i => i.AccountId == accountId)
            .OrderByDescending(i => i.ImportedAt).ThenByDescending(i => i.Id)
            .FirstOrDefaultAsync(ct);

    private static Lot ToEntity(ParsedLot lot) => new()
    {
        Acquired = lot.Acquired,
        Quantity = lot.Quantity,
        CostBasis = lot.CostBasis,
        Origin = lot.Origin,
        GrantDate = lot.GrantDate
    };

    private async Task AddClosesAsync(Dictionary<string, Close> closes, HoldingsImport import, CancellationToken ct)
    {
        foreach (var ticker in import.Positions.Where(p => p.Kind == PositionKind.Security).Select(p => p.Ticker))
        {
            if (closes.ContainsKey(ticker)) continue;

            var latest = await db.PriceBars.AsNoTracking()
                .Where(b => b.Ticker == ticker)
                .OrderByDescending(b => b.Date)
                .Take(2)
                .Select(b => new { b.Date, b.Close })
                .ToListAsync(ct);
            if (latest.Count > 0)
                closes[ticker] = new Close(latest[0].Date, latest[0].Close, latest.Count > 1 ? latest[1].Close : null);
        }
    }

    private List<PositionDto> ToDtos(HoldingsImport import, Dictionary<string, Close> closes)
    {
        var today = calendar.TodayNewYork;
        return import.Positions.Select(p =>
        {
            // A close older than the file is staler than the file's own value.
            var close = p.Kind == PositionKind.Security && p.Quantity is not null
                        && closes.TryGetValue(p.Ticker, out var stored) && stored.Date >= import.AsOf
                ? stored
                : null;
            var total = close is null ? p.FileValue : Math.Round(close.Price * p.Quantity!.Value, 2);

            var lots = p.Lots.OrderBy(l => l.Acquired).Select(l =>
            {
                decimal? value = p.Quantity is > 0 ? Math.Round(total * l.Quantity / p.Quantity.Value, 2) : null;
                return new LotDto(l.Acquired, l.Quantity, l.CostBasis, l.Origin, l.GrantDate,
                    l.Acquired.AddYears(1) < today ? HoldingTerm.Long : HoldingTerm.Short,
                    value, value - l.CostBasis);
            }).ToList();

            return new PositionDto(p.Ticker, p.Description, p.Kind, p.Quantity, close?.Price ?? p.FilePrice, total,
                p.CostBasis, total - p.CostBasis, close?.Date ?? import.AsOf, close is not null, DayChange(close), lots);
        }).OrderByDescending(p => p.Value).ThenBy(p => p.Ticker).ToList();
    }

    private static decimal? DayChange(Close? close) =>
        close?.Previous is > 0 ? Math.Round((close.Price / close.Previous.Value - 1) * 100, 2) : null;

    private static HoldingsTotals Totals(List<PositionDto> positions)
    {
        var securities = positions.Where(p => p.Kind == PositionKind.Security).ToList();
        var withBasis = securities.Where(p => p.CostBasis is not null).ToList();
        return new HoldingsTotals(positions.Sum(p => p.Value), withBasis.Sum(p => p.CostBasis!.Value),
            withBasis.Sum(p => p.Gain!.Value), securities.Count - withBasis.Count);
    }
}
