using ApisConsulta.Application.Shipping.Exceptions;
using ApisConsulta.Application.Shipping.Queries;
using ApisConsulta.Application.Shipping.Requests;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ApisConsulta.Api.Controllers;

/// <summary>
/// Shipping: carriers, product weight and volume, and the shipping quote with the same
/// rules BambooERP charges with. English-facing API (requested by the China team).
/// </summary>
[Authorize]
[ApiController]
[Route("api/shipping")]
public class ShippingController : ControllerBase
{
    private readonly IMediator _mediator;

    public ShippingController(IMediator mediator) => _mediator = mediator;

    /// <summary>
    /// Carriers (paqueterias) with their box capacity and price per box, freight carriers
    /// (fleteras) and the fixed amounts of the pricing rules. With <c>postalCode</c>, each
    /// carrier says whether it delivers there (<c>covered</c>). <c>onlyActive=false</c>
    /// also lists the inactive carriers.
    /// </summary>
    [HttpGet("carriers")]
    public async Task<IActionResult> GetCarriers([FromQuery] string? postalCode, [FromQuery] bool onlyActive = true)
    {
        var result = await _mediator.Send(new GetCarriersQuery { PostalCode = postalCode, OnlyActive = onlyActive });
        return Ok(result);
    }

    /// <summary>
    /// Weight and volume of products, per box and per piece, as the ERP uses them.
    /// <c>codes</c>: comma separated, up to 500. <c>departmentCode</c> (Kingdee
    /// department, e.g. <c>801010302</c>) picks that branch's data.
    /// </summary>
    [HttpGet("products")]
    public async Task<IActionResult> GetProducts([FromQuery] string? codes, [FromQuery] string? departmentCode)
    {
        try
        {
            var result = await _mediator.Send(new GetShippingProductsQuery { Codes = codes, DepartmentCode = departmentCode });
            return Ok(result);
        }
        catch (ShippingValidationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    /// <summary>
    /// Shipping cost of a list of products to a postal code with a carrier, a freight
    /// carrier or pickup. Read only: nothing is saved. Returns the cost per warehouse
    /// (weight, volume, boxes) and the notes of the rule applied.
    /// </summary>
    [HttpPost("quote")]
    public async Task<IActionResult> Quote([FromBody] ShippingQuoteRequest request)
    {
        try
        {
            var result = await _mediator.Send(new QuoteShippingQuery { Request = request });
            return Ok(result);
        }
        catch (ShippingValidationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }
}
