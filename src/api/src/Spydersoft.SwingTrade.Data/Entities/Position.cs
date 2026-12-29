using Spydersoft.SwingTrade.Contracts.Holdings;

namespace Spydersoft.SwingTrade.Data.Entities;

public class Position
{
    public int Id { get; set; }
    public int ImportId { get; set; }
    public string Ticker { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public PositionKind Kind { get; set; }
    public decimal? Quantity { get; set; }
    public decimal? CostBasis { get; set; }
    public decimal? FilePrice { get; set; }
    public decimal FileValue { get; set; }
    public List<Lot> Lots { get; set; } = [];
}
