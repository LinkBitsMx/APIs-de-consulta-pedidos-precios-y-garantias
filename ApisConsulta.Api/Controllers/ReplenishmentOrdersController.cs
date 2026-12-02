using ApisConsulta.Api.Authentication;
using ApisConsulta.Application.ReplenishmentIntake;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ApisConsulta.Api.Controllers;

/// <summary>
/// Orders sent by the replenishment system (Tab 1 of the Bamboo V0.2 proposal, contract
/// V1.2). Write access with its own key (<see cref="ReplenishmentWriteKeyAttribute"/>).
/// The body is read by hand so that a malformed JSON is also answered with the contract
/// (<c>code: 40004</c>) instead of the framework's default error.
/// </summary>
[ApiController]
[AllowAnonymous]
[ReplenishmentWriteKey]
[Route("api/replenishment-orders")]
public class ReplenishmentOrdersController : ControllerBase
{
    private readonly IMediator _mediator;

    public ReplenishmentOrdersController(IMediator mediator) => _mediator = mediator;

    /// <summary>Receive an order. Idempotent by <c>order_no</c>.</summary>
    [HttpPost]
    public async Task<IActionResult> Push()
    {
        var result = await _mediator.Send(new PushReplenishmentOrderCommand
        {
            RawBody = await ReadBodyAsync(),
            RemoteIp = HttpContext.Connection.RemoteIpAddress?.ToString()
        });
        return ToActionResult(result);
    }

    /// <summary>Cancel an order while none of its Bamboo requests is approved.</summary>
    [HttpPost("{orderNo}/cancel")]
    public async Task<IActionResult> Cancel(string orderNo)
    {
        var result = await _mediator.Send(new CancelReplenishmentOrderCommand
        {
            OrderNo = orderNo,
            RawBody = await ReadBodyAsync(),
            RemoteIp = HttpContext.Connection.RemoteIpAddress?.ToString()
        });
        return ToActionResult(result);
    }

    /// <summary>Status of an order and of its Bamboo requests.</summary>
    [HttpGet("{orderNo}")]
    public async Task<IActionResult> Get(string orderNo)
    {
        var result = await _mediator.Send(new GetReplenishmentOrderQuery { OrderNo = orderNo });
        return ToActionResult(result);
    }

    private async Task<string> ReadBodyAsync()
    {
        using var reader = new StreamReader(Request.Body);
        return await reader.ReadToEndAsync();
    }

    private IActionResult ToActionResult(IntakeResult result)
    {
        if (result.RawBody != null)
            return new ContentResult
            {
                StatusCode = result.HttpStatus,
                ContentType = "application/json; charset=utf-8",
                Content = result.RawBody
            };

        return new ObjectResult(result.Body) { StatusCode = result.HttpStatus };
    }
}
