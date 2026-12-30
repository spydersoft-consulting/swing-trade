namespace Spydersoft.SwingTrade.Contracts.Holdings;

public enum Broker
{
    Fidelity,
    ETrade,
    EmployeePlan
}

public enum HoldingAccountType
{
    Taxable,
    Ira,
    Roth,
    Retirement401k,
    StockPlan,
    Other
}

public enum PositionKind
{
    Security,
    Cash
}

public enum LotOrigin
{
    Unknown,
    Vest,
    Espp,
    Purchase,
    DividendReinvestment
}

public enum HoldingTerm
{
    Short,
    Long
}
