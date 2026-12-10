using ApisConsulta.Application.Interfaces;
using ApisConsulta.Application.PreOrdenes.Models;
using ApisConsulta.Application.PreOrdenes.Requests;
using ApisConsulta.Application.PreOrdenes.Response;
using ApisConsulta.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ApisConsulta.Infrastructure.Repositories;

public class PreOrdenRepository : IPreOrdenRepository
{
    private readonly ApplicationDbContext _context;
    public PreOrdenRepository(ApplicationDbContext context) => _context = context;

    public async Task<bool> ExisteCustomerAsync(string customerCode)
    {
        if (string.IsNullOrWhiteSpace(customerCode))
            return false;

        var total = await _context.Database
            .SqlQuery<int>($@"
                SELECT COUNT(1) AS [Value]
                FROM customers
                WHERE customer_code = {customerCode}")
            .FirstOrDefaultAsync();

        return total > 0;
    }

    public async Task<SucursalInfo?> GetSucursalAsync(string branchCode)
    {
        return await _context.Database
            .SqlQuery<SucursalInfo>($@"
                SELECT TOP 1
                    id   AS DepartmentId,
                    code AS Code,
                    name AS Name
                FROM departments
                WHERE code = {branchCode}")
            .FirstOrDefaultAsync();
    }

    public async Task<IReadOnlyList<PaqueteriaOpcionResponse>> GetPaqueteriasAsync(string postalCode)
    {
        // Mismo filtro que ERP-MX (Clientes.Class.php, getPaqueteriasNormalesByCP).
        return await _context.Database
            .SqlQuery<PaqueteriaOpcionResponse>($@"
                SELECT DISTINCT
                    dsc.Id   AS Id,
                    dsc.name AS Name
                FROM delivery_coverage dc
                INNER JOIN delivery_services_config dsc ON dsc.Id = dc.delivery_id
                WHERE dc.postal_code = {postalCode}
                  AND dsc.statusId = 1
                  AND dc.isEnable = 1
                ORDER BY dsc.name")
            .ToListAsync();
    }

    public async Task<IReadOnlyList<FleteraOpcionResponse>> GetFleterasAsync()
    {
        // Mismo filtro que la lista de fleteras de la cotización en ERP-MX
        // (system/modal/quotation.php): productos de la categoría de envíos que no son
        // un servicio de paquetería configurado ni una paquetería conocida por nombre.
        return await _context.Database
            .SqlQuery<FleteraOpcionResponse>($@"
                SELECT
                    sp.code      AS Code,
                    MAX(sp.name) AS Name
                FROM starnet_products sp
                WHERE sp.category_id = '06002002'
                  AND NOT EXISTS (SELECT 1 FROM delivery_services_config dsc WHERE dsc.codeProduct = sp.code)
                  AND sp.name NOT LIKE '%ODM%'
                  AND sp.name NOT LIKE '%Paquete Express%'
                  AND sp.name NOT LIKE '%FedEx%'
                  AND sp.name NOT LIKE '%Sendex%'
                  AND sp.name NOT LIKE '%DHL%'
                  AND sp.name NOT LIKE '%PaqueteExpress%'
                GROUP BY sp.code
                ORDER BY MAX(sp.name)")
            .ToListAsync();
    }

    public async Task<IReadOnlyList<CedisOpcionResponse>> GetCedisAsync(int? departmentId)
    {
        // Puntos de recolección = almacenes de surtido de la sucursal + todos los CEDIS
        // habilitados (categoría CEDIS, is_locked = 1). Los CEDIS se suman aunque la sucursal
        // no los tenga para surtir (80104 Ceylan, 80110 Molina): la tienda los usaba como
        // punto de recolección y se pidió conservarlos.
        var deSurtido = await GetAlmacenesDeSurtidoAsync(departmentId);

        // En el ERP is_locked = 1 es almacén HABILITADO (Habilitar pone 1, Bloquear pone 0).
        var cedis = await _context.Database
            .SqlQuery<CedisOpcionResponse>($@"
                SELECT
                    LTRIM(RTRIM(w.code))    AS Code,
                    ISNULL(MAX(w.name), '') AS Name
                FROM starnet_warehouses w
                WHERE w.category = 'CEDIS'
                  AND w.is_locked = 1
                GROUP BY LTRIM(RTRIM(w.code))")
            .ToListAsync();

        return deSurtido
            .Concat(cedis.Where(c => !deSurtido.Any(s => string.Equals(s.Code, c.Code, StringComparison.OrdinalIgnoreCase))))
            .OrderBy(c => c.Code, StringComparer.Ordinal)
            .ToList();
    }

    /// <summary>
    /// Los mismos almacenes que la cotización de ERP-MX ofrece para surtir
    /// (system/modal/quotation.php): ligados a la sucursal en relWarehouseWithDepartment,
    /// activos, sin venta directa y con la venta habilitada. Ahí entra Peru (101301), que es
    /// categoría Sucursales.
    /// </summary>
    private async Task<List<CedisOpcionResponse>> GetAlmacenesDeSurtidoAsync(int? departmentId)
    {
        if (departmentId.HasValue)
        {
            var id = departmentId.Value;
            var deLaSucursal = await _context.Database
                .SqlQuery<CedisOpcionResponse>($@"
                    SELECT
                        LTRIM(RTRIM(w.code))    AS Code,
                        ISNULL(MAX(w.name), '') AS Name
                    FROM relWarehouseWithDepartment rwd
                    INNER JOIN starnet_warehouses w ON w.id = rwd.warehouseId
                    WHERE rwd.departmentId = {id}
                      AND rwd.is_active = 1
                      AND rwd.is_direct_sale = 0
                      AND ISNULL(w.sales_enabled, 0) = 1
                    GROUP BY LTRIM(RTRIM(w.code))
                    ORDER BY LTRIM(RTRIM(w.code))")
                .ToListAsync();

            // Una sucursal sin almacenes ligados (en producción, Sucursal Peru) usa los compartidos.
            if (deLaSucursal.Count > 0)
                return deLaSucursal;
        }

        // Sin sucursal: los almacenes compartidos (ligados a más de una sucursal). Así no
        // salen las bodegas propias de una sola sucursal (Ramon Corona, Bruselas, ...).
        return await _context.Database
            .SqlQuery<CedisOpcionResponse>($@"
                SELECT
                    LTRIM(RTRIM(w.code))    AS Code,
                    ISNULL(MAX(w.name), '') AS Name
                FROM relWarehouseWithDepartment rwd
                INNER JOIN starnet_warehouses w ON w.id = rwd.warehouseId
                WHERE rwd.is_active = 1
                  AND rwd.is_direct_sale = 0
                  AND ISNULL(w.sales_enabled, 0) = 1
                GROUP BY LTRIM(RTRIM(w.code))
                HAVING COUNT(DISTINCT rwd.departmentId) > 1
                ORDER BY LTRIM(RTRIM(w.code))")
            .ToListAsync();
    }

    public async Task<VendedorInfo?> GetVendedorAsync(string sellerCode)
    {
        // Si el código se repite, gana el usuario más reciente.
        return await _context.Database
            .SqlQuery<VendedorInfo>($@"
                SELECT TOP 1
                    u.idUsuario AS Id,
                    LTRIM(RTRIM(u.code_seller)) AS Code,
                    LTRIM(RTRIM(ISNULL(u.vchNombre, '') + ' ' + ISNULL(u.vchApellidos, ''))) AS Name
                FROM catUsers u
                WHERE LTRIM(RTRIM(u.code_seller)) = {sellerCode}
                  AND u.idEstatus = 1
                ORDER BY u.idUsuario DESC")
            .FirstOrDefaultAsync();
    }

    public async Task<bool> ExisteCuponAsync(string code)
    {
        var total = await _context.Database
            .SqlQuery<int>($@"
                SELECT COUNT(1) AS [Value]
                FROM request_quotation_coupons
                WHERE external_code = {code}
                  AND cancelled_at IS NULL")
            .FirstOrDefaultAsync();

        return total > 0;
    }

    public async Task<string?> GetFolioPorPedidoAsync(string orderNo)
    {
        return await _context.Database
            .SqlQuery<string>($@"
                SELECT TOP 1 ISNULL(folio, CAST(id AS varchar(20))) AS [Value]
                FROM request_quotation
                WHERE external_order_no = {orderNo}")
            .FirstOrDefaultAsync();
    }

    public async Task<IReadOnlyList<string>> GetAlmacenesExistentesAsync(string codigos)
    {
        return await _context.Database
            .SqlQuery<string>($@"
                SELECT DISTINCT w.code AS [Value]
                FROM starnet_warehouses w
                JOIN STRING_SPLIT({codigos}, ',') sp ON sp.value = w.code")
            .ToListAsync();
    }

    public async Task<PreOrdenResponse> CrearAsync(CrearPreOrdenRequest request, PreOrdenDatosResueltos resueltos)
    {
        var total = request.Items.Sum(i => i.Quantity * i.UnitPrice);
        var warehouseCodes = UnirCodigos(request.Warehouses.Select(w => w.Code));

        await using var transaction = await _context.Database.BeginTransactionAsync();

        // OUTPUT ... INTO una variable de tabla: necesario porque en producción la tabla
        // request_quotation tiene triggers habilitados, y SQL Server no permite OUTPUT
        // sin INTO cuando la tabla destino tiene triggers (Error 334).
        var ids = await _context.Database
            .SqlQuery<int>($@"
                SET NOCOUNT ON;
                DECLARE @IdsInsertados TABLE (Value INT);
                INSERT INTO request_quotation
                    (customer_code, email, telefono, notas, total, estatus, created_at,
                     branch_code, department_id, delivery_method, delivery_service_id, fletera_code,
                     payment_schedule, branch_note,
                     coupon_discount, warehouse_group, warehouse_codes,
                     external_order_no, external_order_date, pickup_warehouse_code, seller_id)
                OUTPUT INSERTED.id INTO @IdsInsertados(Value)
                VALUES ({request.CustomerCode}, {request.Email}, {request.Phone}, {request.Notes},
                        {total}, 'PENDIENTE', GETDATE(),
                        {resueltos.BranchCode}, {resueltos.DepartmentId}, {resueltos.DeliveryMethod},
                        {resueltos.DeliveryServiceId}, {resueltos.FleteraCode},
                        {request.PaymentSchedule}, {request.BranchNote},
                        {resueltos.CouponDiscount}, {resueltos.WarehouseGroup}, {warehouseCodes},
                        {request.OrderNo?.Trim()}, {request.OrderDate}, {resueltos.PickupWarehouseCode}, {resueltos.SellerId});
                SELECT Value FROM @IdsInsertados;")
            .ToListAsync();

        var preOrdenId = ids.First();

        // Folio legible: código de cliente + id secuencial (único), p. ej. C00123-00012.
        var folio = $"{request.CustomerCode}-{preOrdenId:D5}";
        await _context.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE request_quotation SET folio = {folio} WHERE id = {preOrdenId}");

        foreach (var item in request.Items)
        {
            var amount = item.Quantity * item.UnitPrice;
            var itemWarehouseCodes = UnirCodigos(item.WarehouseCodes);

            await _context.Database.ExecuteSqlInterpolatedAsync($@"
                INSERT INTO request_quotation_items
                    (request_id, product_code, cantidad, precio_unitario, importe, warehouse_codes)
                VALUES ({preOrdenId}, {item.ProductCode},
                        {item.Quantity}, {item.UnitPrice}, {amount}, {itemWarehouseCodes})");
        }

        var direccion = request.ShippingAddress;
        if (direccion != null)
        {
            await _context.Database.ExecuteSqlInterpolatedAsync($@"
                INSERT INTO request_quotation_address
                    (request_id, recipient, telefono, codigo_postal, domicilio,
                     colonia, municipio, estado, referencias, business_name, tax_id)
                VALUES ({preOrdenId}, {direccion.Recipient}, {direccion.Phone}, {direccion.PostalCode},
                        {direccion.Street}, {direccion.Neighborhood}, {direccion.City},
                        {direccion.State}, {direccion.References},
                        {direccion.BusinessName}, {direccion.TaxId})");
        }

        foreach (var pago in resueltos.Payments)
        {
            await _context.Database.ExecuteSqlInterpolatedAsync($@"
                INSERT INTO request_quotation_payments
                    (request_id, payment_method, payment_form_id, amount, payment_date)
                VALUES ({preOrdenId}, {pago.Method}, {pago.PaymentFormId},
                        {pago.Amount}, {pago.PaymentDate})");
        }

        // El cupón solo se guarda: el ERP lo crea en Kingdee y lo aplica como pago
        // cuando la cotización pasa a estatus 29.
        foreach (var cupon in request.Coupons)
        {
            await _context.Database.ExecuteSqlInterpolatedAsync($@"
                INSERT INTO request_quotation_coupons
                    (request_id, external_code, face_value, min_total, valid_from, valid_until,
                     scope_count, scope_total)
                VALUES ({preOrdenId}, {cupon.Code.Trim()}, {cupon.FaceValue}, {cupon.MinTotal},
                        {cupon.ValidFrom?.Date}, {cupon.ValidUntil?.Date},
                        {cupon.ScopeCount}, {cupon.ScopeTotal})");
        }

        await transaction.CommitAsync();

        // Re-lectura para devolver el registro tal cual quedó persistido (id, created_at, etc.).
        return (await GetByIdAsync(preOrdenId))!;
    }

    public async Task<IReadOnlyList<PreOrdenResumenResponse>> GetAllAsync(string? estatus, string? orderNo = null)
    {
        var filtro = string.IsNullOrWhiteSpace(estatus) ? null : estatus.Trim().ToUpper();
        var pedido = string.IsNullOrWhiteSpace(orderNo) ? null : orderNo.Trim();

        return await _context.Database
            .SqlQuery<PreOrdenResumenResponse>($@"
                SELECT
                    p.id                       AS Id,
                    p.folio                    AS Folio,
                    p.external_order_no        AS OrderNo,
                    p.customer_code            AS CustomerCode,
                    p.estatus                  AS Status,
                    p.is_approved              AS IsApproved,
                    p.total                    AS Total,
                    ISNULL(COUNT(pi.id), 0)    AS TotalItems,
                    p.created_at               AS CreatedAt
                FROM request_quotation p
                LEFT JOIN request_quotation_items pi ON pi.request_id = p.id
                WHERE ({filtro} IS NULL OR p.estatus = {filtro})
                  AND ({pedido} IS NULL OR p.external_order_no = {pedido})
                GROUP BY p.id, p.folio, p.external_order_no, p.customer_code, p.estatus, p.is_approved, p.total, p.created_at
                ORDER BY p.created_at DESC")
            .ToListAsync();
    }

    public async Task<IReadOnlyList<PreOrdenMetricasResponse>> GetMetricasAsync(string? estatus)
    {
        var filtro = string.IsNullOrWhiteSpace(estatus) ? null : estatus.Trim().ToUpper();

        var cabeceras = await _context.Database
            .SqlQuery<PreOrdenMetricasRow>($@"
                SELECT
                    p.id                            AS Id,
                    p.folio                         AS Folio,
                    p.customer_code                 AS CustomerCode,
                    ISNULL(c.name, '')              AS CustomerName,
                    p.estatus                       AS Status,
                    p.is_approved                   AS IsApproved,
                    ISNULL(COUNT(pi.id), 0)         AS RequestedItemsCount,
                    ISNULL(SUM(pi.cantidad), 0)     AS RequestedQuantity,
                    ISNULL(SUM(pi.importe), 0)      AS RequestedAmount,
                    CASE WHEN p.is_approved = 1 THEN ISNULL(SUM(pi.cantidad), 0) ELSE 0 END AS ConfirmedQuantity,
                    CASE WHEN p.is_approved = 1 THEN ISNULL(SUM(pi.importe), 0) ELSE 0 END AS ConfirmedAmount,
                    p.created_at                    AS CreatedAt
                FROM request_quotation p
                LEFT JOIN customers c ON c.customer_code = p.customer_code
                LEFT JOIN request_quotation_items pi ON pi.request_id = p.id
                WHERE ({filtro} IS NULL OR p.estatus = {filtro})
                GROUP BY p.id, p.folio, p.customer_code, c.name, p.estatus, p.is_approved, p.created_at
                ORDER BY p.created_at DESC")
            .ToListAsync();

        if (cabeceras.Count == 0)
            return [];

        var requestIds = string.Join(",", cabeceras.Select(c => c.Id));

        var items = await _context.Database
            .SqlQuery<PreOrdenMetricItemRow>($@"
                SELECT
                    pi.id                           AS Id,
                    p.id                            AS RequestId,
                    pi.product_code                 AS ProductCode,
                    pi.cantidad                     AS RequestedQuantity,
                    pi.importe                      AS RequestedAmount,
                    CASE WHEN p.is_approved = 1 THEN pi.cantidad ELSE 0 END AS ConfirmedQuantity,
                    CASE WHEN p.is_approved = 1 THEN pi.importe ELSE 0 END AS ConfirmedAmount
                FROM request_quotation_items pi
                INNER JOIN request_quotation p ON p.id = pi.request_id
                JOIN STRING_SPLIT({requestIds}, ',') sp ON sp.value = pi.request_id
                ORDER BY pi.request_id, pi.id")
            .ToListAsync();

        var itemsPorRequest = items
            .GroupBy(i => i.RequestId)
            .ToDictionary(g => g.Key, g => g.Select(i => new PreOrdenMetricItemResponse
            {
                Id = i.Id,
                ProductCode = i.ProductCode,
                RequestedQuantity = i.RequestedQuantity,
                RequestedAmount = i.RequestedAmount,
                ConfirmedQuantity = i.ConfirmedQuantity,
                ConfirmedAmount = i.ConfirmedAmount
            }).ToList());

        return cabeceras
            .Select(c => new PreOrdenMetricasResponse
            {
                Id = c.Id,
                Folio = c.Folio,
                CustomerCode = c.CustomerCode,
                CustomerName = c.CustomerName,
                Status = c.Status,
                IsApproved = c.IsApproved,
                RequestedItemsCount = c.RequestedItemsCount,
                RequestedQuantity = c.RequestedQuantity,
                RequestedAmount = c.RequestedAmount,
                ConfirmedQuantity = c.ConfirmedQuantity,
                ConfirmedAmount = c.ConfirmedAmount,
                CreatedAt = c.CreatedAt,
                Items = itemsPorRequest.TryGetValue(c.Id, out var metricItems)
                    ? metricItems
                    : []
            })
            .ToList();
    }

    public async Task<PreOrdenResponse?> GetByIdAsync(int id)
    {
        var cabecera = (await ConsultarCabecerasAsync(id: id, estatus: null)).FirstOrDefault();

        if (cabecera == null)
            return null;

        var itemRows = await _context.Database
            .SqlQuery<PreOrdenItemRow>($@"
                SELECT
                    request_id      AS RequestId,
                    id              AS Id,
                    product_code    AS ProductCode,
                    cantidad        AS Quantity,
                    precio_unitario AS UnitPrice,
                    importe         AS Amount,
                    warehouse_codes AS WarehouseCodes
                FROM request_quotation_items
                WHERE request_id = {id}
                ORDER BY id")
            .ToListAsync();

        var items = itemRows
            .Select(r => new PreOrdenItemResponse
            {
                Id = r.Id,
                ProductCode = r.ProductCode,
                Quantity = r.Quantity,
                UnitPrice = r.UnitPrice,
                Amount = r.Amount,
                WarehouseCodes = SepararCodigos(r.WarehouseCodes)
            })
            .ToList();

        var stockRows = await ConsultarStockAsync(requestId: id, estatus: null);
        EnriquecerItems(id, items, stockRows);

        var preOrden = MapearCabecera(cabecera, items);
        await CompletarDireccionYPagosAsync([preOrden]);

        return preOrden;
    }

    public async Task<IReadOnlyList<PreOrdenResponse>> GetAllDetalladoAsync(string? estatus)
    {
        var filtro = string.IsNullOrWhiteSpace(estatus) ? null : estatus.Trim().ToUpper();

        var cabeceras = await ConsultarCabecerasAsync(id: null, estatus: filtro);

        if (cabeceras.Count == 0)
            return [];

        var itemRows = await _context.Database
            .SqlQuery<PreOrdenItemRow>($@"
                SELECT
                    ri.request_id     AS RequestId,
                    ri.id             AS Id,
                    ri.product_code   AS ProductCode,
                    ri.cantidad       AS Quantity,
                    ri.precio_unitario AS UnitPrice,
                    ri.importe        AS Amount,
                    ri.warehouse_codes AS WarehouseCodes
                FROM request_quotation_items ri
                JOIN request_quotation rq ON rq.id = ri.request_id
                WHERE ({filtro} IS NULL OR rq.estatus = {filtro})
                ORDER BY ri.request_id, ri.id")
            .ToListAsync();

        // Un solo golpe de stock para todos los items de todas las pre-órdenes.
        var stockRows = await ConsultarStockAsync(requestId: null, estatus: filtro);

        var itemsPorRequest = itemRows
            .GroupBy(r => r.RequestId)
            .ToDictionary(
                g => g.Key,
                g => g.Select(r => new PreOrdenItemResponse
                {
                    Id = r.Id,
                    ProductCode = r.ProductCode,
                    Quantity = r.Quantity,
                    UnitPrice = r.UnitPrice,
                    Amount = r.Amount,
                    WarehouseCodes = SepararCodigos(r.WarehouseCodes)
                }).ToList());

        var resultado = new List<PreOrdenResponse>(cabeceras.Count);
        foreach (var cabecera in cabeceras)
        {
            var items = itemsPorRequest.TryGetValue(cabecera.Id, out var lista) ? lista : [];
            EnriquecerItems(cabecera.Id, items, stockRows);

            resultado.Add(MapearCabecera(cabecera, items));
        }

        await CompletarDireccionYPagosAsync(resultado);

        return resultado;
    }

    // ---- GET /api/preorders/status ----
    // La cotización de una pre-orden está en rel_preorder_quotation (una por ciudad); las
    // primeras pre-órdenes solo la guardaron en request_quotation.quote_id, por eso cada
    // consulta arma "links" con las dos fuentes.

    public async Task<IReadOnlyList<int>> GetPreOrderIdsWithActivitySinceAsync(DateTime since)
    {
        return await _context.Database
            .SqlQuery<int>($@"
                WITH links AS (
                    SELECT r.request_id, r.quote_id FROM rel_preorder_quotation r
                    UNION ALL
                    SELECT rq.id, rq.quote_id FROM request_quotation rq
                    WHERE rq.quote_id IS NOT NULL
                      AND NOT EXISTS (SELECT 1 FROM rel_preorder_quotation r WHERE r.request_id = rq.id)
                )
                SELECT l.request_id AS [Value]
                FROM links l
                JOIN quotation q ON q.id = l.quote_id
                WHERE q.updated_at >= {since}
                UNION
                SELECT l.request_id
                FROM links l
                JOIN startnet_sales_orders_picking_assignment pa ON pa.order_id = l.quote_id
                WHERE pa.created_asig >= {since} OR pa.process_asig_order >= {since} OR pa.end_asig_order >= {since}
                   OR pa.created_val_asig >= {since} OR pa.end_val_order >= {since}
                   OR pa.created_emp_asig >= {since} OR pa.process_emp_order >= {since}
                   OR pa.end_emp_order >= {since} OR pa.end_val_emp_order >= {since}
                UNION
                SELECT l.request_id
                FROM links l
                JOIN (SELECT DISTINCT i.order_id
                      FROM startnet_sales_order_incidence i
                      WHERE i.created_at >= {since}) i ON i.order_id = l.quote_id
                UNION
                SELECT c.request_id
                FROM request_quotation_cancellations c
                WHERE c.cancelled_at >= {since}")
            .ToListAsync();
    }

    public async Task<IReadOnlyList<PreOrderStatusHeaderRow>> GetPreOrderStatusHeadersAsync(
        string? orderNos, string? folios, string? estatus, DateTime? since, string? activeIds,
        DateTime? createdFrom, DateTime? createdTo, int offset, int pageSize)
    {
        return await _context.Database
            .SqlQuery<PreOrderStatusHeaderRow>($@"
                SELECT
                    rq.id                  AS Id,
                    rq.folio               AS Folio,
                    rq.external_order_no   AS OrderNo,
                    rq.external_order_date AS OrderDate,
                    ISNULL(rq.customer_code, '') AS CustomerCode,
                    rq.branch_code         AS BranchCode,
                    rq.delivery_method     AS DeliveryMethod,
                    ISNULL(rq.estatus, '') AS Status,
                    rq.created_at          AS CreatedAt,
                    rq.updated_at          AS UpdatedAt,
                    c.cancelled_at         AS CancelledAt,
                    c.reason               AS CancelReason,
                    COUNT(*) OVER ()       AS TotalRecords
                FROM request_quotation rq
                OUTER APPLY (SELECT TOP 1 x.cancelled_at, x.reason
                             FROM request_quotation_cancellations x
                             WHERE x.request_id = rq.id
                             ORDER BY x.cancelled_at DESC, x.id DESC) c
                WHERE ({orderNos} IS NULL OR CHARINDEX(',' + LTRIM(RTRIM(rq.external_order_no)) + ',', {orderNos}) > 0)
                  AND ({folios} IS NULL OR CHARINDEX(',' + LTRIM(RTRIM(rq.folio)) + ',', {folios}) > 0)
                  AND ({estatus} IS NULL OR rq.estatus = {estatus})
                  AND ({createdFrom} IS NULL OR rq.created_at >= {createdFrom})
                  AND ({createdTo} IS NULL OR rq.created_at < {createdTo})
                  AND ({since} IS NULL
                       OR rq.created_at >= {since}
                       OR rq.updated_at >= {since}
                       OR CHARINDEX(',' + CAST(rq.id AS varchar(12)) + ',', ISNULL({activeIds}, '')) > 0)
                ORDER BY rq.id DESC
                OFFSET {offset} ROWS FETCH NEXT {pageSize} ROWS ONLY")
            .ToListAsync();
    }

    public async Task<IReadOnlyList<PreOrderStatusWarehouseRow>> GetPreOrderStatusWarehousesAsync(string preOrderIds)
    {
        return await _context.Database
            .SqlQuery<PreOrderStatusWarehouseRow>($@"
                WITH links AS (
                    SELECT r.request_id, r.quote_id, r.city FROM rel_preorder_quotation r
                    UNION ALL
                    SELECT rq.id, rq.quote_id, NULL FROM request_quotation rq
                    WHERE rq.quote_id IS NOT NULL
                      AND NOT EXISTS (SELECT 1 FROM rel_preorder_quotation r WHERE r.request_id = rq.id)
                )
                SELECT
                    l.request_id           AS PreOrderId,
                    q.id                   AS QuoteId,
                    ISNULL(q.billCode, '') AS QuotationFolio,
                    l.city                 AS City,
                    q.status_id            AS QuoteStatusId,
                    qs.name                AS QuoteStatusName,
                    q.updated_at           AS QuoteUpdatedAt,
                    pa.warehouseId         AS WarehouseId,
                    LTRIM(RTRIM(w.code))   AS WarehouseCode,
                    w.name                 AS WarehouseName,
                    pa.status_id           AS StatusId,
                    ps.name                AS StatusName,
                    pa.created_asig        AS AssignedAt,
                    pa.process_asig_order  AS PickingStartedAt,
                    pa.end_asig_order      AS PickedAt,
                    pa.end_val_order       AS SecurityCheckedAt,
                    pa.process_emp_order   AS PackingStartedAt,
                    pa.end_emp_order       AS PackedAt,
                    pa.end_val_emp_order   AS PackingCheckedAt,
                    pa.Boxes               AS Boxes
                FROM links l
                JOIN quotation q ON q.id = l.quote_id
                LEFT JOIN startnet_sales_orders_status qs ON qs.id = q.status_id
                LEFT JOIN startnet_sales_orders_picking_assignment pa ON pa.order_id = q.id
                LEFT JOIN starnet_warehouses w ON w.id = pa.warehouseId
                LEFT JOIN startnet_sales_orders_status ps ON ps.id = pa.status_id
                WHERE CHARINDEX(',' + CAST(l.request_id AS varchar(12)) + ',', {preOrderIds}) > 0
                ORDER BY l.request_id, q.id, w.code")
            .ToListAsync();
    }

    public async Task<IReadOnlyList<PreOrderStatusItemRow>> GetPreOrderStatusItemsAsync(string preOrderIds)
    {
        // El carrito guarda code = 0: el SKU sale de starnet_products por prod_id. amount es lo
        // que le toca surtir al almacén (lo surtido real queda en el traspaso).
        return await _context.Database
            .SqlQuery<PreOrderStatusItemRow>($@"
                WITH links AS (
                    SELECT r.request_id, r.quote_id FROM rel_preorder_quotation r
                    UNION ALL
                    SELECT rq.id, rq.quote_id FROM request_quotation rq
                    WHERE rq.quote_id IS NOT NULL
                      AND NOT EXISTS (SELECT 1 FROM rel_preorder_quotation r WHERE r.request_id = rq.id)
                )
                SELECT
                    c.order_id                    AS QuoteId,
                    ISNULL(c.almacen_id, 0)       AS WarehouseId,
                    LTRIM(RTRIM(w.code))          AS WarehouseCode,
                    w.name                        AS WarehouseName,
                    ISNULL(LTRIM(RTRIM(sp.code)), '') AS Sku,
                    SUM(ISNULL(c.amount, 0))      AS Quantity
                FROM startnet_sales_orders_cart c
                LEFT JOIN starnet_products sp ON sp.id = c.prod_id
                LEFT JOIN starnet_warehouses w ON w.id = c.almacen_id
                WHERE c.order_id IN (SELECT l.quote_id FROM links l
                                     WHERE CHARINDEX(',' + CAST(l.request_id AS varchar(12)) + ',', {preOrderIds}) > 0)
                GROUP BY c.order_id, c.almacen_id, w.code, w.name, sp.code
                ORDER BY c.order_id, w.code, Sku")
            .ToListAsync();
    }

    public async Task<IReadOnlyList<PreOrderStatusActivityRow>> GetPreOrderStatusActivityAsync(string preOrderIds)
    {
        // La bitácora no tiene índice por order_id: una sola lectura para toda la página.
        return await _context.Database
            .SqlQuery<PreOrderStatusActivityRow>($@"
                WITH links AS (
                    SELECT r.request_id, r.quote_id FROM rel_preorder_quotation r
                    UNION ALL
                    SELECT rq.id, rq.quote_id FROM request_quotation rq
                    WHERE rq.quote_id IS NOT NULL
                      AND NOT EXISTS (SELECT 1 FROM rel_preorder_quotation r WHERE r.request_id = rq.id)
                )
                SELECT i.order_id AS QuoteId, MAX(i.created_at) AS LastEventAt
                FROM startnet_sales_order_incidence i
                WHERE i.order_id IN (SELECT l.quote_id FROM links l
                                     WHERE CHARINDEX(',' + CAST(l.request_id AS varchar(12)) + ',', {preOrderIds}) > 0)
                GROUP BY i.order_id")
            .ToListAsync();
    }

    /// <summary>
    /// Cabeceras de pre-orden por id o por estatus, con el nombre de la sucursal desde
    /// <c>departments</c>.
    /// </summary>
    private async Task<List<PreOrdenCabeceraRow>> ConsultarCabecerasAsync(int? id, string? estatus)
    {
        return await _context.Database
            .SqlQuery<PreOrdenCabeceraRow>($@"
                SELECT
                    rq.id               AS Id,
                    rq.folio            AS Folio,
                    rq.customer_code    AS CustomerCode,
                    rq.email            AS Email,
                    rq.telefono         AS Phone,
                    rq.notas            AS Notes,
                    rq.estatus          AS Status,
                    rq.is_approved      AS IsApproved,
                    rq.total            AS Total,
                    rq.created_at       AS CreatedAt,
                    rq.branch_code      AS BranchCode,
                    d.name              AS BranchName,
                    rq.delivery_method  AS DeliveryMethod,
                    rq.delivery_service_id AS DeliveryServiceId,
                    dsc.name            AS DeliveryServiceName,
                    rq.fletera_code     AS FleteraCode,
                    rq.payment_schedule AS PaymentSchedule,
                    rq.branch_note      AS BranchNote,
                    rq.external_order_no   AS OrderNo,
                    rq.external_order_date AS OrderDate,
                    rq.warehouse_group  AS WarehouseGroup,
                    rq.warehouse_codes  AS WarehouseCodes,
                    rq.coupon_discount  AS CouponDiscount,
                    rq.pickup_warehouse_code AS PickupWarehouseCode,
                    pw.name             AS PickupWarehouseName,
                    LTRIM(RTRIM(su.code_seller)) AS SellerCode,
                    LTRIM(RTRIM(ISNULL(su.vchNombre, '') + ' ' + ISNULL(su.vchApellidos, ''))) AS SellerName
                FROM request_quotation rq
                LEFT JOIN departments d ON d.id = rq.department_id
                LEFT JOIN delivery_services_config dsc ON dsc.Id = rq.delivery_service_id
                OUTER APPLY (SELECT TOP 1 w.name FROM starnet_warehouses w
                              WHERE rq.pickup_warehouse_code IS NOT NULL
                                AND LTRIM(RTRIM(w.code)) = rq.pickup_warehouse_code) pw
                LEFT JOIN catUsers su ON su.idUsuario = rq.seller_id
                WHERE ({id} IS NULL OR rq.id = {id})
                  AND ({estatus} IS NULL OR rq.estatus = {estatus})
                ORDER BY rq.created_at DESC")
            .ToListAsync();
    }

    private static PreOrdenResponse MapearCabecera(PreOrdenCabeceraRow c, List<PreOrdenItemResponse> items) => new()
    {
        Id = c.Id,
        Folio = c.Folio,
        CustomerCode = c.CustomerCode,
        Email = c.Email,
        Phone = c.Phone,
        Notes = c.Notes,
        Status = c.Status,
        IsApproved = c.IsApproved,
        Total = c.Total,
        CreatedAt = c.CreatedAt,
        BranchCode = c.BranchCode,
        BranchName = c.BranchName,
        DeliveryMethod = c.DeliveryMethod,
        DeliveryServiceId = c.DeliveryServiceId,
        DeliveryServiceName = c.DeliveryServiceName,
        FleteraCode = c.FleteraCode,
        PaymentSchedule = c.PaymentSchedule,
        BranchNote = c.BranchNote,
        OrderNo = c.OrderNo,
        OrderDate = c.OrderDate,
        WarehouseGroup = c.WarehouseGroup,
        WarehouseCodes = SepararCodigos(c.WarehouseCodes),
        CouponDiscount = c.CouponDiscount,
        PickupWarehouseCode = c.PickupWarehouseCode,
        PickupWarehouseName = c.PickupWarehouseName,
        SellerCode = c.SellerCode,
        SellerName = c.SellerName,
        Items = items
    };

    /// <summary>Códigos de almacén separados por coma; null si no viene ninguno.</summary>
    private static string? UnirCodigos(IEnumerable<string>? codigos)
    {
        var limpios = (codigos ?? [])
            .Where(c => !string.IsNullOrWhiteSpace(c))
            .Select(c => c.Trim())
            .Distinct()
            .ToList();

        return limpios.Count == 0 ? null : string.Join(",", limpios);
    }

    /// <summary>"80103,80104" => ["80103", "80104"].</summary>
    private static List<string> SepararCodigos(string? codigos) =>
        string.IsNullOrWhiteSpace(codigos)
            ? []
            : codigos.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();

    /// <summary>Carga en un solo golpe la dirección de entrega, los pagos y los cupones de las pre-órdenes.</summary>
    private async Task CompletarDireccionYPagosAsync(List<PreOrdenResponse> preOrdenes)
    {
        if (preOrdenes.Count == 0)
            return;

        var requestIds = string.Join(",", preOrdenes.Select(p => p.Id));

        var direcciones = await _context.Database
            .SqlQuery<DireccionRow>($@"
                SELECT
                    a.request_id    AS RequestId,
                    a.recipient     AS Recipient,
                    a.telefono      AS Phone,
                    a.codigo_postal AS PostalCode,
                    a.domicilio     AS Street,
                    a.colonia       AS Neighborhood,
                    a.municipio     AS City,
                    a.estado        AS State,
                    a.referencias   AS [References],
                    a.business_name AS BusinessName,
                    a.tax_id        AS TaxId
                FROM request_quotation_address a
                JOIN STRING_SPLIT({requestIds}, ',') sp ON sp.value = a.request_id")
            .ToListAsync();

        var pagos = await _context.Database
            .SqlQuery<PagoRow>($@"
                SELECT
                    p.request_id      AS RequestId,
                    p.payment_method  AS Method,
                    p.payment_form_id AS PaymentFormId,
                    p.amount          AS Amount,
                    CAST(p.payment_date AS datetime) AS PaymentDate
                FROM request_quotation_payments p
                JOIN STRING_SPLIT({requestIds}, ',') sp ON sp.value = p.request_id
                ORDER BY p.request_id, p.id")
            .ToListAsync();

        var cupones = await _context.Database
            .SqlQuery<CuponRow>($@"
                SELECT
                    c.request_id    AS RequestId,
                    c.external_code AS Code,
                    c.face_value    AS FaceValue,
                    c.min_total     AS MinTotal,
                    CAST(c.valid_from AS datetime)  AS ValidFrom,
                    CAST(c.valid_until AS datetime) AS ValidUntil,
                    c.scope_count   AS ScopeCount,
                    c.scope_total   AS ScopeTotal,
                    c.kd_code       AS KingdeeCode,
                    CAST(CASE WHEN c.payment_id IS NULL THEN 0 ELSE 1 END AS bit) AS Applied,
                    CAST(CASE WHEN c.cancelled_at IS NULL THEN 0 ELSE 1 END AS bit) AS Cancelled
                FROM request_quotation_coupons c
                JOIN STRING_SPLIT({requestIds}, ',') sp ON sp.value = c.request_id
                ORDER BY c.request_id, c.id")
            .ToListAsync();

        var direccionPorRequest = direcciones.ToDictionary(d => d.RequestId);
        var pagosPorRequest = pagos.ToLookup(p => p.RequestId);
        var cuponesPorRequest = cupones.ToLookup(c => c.RequestId);

        foreach (var preOrden in preOrdenes)
        {
            if (direccionPorRequest.TryGetValue(preOrden.Id, out var d))
            {
                preOrden.ShippingAddress = new ShippingAddressResponse
                {
                    Recipient = d.Recipient,
                    Phone = d.Phone,
                    PostalCode = d.PostalCode,
                    Street = d.Street,
                    Neighborhood = d.Neighborhood,
                    City = d.City,
                    State = d.State,
                    References = d.References,
                    BusinessName = d.BusinessName,
                    TaxId = d.TaxId
                };
            }

            preOrden.Payments = pagosPorRequest[preOrden.Id]
                .Select(p => new PreOrdenPagoResponse
                {
                    Method = p.Method,
                    PaymentFormId = p.PaymentFormId,
                    Amount = p.Amount,
                    PaymentDate = p.PaymentDate
                })
                .ToList();

            preOrden.Coupons = cuponesPorRequest[preOrden.Id]
                .Select(c => new PreOrdenCuponResponse
                {
                    Code = c.Code,
                    FaceValue = c.FaceValue,
                    MinTotal = c.MinTotal,
                    ValidFrom = c.ValidFrom,
                    ValidUntil = c.ValidUntil,
                    ScopeCount = c.ScopeCount,
                    ScopeTotal = c.ScopeTotal,
                    KingdeeCode = c.KingdeeCode,
                    Applied = c.Applied,
                    Cancelled = c.Cancelled
                })
                .ToList();
        }
    }

    /// <summary>
    /// Stock entregable por almacén de venta (sales_enabled = 1) para los items de una
    /// pre-orden (<paramref name="requestId"/>) o de todas las de un estatus. Se une
    /// directamente contra los items (matcheando por código o SKU) para no depender de
    /// la expansión de listas en IN (...), que EF no realiza aquí.
    /// </summary>
    private async Task<List<StockAlmacenRow>> ConsultarStockAsync(int? requestId, string? estatus)
    {
        return await _context.Database
            .SqlQuery<StockAlmacenRow>($@"
                SELECT
                    ri.request_id   AS RequestId,
                    ri.product_code AS ProductCode,
                    w.id            AS AlmacenId,
                    w.name          AS Almacen,
                    SUM(i.deliverable_qty) AS StockDisponible
                FROM request_quotation_items ri
                JOIN request_quotation   rq ON rq.id = ri.request_id
                JOIN starnet_products    p ON (p.code = ri.product_code OR p.spec = ri.product_code)
                JOIN starnet_inventories i ON i.product_id = p.id
                JOIN starnet_warehouses  w ON w.id = i.warehouse_id
                WHERE w.sales_enabled = 1
                  AND ({requestId} IS NULL OR ri.request_id = {requestId})
                  AND ({estatus} IS NULL OR rq.estatus = {estatus})
                GROUP BY ri.request_id, ri.product_code, w.id, w.name
                HAVING SUM(i.deliverable_qty) > 0")
            .ToListAsync();
    }

    /// <summary>
    /// Completa cada item con el desglose de existencias por almacén, la cantidad
    /// cubierta, la faltante (agotada) y una sugerencia de reparto (greedy: del almacén
    /// con más stock al que menos).
    /// </summary>
    private static void EnriquecerItems(
        int requestId, List<PreOrdenItemResponse> items, List<StockAlmacenRow> stockRows)
    {
        foreach (var item in items)
        {
            var almacenes = stockRows
                .Where(r => r.RequestId == requestId && r.ProductCode == item.ProductCode)
                .GroupBy(r => new { r.AlmacenId, r.Almacen })
                .Select(g => new StockAlmacenResponse
                {
                    AlmacenId = g.Key.AlmacenId,
                    Almacen = g.Key.Almacen,
                    StockDisponible = g.Sum(x => x.StockDisponible)
                })
                .OrderByDescending(a => a.StockDisponible)
                .ToList();

            var stockTotal = almacenes.Sum(a => a.StockDisponible);
            var cubierta = Math.Min(item.Quantity, stockTotal);

            // Reparto greedy: llena desde el almacén con más stock.
            var restante = cubierta;
            foreach (var almacen in almacenes)
            {
                if (restante <= 0)
                    break;

                var surtir = Math.Min(restante, almacen.StockDisponible);
                almacen.CantidadSurtir = surtir;
                restante -= surtir;
            }

            item.StockDisponible = stockTotal;
            item.CantidadCubierta = cubierta;
            item.CantidadAgotada = item.Quantity - cubierta;
            item.Almacenes = almacenes;
            item.EstadoSurtido = CalcularEstadoSurtido(item.Quantity, stockTotal, almacenes);
        }
    }

    private static string CalcularEstadoSurtido(
        int solicitado, int stockTotal, List<StockAlmacenResponse> almacenes)
    {
        if (stockTotal <= 0)
            return "SIN_STOCK";

        if (stockTotal < solicitado)
            return "AGOTADO_PARCIAL";

        // Hay stock suficiente: ¿lo cubre un solo almacén o hay que distribuir?
        return almacenes.Any(a => a.StockDisponible >= solicitado)
            ? "CUBIERTA"
            : "DISTRIBUIR";
    }

    private sealed class PreOrdenItemRow
    {
        public int RequestId { get; set; }
        public int Id { get; set; }
        public string ProductCode { get; set; } = string.Empty;
        public int Quantity { get; set; }
        public decimal UnitPrice { get; set; }
        public decimal Amount { get; set; }
        public string? WarehouseCodes { get; set; }
    }

    private sealed class StockAlmacenRow
    {
        public int RequestId { get; set; }
        public string ProductCode { get; set; } = string.Empty;
        public int AlmacenId { get; set; }
        public string Almacen { get; set; } = string.Empty;
        public int StockDisponible { get; set; }
    }

    private sealed class PreOrdenCabeceraRow
    {
        public int Id { get; set; }
        public string Folio { get; set; } = string.Empty;
        public string CustomerCode { get; set; } = string.Empty;
        public string? Email { get; set; }
        public string? Phone { get; set; }
        public string? Notes { get; set; }
        public string Status { get; set; } = string.Empty;
        public bool IsApproved { get; set; }
        public decimal Total { get; set; }
        public DateTime CreatedAt { get; set; }
        public string? BranchCode { get; set; }
        public string? BranchName { get; set; }
        public string? DeliveryMethod { get; set; }
        public int? DeliveryServiceId { get; set; }
        public string? DeliveryServiceName { get; set; }
        public string? FleteraCode { get; set; }
        public string? PaymentSchedule { get; set; }
        public string? BranchNote { get; set; }
        public string? OrderNo { get; set; }
        public DateTime? OrderDate { get; set; }
        public string? WarehouseGroup { get; set; }
        public string? WarehouseCodes { get; set; }
        public decimal? CouponDiscount { get; set; }
        public string? PickupWarehouseCode { get; set; }
        public string? PickupWarehouseName { get; set; }
        public string? SellerCode { get; set; }
        public string? SellerName { get; set; }
    }

    private sealed class DireccionRow
    {
        public int RequestId { get; set; }
        public string Recipient { get; set; } = string.Empty;
        public string? Phone { get; set; }
        public string? PostalCode { get; set; }
        public string? Street { get; set; }
        public string? Neighborhood { get; set; }
        public string? City { get; set; }
        public string? State { get; set; }
        public string? References { get; set; }
        public string? BusinessName { get; set; }
        public string? TaxId { get; set; }
    }

    private sealed class PagoRow
    {
        public int RequestId { get; set; }
        public string Method { get; set; } = string.Empty;
        public int PaymentFormId { get; set; }
        public decimal Amount { get; set; }
        public DateTime? PaymentDate { get; set; }
    }

    private sealed class CuponRow
    {
        public int RequestId { get; set; }
        public string Code { get; set; } = string.Empty;
        public decimal FaceValue { get; set; }
        public decimal? MinTotal { get; set; }
        public DateTime? ValidFrom { get; set; }
        public DateTime? ValidUntil { get; set; }
        public int? ScopeCount { get; set; }
        public decimal? ScopeTotal { get; set; }
        public string? KingdeeCode { get; set; }
        public bool Applied { get; set; }
        public bool Cancelled { get; set; }
    }

    private sealed class PreOrdenMetricasRow
    {
        public int Id { get; set; }
        public string Folio { get; set; } = string.Empty;
        public string CustomerCode { get; set; } = string.Empty;
        public string CustomerName { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
        public bool IsApproved { get; set; }
        public int RequestedItemsCount { get; set; }
        public int RequestedQuantity { get; set; }
        public decimal RequestedAmount { get; set; }
        public int ConfirmedQuantity { get; set; }
        public decimal ConfirmedAmount { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    private sealed class PreOrdenMetricItemRow
    {
        public int Id { get; set; }
        public int RequestId { get; set; }
        public string ProductCode { get; set; } = string.Empty;
        public int RequestedQuantity { get; set; }
        public decimal RequestedAmount { get; set; }
        public int ConfirmedQuantity { get; set; }
        public decimal ConfirmedAmount { get; set; }
    }
}
