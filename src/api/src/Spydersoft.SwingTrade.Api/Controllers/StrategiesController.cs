using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Spydersoft.SwingTrade.Api.Services;
using Spydersoft.SwingTrade.Contracts.Strategies;

namespace Spydersoft.SwingTrade.Api.Controllers;

[ApiController]
[Route("api/v1/strategies")]
public class StrategiesController(StrategyService strategies) : ApiControllerBase
{
    [HttpGet]
    [Authorize(Policy = SwingTradeAuth.Policies.Read)]
    public async Task<ActionResult<List<StrategyDto>>> GetAll(CancellationToken ct) =>
        Ok(await strategies.ListAsync(ct));

    [HttpPost]
    [Authorize(Policy = SwingTradeAuth.Policies.Admin)]
    public async Task<ActionResult<StrategyDto>> Create(CreateStrategyRequest request, CancellationToken ct) =>
        Respond(await strategies.CreateAsync(request, ct), dto => Created($"/api/v1/strategies/{dto.Key}", dto));

    [HttpPut("{key}")]
    [Authorize(Policy = SwingTradeAuth.Policies.Admin)]
    public async Task<ActionResult<StrategyDto>> Update(string key, UpdateStrategyRequest request, CancellationToken ct) =>
        Respond(await strategies.UpdateAsync(key, request, ct));
}
