using ApisConsulta.Application.CompraAnticipada.Commands;
using ApisConsulta.Application.CompraAnticipada.Exceptions;
using ApisConsulta.Application.CompraAnticipada.Queries;
using ApisConsulta.Application.CompraAnticipada.Requests;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ApisConsulta.Api.Controllers;

/// <summary>
/// Pre-órdenes de Compra Anticipada (módulo <c>PreorderPurchases</c> del ERP-MX), distintas
/// de las de <c>/api/preordenes</c> (<c>request_quotation</c>). Aquí se dan de alta las que
/// vende una sucursal pero se surten y se recogen en un CEDIS: caen al tablero de almacén
/// del CEDIS y en K3 el inventario sale del almacén del CEDIS.
/// </summary>
[Authorize]
[ApiController]
[Route("api/compra-anticipada")]
public class CompraAnticipadaController : ControllerBase
{
    private readonly IMediator _mediator;

    public CompraAnticipadaController(IMediator mediator) => _mediator = mediator;

    /// <summary>Almacenes CEDIS que pueden surtir pre-órdenes (valores válidos de <c>cedisCode</c>).</summary>
    [HttpGet("cedis")]
    public async Task<IActionResult> GetCedis()
        => Ok(await _mediator.Send(new GetCedisQuery()));

    /// <summary>
    /// Crea una pre-orden surtida por un CEDIS. Queda en <c>Creada</c> (o <c>Borrador</c>) con
    /// folio de la sucursal; el precio de cada renglón se calcula con la regla del ERP.
    /// </summary>
    [HttpPost("preordenes")]
    public async Task<IActionResult> CrearPreordenCedis([FromBody] CrearPreordenCedisRequest request)
    {
        try
        {
            var result = await _mediator.Send(new CrearPreordenCedisCommand { Datos = request });
            return CreatedAtAction(nameof(GetPreorden), new { orderId = result.OrderId }, result);
        }
        catch (CompraAnticipadaValidationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    /// <summary>
    /// Lista pre-órdenes de Compra Anticipada. Filtros: <c>status</c>, <c>fulfillmentType</c>
    /// (TIENDA o CEDIS), <c>warehouseCode</c> (almacén que surte), <c>branchCode</c> y paginado
    /// con <c>page</c>/<c>pageSize</c> (hasta 500).
    /// </summary>
    [HttpGet("preordenes")]
    public async Task<IActionResult> GetPreordenes([FromQuery] PreordenesCompraFilter filter)
        => Ok(await _mediator.Send(new GetPreordenesCompraQuery { Filter = filter }));

    /// <summary>Detalle de una pre-orden con sus renglones (surtido y validación incluidos).</summary>
    [HttpGet("preordenes/{orderId:long}")]
    public async Task<IActionResult> GetPreorden(long orderId)
    {
        var result = await _mediator.Send(new GetPreordenCompraByIdQuery { OrderId = orderId });
        return result is null ? NotFound() : Ok(result);
    }
}
