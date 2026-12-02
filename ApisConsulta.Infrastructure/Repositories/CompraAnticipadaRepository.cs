using System.Data;
using System.Data.Common;
using System.Text.Json;
using ApisConsulta.Application.CompraAnticipada.Exceptions;
using ApisConsulta.Application.CompraAnticipada.Models;
using ApisConsulta.Application.CompraAnticipada.Queries;
using ApisConsulta.Application.CompraAnticipada.Response;
using ApisConsulta.Application.Interfaces;
using ApisConsulta.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace ApisConsulta.Infrastructure.Repositories;

/// <summary>
/// Pre-órdenes de Compra Anticipada (<c>PreorderPurchases</c>). El módulo es del ERP-MX
/// (crear → asignar → surtir → validar → K3); esta API solo da de alta las que se surten
/// en un CEDIS, a través del mismo SP que usa el ERP, y las consulta.
///
/// Una pre-orden CEDIS es una pre-orden normal con <c>FulfillmentType = 'CEDIS'</c> y
/// <c>WarehouseId</c> = almacén del CEDIS (ver <c>sync_preorders/sql/09_cedis.sql</c>).
/// </summary>
public class CompraAnticipadaRepository : ICompraAnticipadaRepository
{
    private const string FulfillmentCedis = "CEDIS";
    private const string CategoriaCedis = "CEDIS";

    /// <summary>Índice único de <c>ExternalOrderNo</c> (C:\sqlupdates\2026-11-11-cedis-tienda-online).</summary>
    private const string IndiceOrderNo = "UX_PreorderPurchases_ExternalOrderNo";

    private readonly ApplicationDbContext _context;
    public CompraAnticipadaRepository(ApplicationDbContext context) => _context = context;

