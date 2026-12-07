using ApisConsulta.Application.Interfaces;
using ApisConsulta.Application.PreOrdenes.Exceptions;
using ApisConsulta.Application.PreOrdenes.Response;
using MediatR;

namespace ApisConsulta.Application.PreOrdenes.Queries;

/// <summary>Filters of <c>GET /api/preorders/status</c>. Without filters: every pre-order, newest first.</summary>
public class PreOrderStatusFilter
{
    public const int MaxCodes = 500;
    public const int DefaultPageSize = 100;
    public const int MaxPageSize = 500;

    /// <summary>Online Store order numbers separated by commas.</summary>
    public string? OrderNo { get; set; }

    /// <summary>Bamboo pre-order folios separated by commas.</summary>
    public string? Folio { get; set; }

    /// <summary>PENDING, TAKEN, CONVERTED or CANCELLED.</summary>
    public string? Status { get; set; }

    /// <summary>Only pre-orders with any activity in Bamboo since this moment (Mexico City time).</summary>
    public DateTime? UpdatedSince { get; set; }

    /// <summary>Created from this date (inclusive).</summary>
    public DateTime? StartDate { get; set; }

    /// <summary>Created up to this date (inclusive; a date without time covers the whole day).</summary>
    public DateTime? EndDate { get; set; }

    public int? Page { get; set; }
    public int? PageSize { get; set; }

    /// <summary>
    /// The list cleaned up: trimmed, no empty values or duplicates, no more than
    /// <see cref="MaxCodes"/>, joined with commas around (<c>,a,b,</c>). <c>null</c> = no filter.
    /// </summary>
    public static string? NormalizeList(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return null;

        var values = raw.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(MaxCodes)
            .ToList();

        return values.Count == 0 ? null : "," + string.Join(",", values) + ",";
    }
}

public class GetPreOrderStatusQuery : IRequest<PreOrderStatusResponse>
{
    public PreOrderStatusFilter Filter { get; set; } = new();
}

public class GetPreOrderStatusQueryHandler : IRequestHandler<GetPreOrderStatusQuery, PreOrderStatusResponse>
{
    private readonly IPreOrdenRepository _repository;

    public GetPreOrderStatusQueryHandler(IPreOrdenRepository repository) => _repository = repository;

    private static readonly Dictionary<string, string> StatusEsToEn = new(StringComparer.OrdinalIgnoreCase)
    {
        ["PENDIENTE"] = "PENDING",
        ["TOMADA"] = "TAKEN",
        ["CONVERTIDA"] = "CONVERTED",
        ["CANCELADA"] = "CANCELLED",
    };

    private static readonly Dictionary<string, string> StatusEnToEs = new(StringComparer.OrdinalIgnoreCase)
    {
        ["PENDING"] = "PENDIENTE",
        ["TAKEN"] = "TOMADA",
        ["CONVERTED"] = "CONVERTIDA",
        ["CANCELLED"] = "CANCELADA",
    };

    private static readonly Dictionary<string, string> DeliveryEsToEn = new(StringComparer.OrdinalIgnoreCase)
    {
        ["RECOLECCION"] = "PICKUP",
        ["PAQUETERIA"] = "PARCEL",
        ["FLETERA"] = "FREIGHT",
    };

