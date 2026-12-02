using ApisConsulta.Application.Consultas.Sellers.Queries;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ApisConsulta.Api.Controllers;

/// <summary>
/// Sellers and the customers assigned to them. The assignment is maintained in the ERP
/// (<c>customers.assigned_user_id</c>); this API only reads it. English-facing API
/// (requested by the China team).
/// </summary>
[Authorize]
[ApiController]
[Route("api/sellers")]
public class SellersController : ControllerBase
{
    private readonly IMediator _mediator;

    public SellersController(IMediator mediator) => _mediator = mediator;

    /// <summary>
    /// Users with customers assigned, with how many (all and active). Filters:
    /// <c>search</c> (name or seller code), <c>onlyActive</c> (active users) and paging
    /// with <c>page</c>/<c>pageSize</c> (up to 500).
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> GetSellers([FromQuery] SellersFilter filter)
    {
        var result = await _mediator.Send(new GetSellersQuery { Filter = filter });
        return Ok(result);
    }

    /// <summary>
    /// Customers with the seller they are assigned to. Without filters it is the whole
    /// assignment, to sync page by page (<c>pageSize</c> up to 1000). Filters:
    /// <c>sellerId</c>, <c>sellerCode</c>, <c>search</c> (customer code, name or company)
    /// and <c>onlyActiveCustomers</c>.
    /// </summary>
    [HttpGet("customers")]
    public async Task<IActionResult> GetSellerCustomers([FromQuery] SellerCustomersFilter filter)
    {
        var result = await _mediator.Send(new GetSellerCustomersQuery { Filter = filter });
        return Ok(result);
    }
}
