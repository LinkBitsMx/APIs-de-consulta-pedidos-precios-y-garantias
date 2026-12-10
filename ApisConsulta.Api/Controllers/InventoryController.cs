using ApisConsulta.Application.Consultas.Inventory.Queries;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ApisConsulta.Api.Controllers;

/// <summary>
/// Stock as Bamboo sees it. English-facing API (requested by the China team for the
/// online store).
/// </summary>
[Authorize]
[ApiController]
[Route("api/inventory")]
public class InventoryController : ControllerBase
{
    private readonly IMediator _mediator;

    public InventoryController(IMediator mediator) => _mediator = mediator;

    /// <summary>
    /// Stock held by Bamboo for paid orders that are still being picked, per SKU and
    /// warehouse. Kingdee still counts it until the goods leave the warehouse, so
    /// <c>Kingdee stock − reservedQty</c> is what can really be sold. Filters:
    /// <c>skus</c> and <c>warehouseCodes</c> (comma separated) and
    /// <c>includeOrders</c> (list the orders that hold it).
    /// </summary>
    [HttpGet("reserved")]
    public async Task<IActionResult> GetReserved([FromQuery] ReservedInventoryFilter filter)
    {
        var result = await _mediator.Send(new GetReservedInventoryQuery { Filter = filter });
        return Ok(result);
    }

    /// <summary>
    /// Stock of the CEDIS already committed (sales being picked or packed and replenishments
    /// that did not leave) per warehouse and SKU, without saying for whom. Same rule Bamboo
    /// uses to cap what a CEDIS supplies. Filters: <c>skus</c> and <c>warehouseCodes</c>
    /// (comma separated; without it, the CEDIS).
    /// </summary>
    [HttpGet("committed")]
    public async Task<IActionResult> GetCommitted([FromQuery] CommittedInventoryFilter filter)
    {
        return Ok(await _mediator.Send(new GetCommittedInventoryQuery { Filter = filter }));
    }

    /// <summary>
    /// Stock of one warehouse per product (Flowmo's partial inventory). Required:
    /// <c>warehouseCode</c>. Optional: <c>categoryCodes</c> and <c>skus</c> (comma
    /// separated) and <c>onlyWithStock</c>. Compare a physical count against
    /// <c>erpStock</c> (what Kingdee has on the shelf), not against <c>deliverableQty</c>.
    /// </summary>
    [HttpGet("stock")]
    public async Task<IActionResult> GetStock([FromQuery] InventoryStockFilter filter)
    {
        try
        {
            return Ok(await _mediator.Send(new GetInventoryStockQuery { Filter = filter }));
        }
        catch (InventoryValidationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    /// <summary>Categories of the products of a warehouse, with how many have stock. Required: <c>warehouseCode</c>.</summary>
    [HttpGet("categories")]
    public async Task<IActionResult> GetCategories([FromQuery] string? warehouseCode)
    {
        try
        {
            return Ok(await _mediator.Send(new GetInventoryCategoriesQuery { WarehouseCode = warehouseCode }));
        }
        catch (InventoryValidationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    /// <summary>All warehouses: code, name, category (e.g. CEDIS) and whether they sell.</summary>
    [HttpGet("warehouses")]
    public async Task<IActionResult> GetWarehouses()
    {
        return Ok(await _mediator.Send(new GetInventoryWarehousesQuery()));
    }
}
