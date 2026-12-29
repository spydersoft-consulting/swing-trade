using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Spydersoft.SwingTrade.Api.Services.Holdings;
using Spydersoft.SwingTrade.Contracts.Holdings;

namespace Spydersoft.SwingTrade.Api.Controllers;

[ApiController]
[Route("api/v1/holdings")]
public class HoldingsController(HoldingsService holdings) : ApiControllerBase
{
    private const int MaxRequestBytes = 8 * 1024 * 1024;

    [HttpGet]
    [Authorize(Policy = SwingTradeAuth.Policies.Holdings)]
    public async Task<ActionResult<HoldingsDto>> Get(CancellationToken ct) => Ok(await holdings.GetAsync(ct));

    [HttpPost("imports/preview")]
    [Authorize(Policy = SwingTradeAuth.Policies.Write)]
    [RequestSizeLimit(MaxRequestBytes)]
    public async Task<ActionResult<HoldingsImportPreviewDto>> Preview(HoldingsImportRequest request, CancellationToken ct) =>
        Respond(await holdings.PreviewAsync(request, ct));

    [HttpPost("imports")]
    [Authorize(Policy = SwingTradeAuth.Policies.Write)]
    [RequestSizeLimit(MaxRequestBytes)]
    public async Task<ActionResult<HoldingsDto>> Import(HoldingsImportRequest request, CancellationToken ct) =>
        Respond(await holdings.ImportAsync(request, ct));

    [HttpDelete("imports/{id:int}")]
    [Authorize(Policy = SwingTradeAuth.Policies.Write)]
    public async Task<ActionResult<HoldingsDto>> DeleteImport(int id, CancellationToken ct) =>
        Respond(await holdings.DeleteImportAsync(id, ct));

    [HttpPut("accounts/{id:int}")]
    [Authorize(Policy = SwingTradeAuth.Policies.Write)]
    public async Task<ActionResult<HoldingsDto>> UpdateAccount(int id, UpdateHoldingAccountRequest request, CancellationToken ct) =>
        Respond(await holdings.UpdateAccountAsync(id, request, ct));
}
