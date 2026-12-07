using ApisConsulta.Application.Replenishments.Exceptions;
using ApisConsulta.Application.Replenishments.Queries;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ApisConsulta.Api.Controllers;

/// <summary>
/// Replenishment requests (store ← CEDIS). English-facing API (reviewed by the China
/// team): routes, fields and status values are in English. Read only.
/// </summary>
[Authorize]
[ApiController]
[Route("api/replenishments")]
public class ReplenishmentsController : ControllerBase
{
    private readonly IMediator _mediator;

    public ReplenishmentsController(IMediator mediator) => _mediator = mediator;

    /// <summary>
    /// Paged list of replenishment requests with their status and quantities (requested,
    /// picked, shipped, received, in transit, pending receipt). Filter by status in
    /// English, several comma separated (<c>status=PICKED,SHIPPED</c> for what has left
    /// the CEDIS in Kingdee but the store has not received yet).
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> GetReplenishments([FromQuery] ReplenishmentsFilter filter)
    {
        try
        {
            var result = await _mediator.Send(new GetReplenishmentsQuery { Filter = filter });
            return Ok(result);
        }
        catch (ReplenishmentValidationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    /// <summary>
    /// Full detail of a replenishment request: header, quantities per product and every
    /// truck load (delivery) with what it carried and whether the store received it.
    /// Accepts the request folio (<c>BH…</c>) or the <c>REAB-…</c> folio of a
    /// replenishment-system order, which leads to the request created when IT approved it.
    /// </summary>
    [HttpGet("{folio}")]
    public async Task<IActionResult> GetReplenishmentByFolio(string folio)
    {
        var result = await _mediator.Send(new GetReplenishmentByFolioQuery { Folio = folio });

        if (result == null && folio.Trim().StartsWith("REAB-", StringComparison.OrdinalIgnoreCase))
            return NotFound(new
            {
                message = "This REAB folio has no replenishment request: it is created only when IT approves the order "
                    + "and the CEDIS has stock to supply. See its status in GET /api/replenishment-orders/{order_no}."
            });

        if (result == null)
            return NotFound();

        return Ok(result);
    }
}
