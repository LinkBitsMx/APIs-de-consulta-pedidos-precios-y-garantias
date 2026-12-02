using ApisConsulta.Application.Consultas.EstadoCuenta.Queries;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ApisConsulta.Api.Controllers;

/// <summary>
/// Estado de cuenta por cliente: resumen de saldos y movimientos (cargos, abonos y
/// saldo acumulado), los mismos datos de la pantalla del ERP.
/// </summary>
[Authorize]
[ApiController]
[Route("api/estado-cuenta")]
public class EstadoCuentaController : ControllerBase
{
    private readonly IMediator _mediator;

    public EstadoCuentaController(IMediator mediator) => _mediator = mediator;

    /// <summary>
    /// Estado de cuenta del cliente por su código. Los movimientos son las facturas a
    /// crédito (cargo) y los pagos aplicados (abono), con el saldo de la cuenta después
    /// de cada uno. Filtros: <c>desde</c>/<c>hasta</c> sobre la fecha del movimiento,
    /// <c>buscar</c> (folio, documento, tipo o estatus) y paginación con
    /// <c>pagina</c>/<c>tamanoPagina</c>.
    /// </summary>
    [HttpGet("{customerCode}")]
    public async Task<IActionResult> GetEstadoCuenta(
        string customerCode, [FromQuery] EstadoCuentaFilter filter)
    {
        var result = await _mediator.Send(new GetEstadoCuentaQuery
        {
            CustomerCode = customerCode,
            Filter = filter
        });

        if (result == null)
            return NotFound(new { message = $"El cliente {customerCode} no existe." });

        return Ok(result);
    }
}
