using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Spydersoft.SwingTrade.Contracts.Strategies;
using Spydersoft.SwingTrade.Data;
using Spydersoft.SwingTrade.Data.Entities;
using Spydersoft.SwingTrade.Rules;

namespace Spydersoft.SwingTrade.Api.Services;

public partial class StrategyService(SwingTradeDbContext db)
{
    public async Task<List<StrategyDto>> ListAsync(CancellationToken ct = default) =>
        (await db.Strategies.AsNoTracking().OrderBy(s => s.Key).ToListAsync(ct)).Select(ToDto).ToList();

    /// <summary>The strategy with this key, or the default one when the key is blank. Null when there is none.</summary>
    public async Task<Strategy?> FindAsync(string? key, CancellationToken ct = default)
    {
        var strategies = db.Strategies.AsNoTracking();
        if (string.IsNullOrWhiteSpace(key))
            return await strategies.FirstOrDefaultAsync(s => s.IsDefault, ct);

        var wanted = Normalize(key);
        return await strategies.FirstOrDefaultAsync(s => s.Key == wanted, ct);
    }

    public async Task<ServiceResult<StrategyDto>> CreateAsync(CreateStrategyRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var key = Normalize(request.Key);
        var errors = Validate(request);
        if (!KeyPattern().IsMatch(key))
            errors.Add(nameof(request.Key), "Key is required: up to 16 letters, digits, dash or underscore.");
        if (errors.Any)
            return errors.ToResult<StrategyDto>();

        if (await db.Strategies.AnyAsync(s => s.Key == key, ct))
            return ServiceResult<StrategyDto>.Conflict($"Strategy {key} already exists.");

        var strategy = new Strategy { Key = key };
        Apply(strategy, request);
        if (request.IsDefault)
            await ClearDefaultAsync(ct);
        db.Strategies.Add(strategy);
        await db.SaveChangesAsync(ct);
        return ServiceResult<StrategyDto>.Ok(ToDto(strategy));
    }

    public async Task<ServiceResult<StrategyDto>> UpdateAsync(string key, UpdateStrategyRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var wanted = Normalize(key);
        var strategy = await db.Strategies.FirstOrDefaultAsync(s => s.Key == wanted, ct);
        if (strategy is null)
            return ServiceResult<StrategyDto>.NotFound();

        var errors = Validate(request);
        if (strategy.IsDefault && !request.IsDefault)
            errors.Add(nameof(request.IsDefault), "Make another strategy the default instead.");
        if (errors.Any)
            return errors.ToResult<StrategyDto>();

        if (request.IsDefault && !strategy.IsDefault)
            await ClearDefaultAsync(ct);
        Apply(strategy, request);
        await db.SaveChangesAsync(ct);
        return ServiceResult<StrategyDto>.Ok(ToDto(strategy));
    }

    internal static string Normalize(string? key) => (key ?? string.Empty).Trim().ToUpperInvariant();

    internal static StrategyRules RulesOf(Strategy s) => new(s.StopLookback, s.TargetLookback, s.TargetRMultiple);

    private async Task ClearDefaultAsync(CancellationToken ct)
    {
        foreach (var other in await db.Strategies.Where(s => s.IsDefault).ToListAsync(ct))
            other.IsDefault = false;
    }

    private static void Apply(Strategy s, UpdateStrategyRequest r)
    {
        s.Name = r.Name.Trim();
        s.Description = string.IsNullOrWhiteSpace(r.Description) ? null : r.Description.Trim();
        s.Active = r.Active;
        s.IsDefault = r.IsDefault;
        s.MaxOpenPositions = r.MaxOpenPositions;
        s.EnforceCash = r.EnforceCash;
        s.StartingCapital = r.StartingCapital;
        s.StopLookback = r.StopLookback;
        s.TargetLookback = r.TargetLookback;
        s.TargetRMultiple = r.TargetRMultiple;
    }

    private static ValidationErrors Validate(UpdateStrategyRequest r)
    {
        var e = new ValidationErrors();
        if (string.IsNullOrWhiteSpace(r.Name)) e.Add(nameof(r.Name), "Name is required.");
        e.MaxLength(nameof(r.Name), r.Name, 100);
        e.MaxLength(nameof(r.Description), r.Description, 500);
        if (r.IsDefault && !r.Active) e.Add(nameof(r.Active), "The default strategy must be active.");
        if (r.MaxOpenPositions < 1) e.Add(nameof(r.MaxOpenPositions), "Max open positions must be at least 1, or empty for no limit.");
        if (r.StartingCapital <= 0m) e.Add(nameof(r.StartingCapital), "Starting capital must be greater than zero.");
        e.MaxAmount(nameof(r.StartingCapital), r.StartingCapital, 9_999_999_999_999m);
        CheckLookback(e, nameof(r.StopLookback), r.StopLookback);
        if (r.TargetLookback is null == r.TargetRMultiple is null)
            e.Add(nameof(r.TargetLookback), "Give either a target lookback or a target R multiple.");
        if (r.TargetLookback is { } lookback) CheckLookback(e, nameof(r.TargetLookback), lookback);
        if (r.TargetRMultiple is <= 0m or > 100m) e.Add(nameof(r.TargetRMultiple), "Target R multiple must be above 0 and at most 100.");
        return e;
    }

    private static void CheckLookback(ValidationErrors e, string field, int value)
    {
        if (value is < SwingLevelCalculator.MinLookback or > SwingLevelCalculator.MaxLookback)
            e.Add(field, $"{field} must be {SwingLevelCalculator.MinLookback} to {SwingLevelCalculator.MaxLookback} bars.");
    }

    private static StrategyDto ToDto(Strategy s) => new(
        s.Key, s.Name, s.Description, s.Active, s.IsDefault, s.MaxOpenPositions, s.EnforceCash, s.StartingCapital,
        s.StopLookback, s.TargetLookback, s.TargetRMultiple);

    [GeneratedRegex("^[A-Z0-9_-]{1,16}$")]
    private static partial Regex KeyPattern();
}