    // Estatus de startnet_sales_orders_status en la asignación por almacén → etapa en inglés.
    private static readonly Dictionary<int, string> WarehouseStage = new()
    {
        [1] = "WAITING_PICKING",       // Sin procesar
        [27] = "WAITING_PICKING",      // Pago Validado
        [29] = "WAITING_PICKING",      // Pago sin proceso
        [30] = "WAITING_PICKING",      // Surtido sin proceso
        [2] = "IN_PICKING",            // Surtido en proceso
        [31] = "IN_PICKING",           // Resurtido
        [3] = "OUT_OF_STOCK",          // Agotados
        [4] = "OUT_OF_STOCK",          // Por llegar
        [5] = "OUT_OF_STOCK",          // Agotados y por llegar
        [6] = "PICKED",                // Surtido
        [7] = "IN_SECURITY_CHECK",     // Validar
        [8] = "IN_SECURITY_CHECK",     // Validar
        [9] = "IN_SECURITY_CHECK",     // Validar incidencia
        [10] = "SECURITY_CHECKED",     // Validado por Seguridad
        [11] = "IN_PACKING",           // Empacado
        [12] = "IN_PACKING",
        [14] = "IN_PACKING",
        [15] = "PACKED",               // Empacado Finalizado
        [16] = "IN_SHIPPING_LABEL",    // Guía
        [17] = "IN_SHIPPING_LABEL",
        [19] = "IN_SHIPPING_LABEL",
        [18] = "SHIPPING_LABEL_READY", // Guía Generada
        [20] = "SHIPPING_LABEL_READY", // Guía Pegada
        [42] = "READY_FOR_COLLECTION", // Pendientes Recolectar (Fletera)
        [43] = "READY_FOR_COLLECTION", // (Entrega LinkBits)
        [44] = "READY_FOR_COLLECTION", // (Recolección)
        [45] = "READY_FOR_COLLECTION", // (Paquetería)
        [34] = "NOT_SENT",             // Sin enviar
        [35] = "SENT",                 // Enviado
        [21] = "COLLECTED",            // Recolectado
        [22] = "COLLECTED",            // Recolectado Local
        [36] = "RECEIVED",             // Recibido
        [23] = "CANCELLED",            // Cancelado
    };

    // De la menos a la más avanzada; fulfillmentStage toma la menor de sus almacenes.
    private static readonly string[] StageOrder =
    [
        "OTHER",
        "WAITING_PAYMENT_VALIDATION",
        "WAITING_PICKING",
        "OUT_OF_STOCK",
        "IN_PICKING",
        "PICKED",
        "IN_SECURITY_CHECK",
        "SECURITY_CHECKED",
        "IN_PACKING",
        "PACKED",
        "IN_SHIPPING_LABEL",
        "SHIPPING_LABEL_READY",
        "READY_FOR_COLLECTION",
        "NOT_SENT",
        "SENT",
        "COLLECTED",
        "RECEIVED",
    ];

    private const int QuoteNotValidated = 1;  // Sin procesar
    private const int QuotePaymentLinked = 29; // Pago sin proceso: pagos vinculados, Finanzas aún no valida
    private const int QuoteValidated = 27;    // Pago Validado
    private const int QuoteCancelled = 23;    // Cancelado

