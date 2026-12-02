using ApisConsulta.Application.Consultas.Customers.Queries;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ApisConsulta.Api.Controllers;

/// <summary>
/// Customer catalog: basic data of the customer (contact, company, category, branch and
/// tax data) together with the addresses registered for it.
/// </summary>
[Authorize]
[ApiController]
[Route("api/customers")]
public class CustomersController : ControllerBase
{
    private readonly IMediator _mediator;

    public CustomersController(IMediator mediator) => _mediator = mediator;

    /// <summary>
    /// Page of customers with their addresses. Filters: <c>search</c> (code, name,
    /// company, e-mail, phone or tax id), <c>customerCode</c>, <c>statusId</c> /
    /// <c>onlyActive</c>, <c>categoryCode</c>, <c>branchId</c>, <c>city</c>,
    /// <c>state</c>, <c>startDate</c>/<c>endDate</c> over the registration date, and
    /// paging with <c>page</c>/<c>pageSize</c>. Set <c>includeAddresses=false</c> to skip
    /// the addresses.
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> GetCustomers([FromQuery] CustomersFilter filter)
    {
        var result = await _mediator.Send(new GetCustomersQuery { Filter = filter });

        return Ok(result);
    }

    /// <summary>
    /// One customer by its code, with all of its addresses.
    /// </summary>
    [HttpGet("{customerCode}")]
    public async Task<IActionResult> GetCustomerByCode(string customerCode)
    {
        var result = await _mediator.Send(new GetCustomerByCodeQuery
        {
            CustomerCode = customerCode
        });

        if (result == null)
            return NotFound(new { message = $"El cliente {customerCode} no existe." });

        return Ok(result);
    }
}
