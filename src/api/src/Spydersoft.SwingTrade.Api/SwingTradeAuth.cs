namespace Spydersoft.SwingTrade.Api;

/// <summary>Single source of truth for the audience, role names, and policy names. Shown read-only in Settings.</summary>
public static class SwingTradeAuth
{
    public const string Audience = "swingtrade";
    public const string RoleClaimType = "role";
    public const string SubjectClaimType = "sub";
    public const string AudienceClaimType = "aud";
    public const string ScopeClaimType = "scope";

    public static class Scopes
    {
        /// <summary>Everything the caller's roles allow. Needed for every policy but <see cref="Policies.Read"/>.</summary>
        public const string Full = "swingtrade";
        /// <summary>Read only, whatever roles the user has: for clients such as a dashboard.</summary>
        public const string Read = "swingtrade.read";
    }

    public static class Roles
    {
        public const string Reader = "swingtrade.reader";
        public const string Trader = "swingtrade.trader";
        public const string Admin = "swingtrade.admin";
        public const string Mcp = "swingtrade.mcp";
    }

    public static class Policies
    {
        public const string Read = "Read";
        /// <summary>Trader or admin, read-only scope included: holdings are not shown to the Reader role.</summary>
        public const string Holdings = "Holdings";
        public const string Write = "Write";
        public const string Admin = "Admin";
        public const string Mcp = "Mcp";
        /// <summary>Trader or admin, with the swingtrade audience or the MCP resource URL. Applied to the MCP write tools and get_holdings.</summary>
        public const string McpWrite = "McpWrite";
        /// <summary>The Mcp role plus the configured owner subject. Applied to the /mcp route.</summary>
        public const string McpOwner = "McpOwner";
    }
}
