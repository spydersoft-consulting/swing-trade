namespace Spydersoft.SwingTrade.Data.Entities;

/// <summary>A snapshot of one account. The latest one is what the account holds.</summary>
public class HoldingsImport
{
    public int Id { get; set; }
    public int AccountId { get; set; }
    public DateOnly AsOf { get; set; }
    public DateTime ImportedAt { get; set; }
    public string Source { get; set; } = string.Empty;
    public List<Position> Positions { get; set; } = [];
}
