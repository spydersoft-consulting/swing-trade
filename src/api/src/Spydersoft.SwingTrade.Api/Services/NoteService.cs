using Microsoft.EntityFrameworkCore;
using Spydersoft.SwingTrade.Contracts.Notes;
using Spydersoft.SwingTrade.Data;
using Spydersoft.SwingTrade.Data.Entities;

namespace Spydersoft.SwingTrade.Api.Services;

public class NoteService(SwingTradeDbContext db, StrategyService strategies)
{
    public async Task<List<NoteDto>> ListAsync(NoteListQuery query, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        var notes = db.JournalNotes.AsNoTracking().AsQueryable();
        if (query.From is { } from) notes = notes.Where(n => n.Date >= from);
        if (query.To is { } to) notes = notes.Where(n => n.Date <= to);
        if (query.Kind is { } kind) notes = notes.Where(n => n.Kind == kind);
        if (!string.IsNullOrWhiteSpace(query.Ticker))
        {
            var ticker = InstrumentService.Normalize(query.Ticker);
            notes = notes.Where(n => n.Ticker == ticker);
        }

        var keys = await db.Strategies.AsNoTracking().ToDictionaryAsync(s => s.Id, s => s.Key, ct);
        if (!string.IsNullOrWhiteSpace(query.Strategy))
        {
            var wanted = StrategyService.Normalize(query.Strategy);
            var id = keys.Where(k => k.Value == wanted).Select(k => (int?)k.Key).FirstOrDefault() ?? -1;
            notes = notes.Where(n => n.StrategyId == id);
        }

        var rows = await notes.OrderByDescending(n => n.Date).ThenByDescending(n => n.Id).ToListAsync(ct);
        return rows.Select(n => ToDto(n, n.StrategyId is { } s ? keys.GetValueOrDefault(s) : null)).ToList();
    }

    public async Task<ServiceResult<NoteDto>> CreateAsync(CreateNoteRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var errors = new ValidationErrors();
        if (request.Date == default) errors.Add(nameof(request.Date), "Date is required.");
        if (string.IsNullOrWhiteSpace(request.Text)) errors.Add(nameof(request.Text), "Text is required.");
        errors.MaxLength(nameof(request.Text), request.Text, 4000);
        errors.MaxLength(nameof(request.Ticker), request.Ticker, 16);
        if (!Enum.IsDefined(request.Kind)) errors.Add(nameof(request.Kind), "Unknown note kind.");
        var strategy = await strategies.FindAsync(request.Strategy, ct);
        if (strategy is null && !string.IsNullOrWhiteSpace(request.Strategy))
            errors.Add(nameof(request.Strategy), $"Unknown strategy {request.Strategy.Trim()}.");
        if (errors.Any)
            return errors.ToResult<NoteDto>();

        var note = new JournalNote
        {
            Date = request.Date,
            StrategyId = strategy?.Id,
            Ticker = string.IsNullOrWhiteSpace(request.Ticker) ? null : InstrumentService.Normalize(request.Ticker),
            Kind = request.Kind,
            Text = request.Text.Trim()
        };
        db.JournalNotes.Add(note);
        await db.SaveChangesAsync(ct);

        return ServiceResult<NoteDto>.Ok(ToDto(note, strategy?.Key));
    }

    private static NoteDto ToDto(JournalNote n, string? strategy) => new(n.Id, n.Date, n.Ticker, n.Kind, n.Text, strategy);
}
