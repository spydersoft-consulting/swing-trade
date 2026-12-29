using Spydersoft.SwingTrade.Contracts.Holdings;

namespace Spydersoft.SwingTrade.Data.Entities;

public class HoldingAccount
{
    public int Id { get; set; }
    public Broker Broker { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Last4 { get; set; }
    public HoldingAccountType Type { get; set; }
    public List<HoldingsImport> Imports { get; set; } = [];
}
