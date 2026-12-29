namespace Spydersoft.SwingTrade.Contracts.Sizer;

public class SizerRequest
{
    /// <summary>Optional. Echoed back; must be a known instrument when given.</summary>
    public string? Ticker { get; set; }
    public decimal Entry { get; set; }

    /// <summary>Omit to use the strategy's stop rule (needs a ticker).</summary>
    public decimal? Stop { get; set; }

    /// <summary>Omit to use the strategy's target rule (needs a ticker).</summary>
    public decimal? Target { get; set; }

    /// <summary>Strategy key; omitted means the default strategy.</summary>
    public string? Strategy { get; set; }
}
