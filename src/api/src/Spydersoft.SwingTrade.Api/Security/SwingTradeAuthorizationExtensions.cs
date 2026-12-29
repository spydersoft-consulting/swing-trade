using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;
using Spydersoft.SwingTrade.Api.Mcp;

namespace Spydersoft.SwingTrade.Api.Security;

public static class SwingTradeAuthorizationExtensions
{
    /// <summary>
    /// Registers the Read, Write, Admin and Mcp policies. Each requires an authenticated user, the swingtrade audience,
    /// a sub claim, and a role. Admin satisfies Write, Write satisfies Read. Mcp is independent of the REST roles.
    /// Every policy but Read and Holdings also requires the full <c>swingtrade</c> scope, so a <c>swingtrade.read</c> token cannot write.
    /// McpOwner is Mcp plus the configured owner subject; it guards the /mcp route and fails closed with no owner configured.
    /// The Mcp policies also accept <c>Mcp:PublicUrl</c> as the audience (the RFC 8707 resource Claude requests); the REST policies do not.
    /// </summary>
    public static IServiceCollection AddSwingTradeAuthorization(this IServiceCollection services)
    {
        services.AddOptions();
        services.AddSingleton<IAuthorizationHandler, McpOwnerHandler>();
        services.AddSingleton<IAuthorizationHandler, McpAudienceHandler>();
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .PostConfigure<IOptions<McpOptions>>((jwt, mcp) =>
            {
                if (mcp.Value.PublicUrl is { Length: > 0 } resource)
                    jwt.TokenValidationParameters.ValidAudiences = [SwingTradeAuth.Audience, resource];
            });
        services.AddSingleton<IAuthorizationMiddlewareResultHandler, LoggingAuthorizationResultHandler>();
        return services.AddAuthorizationBuilder()
            .AddPolicy(SwingTradeAuth.Policies.Read, p => Build(p, SwingTradeAuth.Roles.Reader, SwingTradeAuth.Roles.Trader, SwingTradeAuth.Roles.Admin))
            .AddPolicy(SwingTradeAuth.Policies.Holdings, p => Build(p, SwingTradeAuth.Roles.Trader, SwingTradeAuth.Roles.Admin))
            .AddPolicy(SwingTradeAuth.Policies.Write, p => BuildFull(p, SwingTradeAuth.Roles.Trader, SwingTradeAuth.Roles.Admin))
            .AddPolicy(SwingTradeAuth.Policies.Admin, p => BuildFull(p, SwingTradeAuth.Roles.Admin))
            .AddPolicy(SwingTradeAuth.Policies.Mcp, p => BuildFull(p, mcpAudience: true, SwingTradeAuth.Roles.Mcp))
            .AddPolicy(SwingTradeAuth.Policies.McpWrite, p => BuildFull(p, mcpAudience: true, SwingTradeAuth.Roles.Trader, SwingTradeAuth.Roles.Admin))
            .AddPolicy(SwingTradeAuth.Policies.McpOwner, p =>
            {
                BuildFull(p, mcpAudience: true, SwingTradeAuth.Roles.Mcp);
                p.AddRequirements(new McpOwnerRequirement());
            })
            .Services;
    }

    /// <summary>
    /// Apply to JwtBearerOptions: no claim-type remapping, roles read from the "role" claim, and the /mcp 401 challenge
    /// carries the RFC 9728 <c>resource_metadata</c> pointer. Tokens are read from the Authorization header only, never the query string.
    /// </summary>
    public static void ApplySwingTradeTokenValidation(this JwtBearerOptions options)
    {
        options.MapInboundClaims = false;
        options.TokenValidationParameters.RoleClaimType = SwingTradeAuth.RoleClaimType;
        options.TokenValidationParameters.NameClaimType = SwingTradeAuth.SubjectClaimType;
        options.TokenValidationParameters.ValidateAudience = true;
        options.TokenValidationParameters.ValidAudiences = [SwingTradeAuth.Audience];
        options.Events = new JwtBearerEvents { OnChallenge = McpChallenge };
    }