    public Task<SucursalCompraInfo?> GetSucursalAsync(string branchCode)
        => _context.Database
            .SqlQuery<SucursalCompraInfo>($@"
                SELECT TOP 1
                    sb.id                                                       AS BranchId,
                    ISNULL(sb.name, '')                                         AS BranchName,
                    COALESCE(NULLIF(LTRIM(RTRIM(sb.prefijoCode)), ''), sb.code) AS FolioPrefix
                FROM departments d
                JOIN starnet_branches sb ON sb.id = d.branchId
                WHERE d.code = {branchCode}")
            .FirstOrDefaultAsync();

    public Task<CedisInfo?> GetCedisAsync(string cedisCode)
        => _context.Database
            .SqlQuery<CedisInfo>($@"
                SELECT TOP 1 w.id AS WarehouseId, LTRIM(RTRIM(w.code)) AS Code, ISNULL(w.name, '') AS Name
                FROM starnet_warehouses w
                WHERE LTRIM(RTRIM(w.code)) = {cedisCode}
                  AND w.category = {CategoriaCedis}")
            .FirstOrDefaultAsync();

    public async Task<List<AlmacenInfo>> GetAlmacenesAsync(IReadOnlyCollection<string> codes)
    {
        var json = JsonSerializer.Serialize(codes);
        return await _context.Database
            .SqlQuery<AlmacenInfo>($@"
                SELECT w.id AS WarehouseId, LTRIM(RTRIM(w.code)) AS Code, ISNULL(w.name, '') AS Name
                FROM starnet_warehouses w
                WHERE LTRIM(RTRIM(w.code)) IN (SELECT [value] FROM OPENJSON({json}))")
            .ToListAsync();
    }

    /// <summary>
    /// Un folio vivo en Compra Anticipada (sin cancelar y con la pre-orden sin cancelar) o
    /// en REGIONES bloquea el uso.
    /// </summary>
    public async Task<bool> CuponEnUsoAsync(string code)
    {
        var total = await _context.Database
            .SqlQuery<int>($@"
                SELECT
                    (SELECT COUNT(1)
                       FROM dbo.PreorderPurchaseCoupons c
                       JOIN dbo.PreorderPurchases pp ON pp.OrderId = c.OrderId
                      WHERE c.Code = {code}
                        AND c.CancelledAt IS NULL
                        AND pp.LocalStatus <> 'Cancelada')
                  + (SELECT COUNT(1)
                       FROM request_quotation_coupons rc
                      WHERE rc.external_code = {code}
                        AND rc.cancelled_at IS NULL) AS [Value]")
            .FirstOrDefaultAsync();
        return total > 0;
    }

    public Task<string?> GetFolioPorPedidoAsync(string orderNo)
        => _context.Database
            .SqlQuery<string>($@"
                SELECT TOP 1 pp.Folio AS [Value]
                FROM dbo.PreorderPurchases pp
                WHERE pp.ExternalOrderNo = {orderNo}")
            .FirstOrDefaultAsync();

    public Task<UsuarioInfo?> GetUsuarioActivoAsync(int userId)
        => _context.Database
            .SqlQuery<UsuarioInfo>($@"
                SELECT TOP 1
                    u.idUsuario AS UserId,
                    LTRIM(RTRIM(ISNULL(u.vchNombre, '') + ' ' + ISNULL(u.vchApellidos, ''))) AS Name
                FROM catUsers u
                WHERE u.idUsuario = {userId}
                  AND u.idEstatus = 1")
            .FirstOrDefaultAsync();

    public Task<ClienteCompraInfo?> GetClienteAsync(string customerCode)
        => _context.Database
            .SqlQuery<ClienteCompraInfo>($@"
                SELECT TOP 1
                    c.customer_id                                          AS CustomerId,
                    ISNULL(COALESCE(NULLIF(LTRIM(RTRIM(c.name)), ''), c.company_name), '') AS Name,
                    cc.id                                                  AS PriceType
                FROM customers c
                LEFT JOIN Customer_categories cc ON cc.code = c.customer_categoryId
                WHERE c.customer_code = {customerCode}")
            .FirstOrDefaultAsync();

    /// <summary>
    /// Mismo criterio que ERP-MX (<c>getPosTerminals</c>): <c>PosTerminals</c> se liga a la
    /// sucursal por NOMBRE, porque su <c>branchId</c> es el id de K3.
    /// </summary>
    public async Task<bool> TerminalEsDeSucursalAsync(string terminalCode, int branchId)
    {
        var count = await _context.Database
            .SqlQuery<int>($@"
                SELECT COUNT(1) AS [Value]
                FROM starnet_branches sb
                JOIN PosTerminals pt
                     ON LTRIM(RTRIM(pt.BranchName)) COLLATE Modern_Spanish_CI_AI
                      = LTRIM(RTRIM(sb.name))       COLLATE Modern_Spanish_CI_AI
                WHERE sb.id = {branchId}
                  AND pt.PosCode = {terminalCode}
                  AND ISNULL(pt.IsActive, 1) = 1")
            .FirstOrDefaultAsync();
        return count > 0;
    }

    public async Task<List<MaterialPrecioInfo>> GetMaterialesAsync(
        int branchId, int? priceType, IReadOnlyList<(string MaterialNumber, decimal Qty)> items)
    {
        var json = JsonSerializer.Serialize(items.Select((i, idx) => new { idx, code = i.MaterialNumber, qty = i.Qty }));

        // El precio de caja depende de la cantidad: si el SKU viene partido en varios
        // almacenes, se calcula con el total del SKU en la orden, así todos sus renglones
        // quedan con el mismo precio que tendría en un solo renglón.
        var materiales = await _context.Database
            .SqlQuery<MaterialPrecioInfo>($@"
                SELECT
                    j.idx  AS Idx,
                    j.code AS MaterialNumber,
                    j.qty  AS Qty,
                    (SELECT TOP 1 sp.name FROM starnet_products sp
                      WHERE sp.code = j.code AND sp.branch_id = {branchId}) AS MaterialName,
                    CAST(dbo.fn_PreorderPrecioCliente(j.code, {branchId}, {priceType}, j.qtyTotal) AS DECIMAL(19,4)) AS Price
                FROM (SELECT r.idx, r.code, r.qty,
                             SUM(r.qty) OVER (PARTITION BY r.code) AS qtyTotal
                        FROM OPENJSON({json})
                             WITH (idx INT '$.idx', code NVARCHAR(100) '$.code', qty DECIMAL(18,3) '$.qty') r) j")
            .ToListAsync();

        return materiales.OrderBy(m => m.Idx).ToList();
    }

    public async Task<long> CrearPreordenCedisAsync(PreordenCedisResuelta datos)
    {
        // Mismo formato de renglones que manda el carrito del ERP-MX. EntryId = posición + 1
        // (el SP respeta el que viene): es la llave del renglón, porque el SKU se puede repetir.
        var itemsJson = JsonSerializer.Serialize(datos.Items.Select(i => new
        {
            EntryId = i.Idx + 1,
            i.MaterialNumber,
            i.MaterialName,
            i.Qty,
            i.Price
        }));

        var connection = _context.Database.GetDbConnection();
        await _context.Database.OpenConnectionAsync();
        try
        {
            await using var transaction = await _context.Database.BeginTransactionAsync();
            var dbTransaction = transaction.GetDbTransaction();

            var orderId = await EjecutarCreateAsync(connection, dbTransaction, datos, itemsJson);

            // El SP sella el almacén como NULL; el ERP lo llena con el del vendedor. Aquí
            // va el del CEDIS, que es el que surte y el que ve el tablero del CEDIS.
            await using (var update = connection.CreateCommand())
            {
                update.Transaction = dbTransaction;
                update.CommandText = @"
                    UPDATE dbo.PreorderPurchases
                       SET WarehouseId = @WarehouseId,
                           FulfillmentType = @Fulfillment,
                           ExternalOrderNo = @OrderNo,
                           UpdatedAt = SYSUTCDATETIME()
                     WHERE OrderId = @OrderId;

                    INSERT dbo.PreorderPurchaseAuditLog (OrderId, Action, NewValue, [User])
                    VALUES (@OrderId, 'Fulfillment', @AuditValue, @User);";
                AddParam(update, "@WarehouseId", datos.Cedis.WarehouseId);
                AddParam(update, "@Fulfillment", FulfillmentCedis);
                AddParam(update, "@OrderNo", datos.OrderNo);
                AddParam(update, "@OrderId", orderId);
                AddParam(update, "@AuditValue", Recortar($"CEDIS {datos.Cedis.Code} {datos.Cedis.Name} (API)", 200));
                AddParam(update, "@User", datos.Capturista.UserId.ToString());
                await update.ExecuteNonQueryAsync();
            }

            await GuardarExtrasAsync(connection, dbTransaction, orderId, datos);

            await transaction.CommitAsync();
            return orderId;
        }
        catch (DbException ex) when (datos.OrderNo != null && ex.Message.Contains(IndiceOrderNo))
        {
            // Llegó el mismo pedido dos veces casi al mismo tiempo: la transacción ya se
            // revirtió; se responde igual que cuando la validación previa lo detecta.
            var folio = await GetFolioPorPedidoAsync(datos.OrderNo);
            throw new CompraAnticipadaValidationException(
                $"El pedido '{datos.OrderNo}' ya se recibió en la pre-orden {folio ?? "anterior"}.");
        }
        finally
        {
            await _context.Database.CloseConnectionAsync();
        }
    }

    /// <summary>
    /// Lo que el SP no guarda: el almacén de cada renglón, los cupones y la dirección.
    /// El mismo SKU puede venir en varios almacenes, así que el renglón se ubica por su
    /// EntryId (posición + 1), no por su código.
    /// </summary>
    private static async Task GuardarExtrasAsync(
        DbConnection connection, DbTransaction transaction, long orderId, PreordenCedisResuelta datos)
    {
        var almacenes = JsonSerializer.Serialize(datos.Items.Select(i => new { entry = i.Idx + 1, wh = i.WarehouseId }));
        await EjecutarAsync(connection, transaction, @"
            UPDATE i
               SET i.WarehouseId = j.wh, i.UpdatedAt = SYSUTCDATETIME()
              FROM dbo.PreorderPurchaseItems i
              JOIN OPENJSON(@Json) WITH (entry BIGINT '$.entry', wh INT '$.wh') j
                ON j.entry = i.EntryId
             WHERE i.OrderId = @OrderId;",
            ("@Json", almacenes), ("@OrderId", orderId));

        if (datos.CouponDiscount.HasValue)
        {
            await EjecutarAsync(connection, transaction,
                "UPDATE dbo.PreorderPurchases SET CouponDiscount = @Discount WHERE OrderId = @OrderId;",
                ("@Discount", datos.CouponDiscount.Value), ("@OrderId", orderId));
        }

        foreach (var cupon in datos.Coupons)
        {
            await EjecutarAsync(connection, transaction, @"
                INSERT dbo.PreorderPurchaseCoupons
                    (OrderId, Code, FaceValue, MinTotal, ValidFrom, ValidUntil, ScopeCount, ScopeTotal)
                VALUES (@OrderId, @Code, @FaceValue, @MinTotal, @ValidFrom, @ValidUntil, @ScopeCount, @ScopeTotal);",
                ("@OrderId", orderId), ("@Code", cupon.Code.Trim()), ("@FaceValue", cupon.FaceValue),
                ("@MinTotal", cupon.MinTotal), ("@ValidFrom", cupon.ValidFrom?.Date),
                ("@ValidUntil", cupon.ValidUntil?.Date), ("@ScopeCount", cupon.ScopeCount),
                ("@ScopeTotal", cupon.ScopeTotal));
        }

        var d = datos.ShippingAddress;
        if (d != null)
        {
            await EjecutarAsync(connection, transaction, @"
                INSERT dbo.PreorderPurchaseAddress
                    (OrderId, Recipient, Phone, PostalCode, Street, Neighborhood, City, State,
                     [References], BusinessName, TaxId)
                VALUES (@OrderId, @Recipient, @Phone, @PostalCode, @Street, @Neighborhood, @City, @State,
                        @References, @BusinessName, @TaxId);",
                ("@OrderId", orderId), ("@Recipient", d.Recipient.Trim()), ("@Phone", d.Phone),
                ("@PostalCode", d.PostalCode?.Trim()), ("@Street", d.Street), ("@Neighborhood", d.Neighborhood),
                ("@City", d.City), ("@State", d.State), ("@References", d.References),
                ("@BusinessName", d.BusinessName), ("@TaxId", d.TaxId));
        }
    }

    private static async Task EjecutarAsync(
        DbConnection connection, DbTransaction transaction, string sql, params (string Name, object? Value)[] parametros)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
        foreach (var (name, value) in parametros)
            AddParam(command, name, value);
        await command.ExecuteNonQueryAsync();
    }

    /// <summary>
    /// Ejecuta <c>sp_PreorderPurchase_Create</c>, que responde una fila
    /// <c>error, type, title, msg[, OrderId, Folio]</c>.
    /// </summary>
    private static async Task<long> EjecutarCreateAsync(
        DbConnection connection, DbTransaction transaction, PreordenCedisResuelta datos, string itemsJson)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = @"
            EXEC dbo.sp_PreorderPurchase_Create
                 @BranchId      = @BranchId,
                 @BranchName    = @BranchName,
                 @FolioPrefix   = @FolioPrefix,
                 @CustomerId    = @CustomerId,
                 @CustomerName  = @CustomerName,
                 @CreatedBy     = @CreatedBy,
                 @CreatedByName = @CreatedByName,
                 @Notes         = @Notes,
                 @TerminalCode  = @TerminalCode,
                 @TargetStatus  = @TargetStatus,
                 @ItemsJson     = @ItemsJson,
                 @SellerId      = @SellerId,
                 @SellerName    = @SellerName;";
        AddParam(command, "@BranchId", datos.Sucursal.BranchId.ToString());
        AddParam(command, "@BranchName", datos.Sucursal.BranchName);
        AddParam(command, "@FolioPrefix", datos.Sucursal.FolioPrefix);
        AddParam(command, "@CustomerId", datos.Cliente?.CustomerId.ToString());
        AddParam(command, "@CustomerName", datos.Cliente?.Name);
        AddParam(command, "@CreatedBy", datos.Capturista.UserId);
        AddParam(command, "@CreatedByName", datos.Capturista.Name);
        AddParam(command, "@Notes", datos.Notes);
        AddParam(command, "@TerminalCode", datos.TerminalCode);
        AddParam(command, "@TargetStatus", datos.Status);
        AddParam(command, "@ItemsJson", itemsJson);
        AddParam(command, "@SellerId", datos.Vendedor.UserId);
        AddParam(command, "@SellerName", datos.Vendedor.Name);

        int? error = null;
        string? mensaje = null;
        long? orderId = null;
        try
        {
            await using var reader = await command.ExecuteReaderAsync();
            if (await reader.ReadAsync())
            {
                error = Convert.ToInt32(reader["error"]);
                mensaje = reader["msg"] as string;
                if (error == 0)
                    orderId = Convert.ToInt64(reader["OrderId"]);
            }
        }
        catch (DbException) when (error == 1)
        {
            // Si el SP falla dentro de su TRY revierte TODA la transacción (también la
            // nuestra) y SQL Server avisa el desbalance (error 266) después de la fila de
            // error. La fila ya trae el motivo real; el aviso no aporta nada.
        }

        if (error != 0 || orderId is null)
            throw new CompraAnticipadaValidationException(
                $"El ERP rechazó la pre-orden: {mensaje ?? "sin respuesta del SP"}.");

        return orderId.Value;
    }

    public async Task<PreordenCompraResponse?> GetByIdAsync(long orderId)
    {
        var header = await _context.Database
            .SqlQuery<PreordenCompraRow>($@"
                SELECT
                    pp.OrderId, pp.Folio, pp.LocalStatus AS Status, pp.FulfillmentType,
                    pp.BranchId, pp.BranchName,
                    pp.WarehouseId, LTRIM(RTRIM(w.code)) AS WarehouseCode, w.name AS WarehouseName,
                    pp.TerminalCode, pp.CustomerId, c.customer_code AS CustomerCode, pp.CustomerName,
                    pp.Notes, CAST(pp.TotalAmount AS DECIMAL(19,4)) AS TotalAmount,
                    pp.SellerId, pp.SellerName, pp.CreatedBy, pp.CreatedByName, pp.AssignedToName,
                    pp.K3Status, pp.K3OrderNumber,
                    CAST(pp.CreatedAt AS DATETIME2) AS CreatedAt,
                    CAST(pp.UpdatedAt AS DATETIME2) AS UpdatedAt,
                    CAST(pp.CouponDiscount AS DECIMAL(19,4)) AS CouponDiscount,
                    pp.ExternalOrderNo AS OrderNo
                FROM dbo.PreorderPurchases pp
                LEFT JOIN starnet_warehouses w ON w.id = pp.WarehouseId
                LEFT JOIN customers c ON c.customer_id = TRY_CONVERT(INT, pp.CustomerId)
                WHERE pp.OrderId = {orderId}")
            .FirstOrDefaultAsync();

        if (header is null)
            return null;

        var items = await _context.Database
            .SqlQuery<PreordenCompraItemResponse>($@"
                SELECT
                    i.EntryId, i.LineSeq, i.MaterialNumber, i.MaterialName,
                    CAST(i.Qty AS DECIMAL(19,6))       AS Qty,
                    CAST(i.Price AS DECIMAL(19,6))     AS Price,
                    CAST(i.Amount AS DECIMAL(19,6))    AS Amount,
                    CAST(i.QtyPicked AS DECIMAL(19,6)) AS QtyPicked,
                    i.IsItemComplete,
                    i.ValStatus,
                    CAST(i.ValQty AS DECIMAL(19,6))    AS ValQty,
                    w.id                               AS WarehouseId,
                    LTRIM(RTRIM(w.code))               AS WarehouseCode,
                    w.name                             AS WarehouseName
                FROM dbo.PreorderPurchaseItems i
                JOIN dbo.PreorderPurchases pp ON pp.OrderId = i.OrderId
                LEFT JOIN starnet_warehouses w ON w.id = COALESCE(i.WarehouseId, pp.WarehouseId)
                WHERE i.OrderId = {orderId}
                ORDER BY i.LineSeq, i.OrderItemId")
            .ToListAsync();

        var coupons = await _context.Database
            .SqlQuery<PreordenCompraCuponResponse>($@"
                SELECT
                    c.Code,
                    CAST(c.FaceValue AS DECIMAL(19,4))  AS FaceValue,
                    CAST(c.MinTotal AS DECIMAL(19,4))   AS MinTotal,
                    CAST(c.ValidFrom AS DATETIME2)      AS ValidFrom,
                    CAST(c.ValidUntil AS DATETIME2)     AS ValidUntil,
                    c.ScopeCount,
                    CAST(c.ScopeTotal AS DECIMAL(19,4)) AS ScopeTotal,
                    c.KdCode                            AS KingdeeCode,
                    c.Status,
                    CAST(CASE WHEN c.CancelledAt IS NOT NULL OR pp.LocalStatus = 'Cancelada'
                              THEN 1 ELSE 0 END AS BIT) AS Cancelled
                FROM dbo.PreorderPurchaseCoupons c
                JOIN dbo.PreorderPurchases pp ON pp.OrderId = c.OrderId
                WHERE c.OrderId = {orderId}
                ORDER BY c.CouponId")
            .ToListAsync();

        var address = await _context.Database
            .SqlQuery<PreordenCompraDireccionResponse>($@"
                SELECT Recipient, Phone, PostalCode, Street, Neighborhood, City, State,
                       [References], BusinessName, TaxId
                FROM dbo.PreorderPurchaseAddress
                WHERE OrderId = {orderId}")
            .FirstOrDefaultAsync();

        return new PreordenCompraResponse
        {
            OrderId = header.OrderId,
            Folio = header.Folio,
            OrderNo = header.OrderNo,
            Status = header.Status,
            FulfillmentType = header.FulfillmentType,
            BranchId = header.BranchId,
            BranchName = header.BranchName,
            WarehouseId = header.WarehouseId,
            WarehouseCode = header.WarehouseCode,
            WarehouseName = header.WarehouseName,
            TerminalCode = header.TerminalCode,
            CustomerId = header.CustomerId,
            CustomerCode = header.CustomerCode,
            CustomerName = header.CustomerName,
            Notes = header.Notes,
            TotalAmount = header.TotalAmount,
            SellerId = header.SellerId,
            SellerName = header.SellerName,
            CreatedBy = header.CreatedBy,
            CreatedByName = header.CreatedByName,
            AssignedToName = header.AssignedToName,
            K3Status = header.K3Status,
            K3OrderNumber = header.K3OrderNumber,
            CreatedAt = header.CreatedAt,
            UpdatedAt = header.UpdatedAt,
            CouponDiscount = header.CouponDiscount,
            AmountToPay = header.TotalAmount - (header.CouponDiscount ?? 0),
            Items = items,
            Coupons = coupons,
            ShippingAddress = address
        };
    }

    public async Task<PagedPreordenesCompraResponse> GetListAsync(PreordenesCompraFilter filter)
    {
        var status = filter.Status;
        var fulfillment = filter.FulfillmentType;
        var warehouseCode = filter.WarehouseCode;
        var branchCode = filter.BranchCode;
        var orderNo = filter.OrderNo;
        var offset = (filter.Page - 1) * filter.PageSize;
        var pageSize = filter.PageSize;

        var total = await _context.Database
            .SqlQuery<int>($@"
                SELECT COUNT(1) AS [Value]
                FROM dbo.PreorderPurchases pp
                LEFT JOIN starnet_warehouses w ON w.id = pp.WarehouseId
                WHERE ({status} IS NULL OR pp.LocalStatus = {status})
                  AND ({fulfillment} IS NULL OR pp.FulfillmentType = {fulfillment})
                  AND ({warehouseCode} IS NULL OR LTRIM(RTRIM(w.code)) = {warehouseCode})
                  AND ({branchCode} IS NULL OR pp.BranchId IN
                        (SELECT CONVERT(NVARCHAR(50), d.branchId) FROM departments d WHERE d.code = {branchCode}))
                  AND ({orderNo} IS NULL OR pp.ExternalOrderNo = {orderNo})")
            .FirstOrDefaultAsync();

        var response = new PagedPreordenesCompraResponse
        {
            Page = filter.Page,
            PageSize = pageSize,
            TotalRecords = total,
            TotalPages = (int)Math.Ceiling(total / (double)pageSize)
        };
        if (total == 0)
            return response;

        response.Preordenes = await _context.Database
            .SqlQuery<PreordenCompraListItemResponse>($@"
                SELECT
                    pp.OrderId, pp.Folio, pp.LocalStatus AS Status, pp.FulfillmentType,
                    pp.BranchId, pp.BranchName,
                    pp.WarehouseId, LTRIM(RTRIM(w.code)) AS WarehouseCode, w.name AS WarehouseName,
                    pp.CustomerName, pp.SellerName,
                    CAST(pp.TotalAmount AS DECIMAL(19,4)) AS TotalAmount,
                    (SELECT COUNT(1) FROM dbo.PreorderPurchaseItems i WHERE i.OrderId = pp.OrderId) AS Items,
                    pp.K3Status, pp.K3OrderNumber,
                    CAST(pp.CreatedAt AS DATETIME2) AS CreatedAt,
                    pp.ExternalOrderNo AS OrderNo
                FROM dbo.PreorderPurchases pp
                LEFT JOIN starnet_warehouses w ON w.id = pp.WarehouseId
                WHERE ({status} IS NULL OR pp.LocalStatus = {status})
                  AND ({fulfillment} IS NULL OR pp.FulfillmentType = {fulfillment})
                  AND ({warehouseCode} IS NULL OR LTRIM(RTRIM(w.code)) = {warehouseCode})
                  AND ({branchCode} IS NULL OR pp.BranchId IN
                        (SELECT CONVERT(NVARCHAR(50), d.branchId) FROM departments d WHERE d.code = {branchCode}))
                  AND ({orderNo} IS NULL OR pp.ExternalOrderNo = {orderNo})
                ORDER BY pp.OrderId DESC
                OFFSET {offset} ROWS FETCH NEXT {pageSize} ROWS ONLY")
            .ToListAsync();

        return response;
    }

    public Task<List<CedisResponse>> GetCedisListAsync()
        => _context.Database
            .SqlQuery<CedisResponse>($@"
                SELECT
                    w.id                                                 AS WarehouseId,
                    LTRIM(RTRIM(w.code))                                 AS Code,
                    ISNULL(w.name, '')                                   AS Name,
                    CAST(CASE WHEN w.sales_enabled = 1 THEN 1 ELSE 0 END AS BIT) AS SalesEnabled
                FROM starnet_warehouses w
                WHERE w.category = {CategoriaCedis}
                  AND ISNULL(w.is_locked, 0) = 0
                ORDER BY w.code")
            .ToListAsync();

    private static void AddParam(DbCommand command, string name, object? value)
    {
        var parameter = command.CreateParameter();
        parameter.ParameterName = name;
        parameter.Value = value ?? DBNull.Value;
        if (value is string)
            parameter.DbType = DbType.String;
        command.Parameters.Add(parameter);
    }

    private static string Recortar(string valor, int max) => valor.Length <= max ? valor : valor[..max];

    private class PreordenCompraRow
    {
        public long OrderId { get; set; }
        public string Folio { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
        public string FulfillmentType { get; set; } = string.Empty;
        public string BranchId { get; set; } = string.Empty;
        public string? BranchName { get; set; }
        public int? WarehouseId { get; set; }
        public string? WarehouseCode { get; set; }
        public string? WarehouseName { get; set; }
        public string? TerminalCode { get; set; }
        public string? CustomerId { get; set; }
        public string? CustomerCode { get; set; }
        public string? CustomerName { get; set; }
        public string? Notes { get; set; }
        public decimal? TotalAmount { get; set; }
        public int? SellerId { get; set; }
        public string? SellerName { get; set; }
        public int? CreatedBy { get; set; }
        public string? CreatedByName { get; set; }
        public string? AssignedToName { get; set; }
        public string? K3Status { get; set; }
        public string? K3OrderNumber { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
        public decimal? CouponDiscount { get; set; }
        public string? OrderNo { get; set; }
    }
}
