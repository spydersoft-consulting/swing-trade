using Spydersoft.SwingTrade.Contracts.Holdings;

namespace Spydersoft.SwingTrade.Data.Entities;

public class Lot
{
    public int Id { get; set; }
    public int PositionId { get; set; }
    public DateOnly Acquired { get; set; }
    public decimal Quantity { get; set; }
    public decimal? CostBasis { get; set; }
    public LotOrigin Origin { get; set; }
    public DateOnly? GrantDate { get; set; }
}
