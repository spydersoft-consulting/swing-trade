using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Spydersoft.SwingTrade.Api.Services;
using Spydersoft.SwingTrade.Contracts.Dashboard;
using Spydersoft.SwingTrade.Contracts.Strategies;

namespace Spydersoft.SwingTrade.Api.Controllers;

[ApiController]
[Route("api/v1/dashboard")]
public class DashboardController(DashboardService dashboard) : ApiControllerBase
{
    [HttpGet]
    [Authorize(Policy = SwingTradeAuth.Policies.Read)]
    public async Task<ActionResult<DashboardDto>> Get([FromQuery] string? strategy, CancellationToken ct) =>
        Respond(await dashboard.GetForAsync(strategy, ct));

    [HttpGet("comparison")]
    [Authorize(Policy = SwingTradeAuth.Policies.Read)]
    public async Task<ActionResult<List<StrategyComparisonDto>>> Compare(CancellationToken ct) =>
        Ok(await dashboard.CompareAsync(ct));
}