    public async Task<PreOrderStatusResponse> Handle(GetPreOrderStatusQuery request, CancellationToken cancellationToken)
    {
        var f = request.Filter;
        var asOf = DateTimeOffset.Now;

        string? estatusEs = null;
        if (!string.IsNullOrWhiteSpace(f.Status))
        {
            if (!StatusEnToEs.TryGetValue(f.Status.Trim(), out estatusEs))
                throw new PreOrdenValidationException("status must be PENDING, TAKEN, CONVERTED or CANCELLED.");
        }

        var page = f.Page ?? 1;
        if (page < 1)
            throw new PreOrdenValidationException("page must be 1 or greater.");

        var pageSize = f.PageSize ?? PreOrderStatusFilter.DefaultPageSize;
        if (pageSize < 1 || pageSize > PreOrderStatusFilter.MaxPageSize)
            throw new PreOrdenValidationException($"pageSize must be between 1 and {PreOrderStatusFilter.MaxPageSize}.");

        DateTime? createdTo = null;
        if (f.EndDate.HasValue)
            createdTo = f.EndDate.Value.TimeOfDay == TimeSpan.Zero
                ? f.EndDate.Value.Date.AddDays(1)
                : f.EndDate.Value.AddTicks(1);

        if (f.StartDate.HasValue && createdTo.HasValue && f.StartDate.Value >= createdTo.Value)
            throw new PreOrdenValidationException("startDate must be before endDate.");

        string? activeIds = null;
        if (f.UpdatedSince.HasValue)
        {
            var ids = await _repository.GetPreOrderIdsWithActivitySinceAsync(f.UpdatedSince.Value);
            activeIds = ids.Count == 0 ? null : "," + string.Join(",", ids.Distinct()) + ",";
        }

        var headers = await _repository.GetPreOrderStatusHeadersAsync(
            PreOrderStatusFilter.NormalizeList(f.OrderNo),
            PreOrderStatusFilter.NormalizeList(f.Folio),
            estatusEs,
            f.UpdatedSince,
            activeIds,
            f.StartDate,
            createdTo,
            (page - 1) * pageSize,
            pageSize);

        var total = headers.Count > 0 ? headers[0].TotalRecords : 0;
        var response = new PreOrderStatusResponse
        {
            AsOf = asOf,
            Page = page,
            PageSize = pageSize,
            TotalRecords = total,
            TotalPages = total == 0 ? 0 : (int)Math.Ceiling(total / (double)pageSize),
        };

        if (headers.Count == 0)
            return response;

        var pageIds = "," + string.Join(",", headers.Select(h => h.Id)) + ",";
        var warehouseRows = await _repository.GetPreOrderStatusWarehousesAsync(pageIds);
        var itemRows = await _repository.GetPreOrderStatusItemsAsync(pageIds);
        var activityRows = await _repository.GetPreOrderStatusActivityAsync(pageIds);

        var itemsByQuote = itemRows.ToLookup(i => i.QuoteId);
        var activityByQuote = activityRows.ToDictionary(a => a.QuoteId, a => a.LastEventAt);
        var quotesByPreOrder = warehouseRows.ToLookup(r => r.PreOrderId);

        foreach (var h in headers)
        {
            var quotations = quotesByPreOrder[h.Id]
                .GroupBy(r => r.QuoteId)
                .Select(g => BuildQuotation(g.ToList(), itemsByQuote[g.Key].ToList(),
                    activityByQuote.TryGetValue(g.Key, out var last) ? last : null))
                .ToList();

            var status = StatusEsToEn.TryGetValue(h.Status, out var st) ? st : h.Status;

            response.PreOrders.Add(new PreOrderStatusItem
            {
                Id = h.Id,
                Folio = h.Folio,
                OrderNo = h.OrderNo,
                OrderDate = h.OrderDate,
                CustomerCode = h.CustomerCode,
                BranchCode = h.BranchCode,
                DeliveryMethod = h.DeliveryMethod != null && DeliveryEsToEn.TryGetValue(h.DeliveryMethod, out var dm)
                    ? dm
                    : h.DeliveryMethod,
                Status = status,
                CreatedAt = h.CreatedAt,
                CancelledAt = h.CancelledAt,
                CancelReason = h.CancelReason,
                FulfillmentStage = GetFulfillmentStage(status, quotations),
                LastActivityAt = Latest(new[] { h.CreatedAt, h.UpdatedAt, h.CancelledAt }
                    .Concat(quotations.Select(q => q.LastActivityAt))) ?? h.CreatedAt,
                Quotations = quotations,
            });
        }

        return response;
    }