    private static Task McpChallenge(JwtBearerChallengeContext context)
    {
        var request = context.HttpContext.Request;
        if (!request.Path.StartsWithSegments(McpOptions.McpPath, StringComparison.OrdinalIgnoreCase))
            return Task.CompletedTask;

        var metadata = context.HttpContext.RequestServices.GetRequiredService<IOptions<McpOptions>>().Value.MetadataUrl;
        context.HandleResponse();
        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        var challenge = metadata is null ? "Bearer" : $"Bearer resource_metadata=\"{metadata}\"";
        if (context.AuthenticateFailure is not null)
            challenge += ", error=\"invalid_token\"";
        context.Response.Headers.WWWAuthenticate = challenge;
        return Task.CompletedTask;
    }

    private static void Build(AuthorizationPolicyBuilder policy, params string[] roles) => Build(policy, false, roles);

    private static void Build(AuthorizationPolicyBuilder policy, bool mcpAudience, params string[] roles)
    {
        policy.RequireAuthenticatedUser();
        if (mcpAudience)
            policy.AddRequirements(new McpAudienceRequirement());
        else
            policy.RequireAssertion(ctx => ctx.User.HasClaim(c => c.Type == SwingTradeAuth.AudienceClaimType && c.Value == SwingTradeAuth.Audience));
        policy.RequireClaim(SwingTradeAuth.SubjectClaimType)
            .RequireAssertion(ctx => ctx.User.Claims.Any(c => c.Type == SwingTradeAuth.RoleClaimType && roles.Contains(c.Value)));
    }

    private static void BuildFull(AuthorizationPolicyBuilder policy, params string[] roles) => BuildFull(policy, false, roles);

    private static void BuildFull(AuthorizationPolicyBuilder policy, bool mcpAudience, params string[] roles)
    {
        Build(policy, mcpAudience, roles);
        policy.RequireAssertion(ctx => ctx.User.HasFullScope());
    }

    /// <summary>The scope claim arrives as one claim per scope, or as one space-separated string.</summary>
    public static bool HasFullScope(this ClaimsPrincipal user) =>
        user.FindAll(SwingTradeAuth.ScopeClaimType)
            .SelectMany(c => c.Value.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            .Contains(SwingTradeAuth.Scopes.Full, StringComparer.Ordinal);
}

public sealed class McpAudienceRequirement : IAuthorizationRequirement;

/// <summary>Allows the swingtrade audience or the configured MCP public URL.</summary>
public sealed class McpAudienceHandler(IOptions<McpOptions> options) : AuthorizationHandler<McpAudienceRequirement>
{
    protected override Task HandleRequirementAsync(AuthorizationHandlerContext context, McpAudienceRequirement requirement)
    {
        var resource = options.Value.PublicUrl;
        if (context.User.HasClaim(c => c.Type == SwingTradeAuth.AudienceClaimType
                && (c.Value == SwingTradeAuth.Audience || (!string.IsNullOrEmpty(resource) && c.Value == resource))))
            context.Succeed(requirement);
        return Task.CompletedTask;
    }
}

public sealed class McpOwnerRequirement : IAuthorizationRequirement;

/// <summary>Allows only the configured owner subject. With none configured nobody passes (fail closed).</summary>
public sealed class McpOwnerHandler(IOptions<McpOptions> options) : AuthorizationHandler<McpOwnerRequirement>
{
    protected override Task HandleRequirementAsync(AuthorizationHandlerContext context, McpOwnerRequirement requirement)
    {
        var owner = options.Value.OwnerSubject;
        var sub = context.User.FindFirst(SwingTradeAuth.SubjectClaimType)?.Value;
        if (!string.IsNullOrWhiteSpace(owner) && string.Equals(sub, owner, StringComparison.Ordinal))
            context.Succeed(requirement);
        return Task.CompletedTask;
    }
}