    private static PreOrderQuotationStatus BuildQuotation(
        List<PreOrderStatusWarehouseRow> rows, List<PreOrderStatusItemRow> items, DateTime? lastEventAt)
    {
        var first = rows[0];
        var quoteStatus = first.QuoteStatusId switch
        {
            QuoteNotValidated or QuotePaymentLinked => "PENDING_PAYMENT_VALIDATION",
            QuoteValidated => "PAYMENT_VALIDATED",
            QuoteCancelled => "CANCELLED",
            _ => "OTHER",
        };

        var warehouses = rows
            .Where(r => r.WarehouseId.HasValue)
            .Select(r => new PreOrderWarehouseStatus
            {
                WarehouseCode = r.WarehouseCode ?? string.Empty,
                WarehouseName = r.WarehouseName ?? string.Empty,
                Stage = r.StatusId.HasValue && WarehouseStage.TryGetValue(r.StatusId.Value, out var stage) ? stage : "OTHER",
                StatusId = r.StatusId,
                StatusRaw = r.StatusName ?? string.Empty,
                AssignedAt = r.AssignedAt,
                PickingStartedAt = r.PickingStartedAt,
                PickedAt = r.PickedAt,
                SecurityCheckedAt = r.SecurityCheckedAt,
                PackingStartedAt = r.PackingStartedAt,
                PackedAt = r.PackedAt,
                Boxes = r.Boxes,
                Items = items.Where(i => i.WarehouseId == r.WarehouseId!.Value)
                    .Select(i => new PreOrderWarehouseItem { Sku = i.Sku, Quantity = i.Quantity })
                    .ToList(),
            })
            .ToList();

        // Almacenes del carrito que todavía no tienen asignación (la cotización no se ha validado).
        var assigned = rows.Where(r => r.WarehouseId.HasValue).Select(r => r.WarehouseId!.Value).ToHashSet();
        var pendingStage = quoteStatus switch
        {
            "PENDING_PAYMENT_VALIDATION" => "WAITING_PAYMENT_VALIDATION",
            "CANCELLED" => "CANCELLED",
            _ => "WAITING_PICKING",
        };
        warehouses.AddRange(items
            .Where(i => !assigned.Contains(i.WarehouseId))
            .GroupBy(i => i.WarehouseId)
            .Select(g => new PreOrderWarehouseStatus
            {
                WarehouseCode = g.First().WarehouseCode ?? string.Empty,
                WarehouseName = g.First().WarehouseName ?? string.Empty,
                Stage = pendingStage,
                StatusRaw = string.Empty,
                Items = g.Select(i => new PreOrderWarehouseItem { Sku = i.Sku, Quantity = i.Quantity }).ToList(),
            }));

        var dates = new List<DateTime?> { first.QuoteUpdatedAt, lastEventAt };
        foreach (var r in rows)
            dates.AddRange(new[] { r.AssignedAt, r.PickingStartedAt, r.PickedAt, r.SecurityCheckedAt,
                                   r.PackingStartedAt, r.PackedAt, r.PackingCheckedAt });

        return new PreOrderQuotationStatus
        {
            QuotationFolio = first.QuotationFolio,
            City = first.City,
            Status = quoteStatus,
            StatusRaw = first.QuoteStatusName ?? string.Empty,
            LastActivityAt = Latest(dates),
            Warehouses = warehouses.OrderBy(w => w.WarehouseCode).ToList(),
        };
    }

    /// <summary>
    /// null while the pre-order has no quotation; CANCELLED when it or all its quotations were
    /// cancelled; otherwise the least advanced stage among the warehouses of its live quotations.
    /// </summary>
    private static string? GetFulfillmentStage(string status, List<PreOrderQuotationStatus> quotations)
    {
        if (status == "CANCELLED")
            return "CANCELLED";

        if (quotations.Count == 0)
            return null;

        var live = quotations.Where(q => q.Status != "CANCELLED").ToList();
        if (live.Count == 0)
            return "CANCELLED";

        var stages = new List<string>();
        foreach (var q in live)
        {
            if (q.Warehouses.Count > 0)
                stages.AddRange(q.Warehouses.Where(w => w.Stage != "CANCELLED").Select(w => w.Stage));
            else
                stages.Add(q.Status == "PENDING_PAYMENT_VALIDATION" ? "WAITING_PAYMENT_VALIDATION"
                    : q.Status == "PAYMENT_VALIDATED" ? "WAITING_PICKING"
                    : "OTHER");
        }

        if (stages.Count == 0)
            return "CANCELLED";

        return stages.OrderBy(s => Math.Max(Array.IndexOf(StageOrder, s), 0)).First();
    }

    private static DateTime? Latest(IEnumerable<DateTime?> dates)
    {
        DateTime? max = null;
        foreach (var d in dates)
            if (d.HasValue && (max == null || d.Value > max.Value))
                max = d;
        return max;
    }
}
