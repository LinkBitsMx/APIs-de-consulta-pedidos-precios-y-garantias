using ApisConsulta.Application.Consultas.EstadoCuenta.Queries;
using ApisConsulta.Application.Consultas.EstadoCuenta.Response;
using ApisConsulta.Application.Interfaces;
using ApisConsulta.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using System.Globalization;
using System.Text.Json;

namespace ApisConsulta.Infrastructure.Repositories;

/// <summary>
/// Estado de cuenta del cliente contra BambooERP, con los mismos datos que muestra la
/// pantalla del ERP.
///
/// Los movimientos y el saldo corrido se leen de <c>dbo.vw_customer_ledger</c>, la misma
/// vista que usa el ERP para el estado de cuenta del cliente (ventas de contado y a
/// crédito, todos los pagos, devoluciones, ventas POS, saldos a favor de garantías y
/// aplicaciones de cupones), con el mismo filtro de renglones de la pantalla y de la
/// exportación a Excel del ERP (sin renglones de <c>Pago (sobrante)</c>, sin renglones
/// en cero y sin pagos derivados de otro pago, <c>OriginPaymentId &lt;&gt; 0</c>) y en el
/// mismo orden de la pantalla (<c>fecha DESC, source_id DESC</c>). El resumen sale de
/// <c>dbo.spGetKpisCustomer</c>, el mismo stored procedure que alimenta las tarjetas
/// del ERP. Por construcción, los importes nunca discrepan de lo que ve el usuario en
/// la pantalla ni de lo que exporta el ERP.
///
/// El saldo ya viene acumulado sobre TODA la historia del cliente dentro de la vista,
/// antes de aplicar el rango de fechas y la búsqueda: el saldo de cada renglón es el
/// saldo real de la cuenta en ese momento, no el acumulado del rango filtrado. Por eso
/// el libro se lee completo en una sola consulta y el filtro y la paginación se
/// resuelven en memoria.
/// </summary>
public class EstadoCuentaRepository : IEstadoCuentaRepository
{
    private readonly ApplicationDbContext _context;
    public EstadoCuentaRepository(ApplicationDbContext context) => _context = context;

    public async Task<EstadoCuentaResponse?> GetEstadoCuentaAsync(
        string customerCode, EstadoCuentaFilter filter)
    {
        var customer = await QueryCustomerAsync(customerCode);
        if (customer == null)
            return null;

        var ledger = await QueryLedgerAsync(customer.CustomerId);
        var kpis = await QueryKpisAsync(customer.CustomerId);

        // El id de origen de cada renglón (Payments.Id en los pagos) no se publica, pero
        // hace falta para traer el detalle de los pagos de la página.
        var sourceIds = new Dictionary<EstadoCuentaMovimientoResponse, int>(ReferenceEqualityComparer.Instance);

        var movimientos = ledger
            .Select(row =>
            {
                var movimiento = new EstadoCuentaMovimientoResponse
                {
                    Fecha = row.Fecha,
                    Tipo = row.Tipo,
                    Concepto = row.Concepto?.Trim(),
                    Documento = row.Documento?.Trim(),
                    Cargo = row.Cargo,
                    Abono = row.Abono,
                    Saldo = row.Saldo,
                    Estatus = string.IsNullOrWhiteSpace(row.Estatus) ? null : row.Estatus.Trim()
                };
                sourceIds[movimiento] = row.SourceId;
                return movimiento;
            })
            .ToList();

        var filtered = ApplyFilter(movimientos, filter);

        var pagina = filtered
            .Skip((filter.Pagina - 1) * filter.TamanoPagina)
            .Take(filter.TamanoPagina)
            .ToList();

        await AttachDetailAsync(customerCode, pagina, sourceIds);

        var response = new EstadoCuentaResponse
        {
            CodigoCliente = customerCode,
            Cliente = customer.Name?.Trim(),
            Pagina = filter.Pagina,
            TamanoPagina = filter.TamanoPagina,
            TotalRegistros = filtered.Count,
            TotalPaginas = (int)Math.Ceiling(filtered.Count / (double)filter.TamanoPagina),
            Movimientos = pagina,
            Resumen = new EstadoCuentaResumenResponse
            {
                TotalCompras = kpis.KpiTotal ?? 0m,
                SaldoAFavor = kpis.KpiFavor ?? 0m,
                CreditoUsado = kpis.KpiCreditoUsado ?? 0m,
                CreditoDisponible = kpis.KpiCreditoDispo ?? 0m,
                LineaCredito = kpis.KpiCreditoLinea ?? 0m,
                SaldoActual = kpis.KpiSaldoAct ?? 0m
            }
        };

        return response;
    }

    /// <summary>El cliente por su código; <c>null</c> si no existe.</summary>
    private async Task<CustomerRow?> QueryCustomerAsync(string customerCode)
        => await _context.Database
            .SqlQuery<CustomerRow>($@"
                SELECT TOP 1
                    c.customer_id AS CustomerId,
                    c.name        AS Name
                FROM customers c
                WHERE c.customer_code = {customerCode}")
            .FirstOrDefaultAsync();

    /// <summary>
    /// Toda la historia de la cuenta del cliente con el saldo corrido ya acumulado,
    /// directamente de la vista de estado de cuenta del ERP, con el mismo filtro de
    /// renglones de la pantalla y de la exportación a Excel (sin <c>Pago (sobrante)</c>,
    /// sin renglones en cero y sin pagos derivados de otro pago) y en el mismo orden de
    /// la pantalla (más recientes primero).
    ///
    /// <c>OPTION (RECOMPILE)</c>: con el cliente como parámetro SQL Server reusa un plan
    /// armado para otro cliente y la vista tarda ~24 s (se pasaba del timeout de 30 s);
    /// recompilando con el valor real baja a menos de un segundo.
    /// </summary>
    private async Task<List<LedgerRow>> QueryLedgerAsync(int customerId)
        => await _context.Database
            .SqlQuery<LedgerRow>($@"
                SELECT
                    m.fecha     AS Fecha,
                    m.tipo      AS Tipo,
                    m.concepto  AS Concepto,
                    m.documento AS Documento,
                    m.cargo     AS Cargo,
                    m.abono     AS Abono,
                    m.saldo     AS Saldo,
                    m.estatus   AS Estatus,
                    ISNULL(m.source_id, 0) AS SourceId
                FROM dbo.vw_customer_ledger m
                WHERE m.customer_id = {customerId}
                  AND m.tipo NOT IN ('Pago (sobrante)')
                  AND (m.cargo > 0 OR m.abono > 0)
                  AND NOT (
                      m.tipo = 'Pago'
                      AND EXISTS (
                          SELECT 1
                          FROM Payments p2
                          WHERE p2.Id = m.source_id
                            AND ISNULL(p2.OriginPaymentId, 0) <> 0
                      )
                  )
                ORDER BY m.fecha DESC, m.source_id DESC
                OPTION (RECOMPILE)")
            .ToListAsync();

    /// <summary>
    /// Las tarjetas del resumen con el mismo stored procedure que usa la pantalla del
    /// ERP: total facturado, saldo a favor, línea de crédito y saldo actual.
    ///
    /// Es un lote de varios enunciados (DECLARE + EXEC + SELECT), así que EF no puede
    /// componerle operadores encima: se materializa la lista y se toma el primer
    /// renglón del lado del cliente.
    ///
    /// <c>WITH RECOMPILE</c> por lo mismo que el libro: el plan en caché de otro cliente
    /// lo hacía tardar hasta 20 s.
    /// </summary>
    private async Task<KpisRow> QueryKpisAsync(int customerId)
    {
        var rows = await _context.Database
            .SqlQuery<KpisRow>($@"
                DECLARE @t TABLE (
                    Id int, customerId int,
                    kpi_total decimal(18,6), kpi_favor decimal(18,6), kpi_coupons decimal(18,6),
                    kpi_credito_usado decimal(18,6), kpi_credito_dispo decimal(18,6),
                    kpi_credito_linea decimal(18,6), kpi_saldo_act decimal(18,6));
                INSERT INTO @t EXEC dbo.spGetKpisCustomer @customer_Id = {customerId} WITH RECOMPILE;
                SELECT
                    kpi_total         AS KpiTotal,
                    kpi_favor         AS KpiFavor,
                    kpi_credito_usado AS KpiCreditoUsado,
                    kpi_credito_dispo AS KpiCreditoDispo,
                    kpi_credito_linea AS KpiCreditoLinea,
                    kpi_saldo_act     AS KpiSaldoAct
                FROM @t")
            .ToListAsync();

        return rows.FirstOrDefault() ?? new KpisRow();
    }

    /// <summary>Tipos de la vista cuyo <c>documento</c> es el folio de una venta en Kingdee.</summary>
    private static readonly HashSet<string> TiposVenta = new(StringComparer.OrdinalIgnoreCase)
    {
        "Venta", "Credito", "Venta POS"
    };

    /// <summary>Eventos de la cola que mandan un recibo de cobro (CreateARReceiveBill).</summary>
    private static readonly Dictionary<string, string> EventosRecibo = new()
    {
        ["kingdee.ar_receive_bill"] = "Venta",
        ["kingdee.pos.ar_receive_bill"] = "Venta POS",
        ["kingdee.credit.ar_receive_bill"] = "Credito"
    };

    /// <summary>
    /// Completa los movimientos de la página con el detalle del pago y los recibos de
    /// cobro de Kingdee. Solo se consulta lo de la página, no toda la historia.
    ///
    /// Los recibos se leen de <c>ApiOutbox</c>, donde la cola deja el documento que mandó
    /// (<c>requestBody</c>) y la respuesta de Kingdee (<c>responseBody</c>). Un recibo se
    /// amarra a la venta por <c>verify_no</c>, y a los pagos por el <c>memo</c> de cada
    /// renglón, que es el folio del pago que se aplicó. Cuando un pago dejó sobrante y
    /// el remanente se aplicó en otra venta, el renglón trae el folio del sobrante, no el
    /// del pago: por eso se busca con toda la cadena de sobrantes.
    /// </summary>
    private async Task AttachDetailAsync(
        string customerCode,
        List<EstadoCuentaMovimientoResponse> pagina,
        Dictionary<EstadoCuentaMovimientoResponse, int> sourceIds)
    {
        var movPagos = pagina
            .Where(m => m.Tipo == "Pago" && sourceIds.TryGetValue(m, out var id) && id > 0)
            .ToList();
        var movVentas = pagina
            .Where(m => TiposVenta.Contains(m.Tipo) && !string.IsNullOrWhiteSpace(m.Documento))
            .ToList();

        if (movPagos.Count == 0 && movVentas.Count == 0)
            return;

        var pagoIds = movPagos.Select(m => sourceIds[m]).Distinct().ToList();

        var pagos = new Dictionary<int, PagoRow>();
        var cadena = new List<CadenaRow>();
        var aplicaciones = new List<AplicacionRow>();

        if (pagoIds.Count > 0)
        {
            pagos = (await QueryPagosAsync(pagoIds)).ToDictionary(p => p.Id);
            cadena = await QueryCadenaAsync(pagoIds);
            aplicaciones = await QueryAplicacionesAsync(cadena.Select(c => c.PagoId).Distinct());
        }

        var documentos = movVentas.Select(m => m.Documento!).Distinct().ToList();
        var cotizaciones = aplicaciones
            .Where(a => !a.EsPos && a.QuoteId > 0)
            .Select(a => a.QuoteId!.Value)
            .Distinct()
            .ToList();

        var recibos = (await QueryRecibosAsync(customerCode, documentos, cotizaciones))
            .Select(ParseRecibo)
            .ToList();

        // Ventas: todos los renglones de los recibos amarrados a su folio.
        foreach (var movimiento in movVentas)
        {
            movimiento.RecibosKingdee = recibos
                .Where(r => string.Equals(r.Venta, movimiento.Documento, StringComparison.OrdinalIgnoreCase))
                .Select(r => r.ToResponse(_ => true))
                .ToList();
        }

        // Pagos: el detalle del ERP y, de cada recibo, solo los renglones del pago.
        foreach (var movimiento in movPagos)
        {
            var pagoId = sourceIds[movimiento];
            if (!pagos.TryGetValue(pagoId, out var pago))
                continue;

            var eslabones = cadena.Where(c => c.RaizId == pagoId).ToList();
            var idsCadena = eslabones.Select(c => c.PagoId).ToHashSet();
            var foliosCadena = eslabones
                .Where(c => !string.IsNullOrWhiteSpace(c.Folio))
                .Select(c => c.Folio!.Trim())
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            var propias = aplicaciones.Where(a => idsCadena.Contains(a.PaymentId)).ToList();

            var detalle = MapPago(pago);
            detalle.Sobrantes = eslabones
                .Where(c => c.Nivel > 0)
                .OrderBy(c => c.Nivel).ThenBy(c => c.PagoId)
                .Select(c => new EstadoCuentaSobranteResponse
                {
                    Id = c.PagoId,
                    Folio = c.Folio?.Trim(),
                    Monto = c.Monto,
                    FechaRegistro = c.FechaRegistro,
                    PagoOrigen = c.PagoOrigen?.Trim()
                })
                .ToList();

            var suyos = recibos
                .Where(r => r.PerteneceAPago(foliosCadena, idsCadena, propias))
                .ToList();

            detalle.Aplicaciones = propias
                .Select(a => new EstadoCuentaAplicacionResponse
                {
                    FolioPago = a.FolioPago?.Trim(),
                    Cotizacion = a.Cotizacion?.Trim(),
                    // Si la venta todavía no se liga en kingdee_sales_invoices, el folio
                    // sale del recibo que la cola mandó para esa cotización y almacén.
                    Venta = Limpio(a.Venta) ?? suyos
                        .FirstOrDefault(r => !a.EsPos && r.QuoteId == a.QuoteId && r.WarehouseId == a.WarehouseId)
                        ?.Venta,
                    EsPos = a.EsPos,
                    Monto = a.Monto,
                    Fecha = a.Fecha
                })
                .ToList();

            movimiento.Pago = detalle;
            movimiento.RecibosKingdee = suyos
                .Select(r => r.ToResponse(renglon => renglon.FolioPago != null && foliosCadena.Contains(renglon.FolioPago)))
                .ToList();
        }
    }

    /// <summary>
    /// Los pagos de la página con los mismos datos de la pantalla "Información del Pago"
    /// del ERP (<c>GetPaymentById</c>).
    /// </summary>
    private async Task<List<PagoRow>> QueryPagosAsync(List<int> pagoIds)
    {
        var ids = string.Join(",", pagoIds);
        return await _context.Database
            .SqlQuery<PagoRow>($@"
                SELECT
                    p.Id                                     AS Id,
                    p.Folio                                  AS Folio,
                    ISNULL(p.Amount, 0)                      AS Monto,
                    CAST(p.PaymentDate AS datetime)          AS FechaPago,
                    p.CreatedAt                              AS FechaRegistro,
                    p.ReviewedAt                             AS FechaRevision,
                    p.CancelledAt                            AS FechaCancelacion,
                    p.PaymentType                            AS TipoPago,
                    f.vchCode                                AS FormaPagoCodigo,
                    f.vchFPago                               AS FormaPago,
                    f.kingdeeCode                            AS FormaPagoCodigoKingdee,
                    b.name                                   AS Banco,
                    b.numero_cuenta                          AS NumeroCuenta,
                    b.clabe                                  AS Clabe,
                    o.cuenta                                 AS Cuenta,
                    p.Reference                              AS Referencia,
                    e.vchNombre                              AS Estatus,
                    d.name                                   AS Departamento,
                    q.billCode                               AS Cotizacion,
                    q.total                                  AS CotizacionTotal,
                    CONCAT(u1.vchNombre, ' ', u1.vchApellidos) AS SubidoPor,
                    CONCAT(u2.vchNombre, ' ', u2.vchApellidos) AS ValidadoPor,
                    CONCAT(u3.vchNombre, ' ', u3.vchApellidos) AS RechazadoPor,
                    CONCAT(u4.vchNombre, ' ', u4.vchApellidos) AS UltimaActualizacionPor,
                    p.Comentary                              AS Comentarios,
                    p.Observations                           AS Observaciones
                FROM Payments p
                JOIN STRING_SPLIT({ids}, ',') s ON s.value = p.Id
                LEFT JOIN sat_FormaPago f ON f.ID = p.PaymentFormId
                LEFT JOIN bancos b ON b.id = p.BankId
                LEFT JOIN origen_cuenta o ON o.id = p.AccountId
                LEFT JOIN catEstatus e ON e.idEstatus = p.StatusId
                LEFT JOIN departments d ON d.id = p.DepartmentId
                LEFT JOIN quotation q ON q.id = p.RelatedId AND p.RelatedTo = 'QUOTATION'
                LEFT JOIN catUsers u1 ON u1.idUsuario = p.UploadedById
                LEFT JOIN catUsers u2 ON u2.idUsuario = p.ValidatedById
                LEFT JOIN catUsers u3 ON u3.idUsuario = p.DeclinedById
                LEFT JOIN catUsers u4 ON u4.idUsuario = p.LastUpdatedById")
            .ToListAsync();
    }

    /// <summary>
    /// Cada pago de la página con sus sobrantes de todos los niveles
    /// (<c>Payments.OriginPaymentId</c>). El nivel 0 es el pago mismo.
    /// </summary>
    private async Task<List<CadenaRow>> QueryCadenaAsync(List<int> pagoIds)
    {
        var ids = string.Join(",", pagoIds);
        return await _context.Database
            .SqlQuery<CadenaRow>($@"
                WITH cadena AS (
                    SELECT CAST(s.value AS int) AS RaizId, CAST(s.value AS int) AS PagoId, 0 AS Nivel
                    FROM STRING_SPLIT({ids}, ',') s
                    UNION ALL
                    SELECT c.RaizId, h.Id, c.Nivel + 1
                    FROM cadena c
                    JOIN Payments h ON h.OriginPaymentId = c.PagoId
                    WHERE c.Nivel < 100
                )
                SELECT
                    c.RaizId                 AS RaizId,
                    c.PagoId                 AS PagoId,
                    c.Nivel                  AS Nivel,
                    p.Folio                  AS Folio,
                    ISNULL(p.Amount, 0)      AS Monto,
                    p.CreatedAt              AS FechaRegistro,
                    o.Folio                  AS PagoOrigen
                FROM cadena c
                JOIN Payments p ON p.Id = c.PagoId
                LEFT JOIN Payments o ON o.Id = p.OriginPaymentId
                OPTION (MAXRECURSION 200)")
            .ToListAsync();
    }

    /// <summary>
    /// Aplicaciones vigentes de los pagos a ventas, con el folio de la cotización y el de
    /// la venta en Kingdee (factura o ticket POS).
    /// </summary>
    private async Task<List<AplicacionRow>> QueryAplicacionesAsync(IEnumerable<int> pagoIds)
    {
        var ids = string.Join(",", pagoIds);
        return await _context.Database
            .SqlQuery<AplicacionRow>($@"
                SELECT
                    pa.PaymentId                AS PaymentId,
                    p.Folio                     AS FolioPago,
                    pa.quoteId                  AS QuoteId,
                    pa.warehouseId              AS WarehouseId,
                    q.billCode                  AS Cotizacion,
                    pa.isPOS                    AS EsPos,
                    CASE WHEN pa.isPOS = 1 THEN pos.Folio ELSE inv.bill_code END AS Venta,
                    ISNULL(pa.AmountApplied, 0) AS Monto,
                    pa.AppliedDate              AS Fecha
                FROM PaymentApplications pa
                JOIN STRING_SPLIT({ids}, ',') s ON s.value = pa.PaymentId
                JOIN Payments p ON p.Id = pa.PaymentId
                LEFT JOIN quotation q ON q.id = pa.quoteId
                LEFT JOIN kingdee_sales_invoices inv ON pa.isPOS = 0 AND inv.id = pa.SaleId
                LEFT JOIN KingDeeSalesPOS pos ON pa.isPOS = 1 AND pos.Id = pa.SaleId
                WHERE ISNULL(pa.StatusId, 0) = 1
                  AND ISNULL(pa.AmountApplied, 0) <> 0
                ORDER BY pa.Id")
            .ToListAsync();
    }

    /// <summary>
    /// Recibos de cobro de la cola que pueden tocar a la página: los del cliente
    /// (<c>member_card_no</c>) y, para los anteriores a que la cola guardara el documento,
    /// los que se amarran por el folio de la venta o por la cotización en el
    /// <c>payload</c>. El filtro fino (qué recibo va con qué movimiento) se hace en memoria.
    ///
    /// Los JSON se leen con <c>CASE WHEN ISJSON</c> porque SQL Server no garantiza el orden
    /// de evaluación: un <c>JSON_VALUE</c> sobre un texto que no es JSON truena la consulta.
    /// </summary>
    private async Task<List<ReciboRow>> QueryRecibosAsync(
        string customerCode, List<string> documentos, List<int> cotizaciones)
    {
        var docs = string.Join(",", documentos);
        var quotes = string.Join(",", cotizaciones);
        return await _context.Database
            .SqlQuery<ReciboRow>($@"
                SELECT
                    o.id              AS Id,
                    o.eventType       AS EventType,
                    o.status          AS Status,
                    ISNULL(o.attempts, 0) AS Attempts,
                    o.createdAt       AS CreatedAt,
                    o.updatedAt       AS UpdatedAt,
                    o.lastError       AS LastError,
                    o.payload         AS Payload,
                    o.requestBody     AS RequestBody,
                    o.responseBody    AS ResponseBody
                FROM ApiOutbox o
                WHERE o.eventType IN ('kingdee.ar_receive_bill', 'kingdee.pos.ar_receive_bill',
                                      'kingdee.credit.ar_receive_bill')
                  AND (
                      (CASE WHEN ISJSON(o.requestBody) = 1
                            THEN JSON_VALUE(o.requestBody, '$.member_card_no') END) = {customerCode}
                      OR (CASE WHEN ISJSON(o.payload) = 1
                            THEN JSON_VALUE(o.payload, '$.billCode') END)
                         IN (SELECT value FROM STRING_SPLIT({docs}, ',') WHERE value <> '')
                      OR (CASE WHEN ISJSON(o.payload) = 1
                            THEN JSON_VALUE(o.payload, '$.quoteId') END)
                         IN (SELECT value FROM STRING_SPLIT({quotes}, ',') WHERE value <> '')
                  )
                ORDER BY o.id
                OPTION (RECOMPILE)")
            .ToListAsync();
    }

    private static EstadoCuentaPagoResponse MapPago(PagoRow p) => new()
    {
        Id = p.Id,
        Folio = Limpio(p.Folio),
        Monto = p.Monto,
        FechaPago = p.FechaPago,
        FechaRegistro = p.FechaRegistro,
        FechaRevision = p.FechaRevision,
        FechaCancelacion = p.FechaCancelacion,
        TipoPago = Limpio(p.TipoPago),
        FormaPagoCodigo = Limpio(p.FormaPagoCodigo),
        FormaPago = Limpio(p.FormaPago),
        FormaPagoCodigoKingdee = Limpio(p.FormaPagoCodigoKingdee),
        Banco = Limpio(p.Banco),
        NumeroCuenta = Limpio(p.NumeroCuenta),
        Clabe = Limpio(p.Clabe),
        Cuenta = Limpio(p.Cuenta),
        Referencia = Limpio(p.Referencia),
        Estatus = Limpio(p.Estatus),
        Departamento = Limpio(p.Departamento),
        Cotizacion = Limpio(p.Cotizacion),
        CotizacionTotal = p.CotizacionTotal,
        SubidoPor = Limpio(p.SubidoPor),
        ValidadoPor = Limpio(p.ValidadoPor),
        RechazadoPor = Limpio(p.RechazadoPor),
        UltimaActualizacionPor = Limpio(p.UltimaActualizacionPor),
        Comentarios = Limpio(p.Comentarios),
        Observaciones = Limpio(p.Observaciones)
    };

    /// <summary>Texto recortado, o nulo si viene vacío (p. ej. el <c>CONCAT</c> de un usuario que no existe).</summary>
    private static string? Limpio(string? valor)
        => string.IsNullOrWhiteSpace(valor) ? null : valor.Trim();

    /// <summary>Lee un renglón de la cola: el documento enviado, la respuesta y el payload.</summary>
    private static Recibo ParseRecibo(ReciboRow row)
    {
        var recibo = new Recibo
        {
            Origen = EventosRecibo.TryGetValue(row.EventType, out var origen) ? origen : row.EventType,
            Intentos = row.Attempts,
            FechaRegistro = row.CreatedAt,
            Error = Limpio(row.LastError)
        };

        using (var payload = TryParse(row.Payload))
        {
            if (payload != null)
            {
                var root = payload.RootElement;
                recibo.QuoteId = Entero(root, "quoteId");
                recibo.WarehouseId = Entero(root, "warehouseId");
                recibo.Venta = Texto(root, "billCode");

                // Venta a crédito: un pago por recibo. POS: los pagos de la vinculación.
                if (Entero(root, "paymentId") is int pagoId)
                    recibo.PagoIds.Add(pagoId);
                if (root.TryGetProperty("paymentIds", out var ids) && ids.ValueKind == JsonValueKind.Array)
                {
                    foreach (var id in ids.EnumerateArray())
                        if (LeerEntero(id) is int valor)
                            recibo.PagoIds.Add(valor);
                }
            }
        }

        var omitido = false;
        using (var respuesta = TryParse(row.ResponseBody))
        {
            if (respuesta != null)
            {
                recibo.Folio = Texto(respuesta.RootElement, "bill code");
                omitido = respuesta.RootElement.ValueKind == JsonValueKind.Object
                    && respuesta.RootElement.TryGetProperty("skip", out _);
            }
        }

        recibo.EstatusEnvio = omitido ? "Omitido" : row.Status switch
        {
            1 => "Pendiente",
            2 => "Procesando",
            3 => "Enviado",
            4 => "Fallido",
            5 => "Inconsistente",
            _ => row.Status.ToString(CultureInfo.InvariantCulture)
        };
        // Solo los enviados tienen fecha de envío: en los demás updatedAt es el último intento.
        recibo.FechaEnvio = row.Status == 3 && !omitido ? row.UpdatedAt : null;

        using (var request = TryParse(row.RequestBody))
        {
            if (request != null && request.RootElement.ValueKind == JsonValueKind.Object)
            {
                var root = request.RootElement;
                recibo.TieneDetalle = true;
                recibo.Venta = Texto(root, "verify_no") ?? recibo.Venta;
                recibo.FechaDocumento = Texto(root, "bill_date");
                recibo.FechaValor = Texto(root, "value_date");
                recibo.Organizacion = Texto(root, "branch_code");
                recibo.Sucursal = Texto(root, "settle_branch_code");
                recibo.Departamento = Texto(root, "dept_code");
                recibo.Moneda = Texto(root, "currency_code");
                recibo.CodigoCliente = Texto(root, "customer_code");
                recibo.Socio = Texto(root, "member_card_no");
                recibo.NombreSocio = Texto(root, "member_name");
                recibo.Comentario = Texto(root, "remark");

                if (root.TryGetProperty("carts", out var carts) && carts.ValueKind == JsonValueKind.Array)
                {
                    foreach (var cart in carts.EnumerateArray())
                    {
                        recibo.Renglones.Add(new EstadoCuentaReciboRenglonResponse
                        {
                            FolioPago = Texto(cart, "memo"),
                            FormaLiquidacion = Texto(cart, "SettleType_code"),
                            CuentaBancaria = Texto(cart, "receive_bank_account"),
                            CuentaEfectivo = Texto(cart, "receive_cash_account"),
                            CuentaInterna = Texto(cart, "inner_account_no"),
                            Monto = LeerDecimal(cart, "Amount"),
                            Comision = LeerDecimal(cart, "handling_charge_fee"),
                            Diferencia = LeerDecimal(cart, "over_under_amount"),
                            Referencia = Texto(cart, "reference")
                        });
                    }
                }
            }
        }

        return recibo;
    }

    private static JsonDocument? TryParse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return null;
        try
        {
            return JsonDocument.Parse(json);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static string? Texto(JsonElement objeto, string propiedad)
    {
        if (objeto.ValueKind != JsonValueKind.Object || !objeto.TryGetProperty(propiedad, out var valor))
            return null;
        return valor.ValueKind switch
        {
            JsonValueKind.String => Limpio(valor.GetString()),
            JsonValueKind.Number => valor.GetRawText(),
            _ => null
        };
    }

    private static int? Entero(JsonElement objeto, string propiedad)
        => objeto.ValueKind == JsonValueKind.Object && objeto.TryGetProperty(propiedad, out var valor)
            ? LeerEntero(valor)
            : null;

    private static int? LeerEntero(JsonElement valor) => valor.ValueKind switch
    {
        JsonValueKind.Number when valor.TryGetInt32(out var n) => n,
        JsonValueKind.String when int.TryParse(valor.GetString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) => n,
        _ => null
    };

    /// <summary>Los importes llegan como número o como texto (<c>"13800.00"</c>), según quién armó el documento.</summary>
    private static decimal LeerDecimal(JsonElement objeto, string propiedad)
    {
        if (objeto.ValueKind != JsonValueKind.Object || !objeto.TryGetProperty(propiedad, out var valor))
            return 0m;
        return valor.ValueKind switch
        {
            JsonValueKind.Number when valor.TryGetDecimal(out var n) => n,
            JsonValueKind.String when decimal.TryParse(valor.GetString(), NumberStyles.Number, CultureInfo.InvariantCulture, out var n) => n,
            _ => 0m
        };
    }

    /// <summary>Un recibo de la cola ya leído, antes de recortarlo al movimiento que lo pide.</summary>
    private sealed class Recibo
    {
        public string? Folio { get; set; }
        public string Origen { get; set; } = string.Empty;
        public string EstatusEnvio { get; set; } = string.Empty;
        public string? Error { get; set; }
        public int Intentos { get; set; }
        public DateTime? FechaRegistro { get; set; }
        public DateTime? FechaEnvio { get; set; }
        public string? Venta { get; set; }
        public bool TieneDetalle { get; set; }
        public string? FechaDocumento { get; set; }
        public string? FechaValor { get; set; }
        public string? Organizacion { get; set; }
        public string? Sucursal { get; set; }
        public string? Departamento { get; set; }
        public string? Moneda { get; set; }
        public string? CodigoCliente { get; set; }
        public string? Socio { get; set; }
        public string? NombreSocio { get; set; }
        public string? Comentario { get; set; }
        public int? QuoteId { get; set; }
        public int? WarehouseId { get; set; }
        public HashSet<int> PagoIds { get; } = [];
        public List<EstadoCuentaReciboRenglonResponse> Renglones { get; } = [];

        /// <summary>
        /// Si el recibo lleva dinero de la cadena del pago: por el <c>memo</c> de sus
        /// renglones, por los pagos del payload (POS y crédito) o, en los recibos que no
        /// guardaron el documento, por la cotización y el almacén a los que se aplicó.
        /// </summary>
        public bool PerteneceAPago(
            HashSet<string> folios, HashSet<int> pagoIds, List<AplicacionRow> aplicaciones)
        {
            if (TieneDetalle)
                return Renglones.Any(r => r.FolioPago != null && folios.Contains(r.FolioPago));

            if (PagoIds.Overlaps(pagoIds))
                return true;

            return Origen == "Venta" && QuoteId > 0 && aplicaciones.Any(a =>
                !a.EsPos && a.QuoteId == QuoteId && a.WarehouseId == WarehouseId);
        }

        public EstadoCuentaReciboKingdeeResponse ToResponse(Func<EstadoCuentaReciboRenglonResponse, bool> incluir)
        {
            var renglones = Renglones.Where(incluir).ToList();
            return new EstadoCuentaReciboKingdeeResponse
            {
                Folio = Folio,
                Origen = Origen,
                EstatusEnvio = EstatusEnvio,
                Error = Error,
                Intentos = Intentos,
                FechaRegistro = FechaRegistro,
                FechaEnvio = FechaEnvio,
                Venta = Venta,
                TieneDetalle = TieneDetalle,
                FechaDocumento = FechaDocumento,
                FechaValor = FechaValor,
                Organizacion = Organizacion,
                Sucursal = Sucursal,
                Departamento = Departamento,
                Moneda = Moneda,
                CodigoCliente = CodigoCliente,
                Socio = Socio,
                NombreSocio = NombreSocio,
                Comentario = Comentario,
                Total = renglones.Sum(r => r.Monto),
                Renglones = renglones
            };
        }
    }

    private sealed class PagoRow
    {
        public int Id { get; set; }
        public string? Folio { get; set; }
        public decimal Monto { get; set; }
        public DateTime? FechaPago { get; set; }
        public DateTime? FechaRegistro { get; set; }
        public DateTime? FechaRevision { get; set; }
        public DateTime? FechaCancelacion { get; set; }
        public string? TipoPago { get; set; }
        public string? FormaPagoCodigo { get; set; }
        public string? FormaPago { get; set; }
        public string? FormaPagoCodigoKingdee { get; set; }
        public string? Banco { get; set; }
        public string? NumeroCuenta { get; set; }
        public string? Clabe { get; set; }
        public string? Cuenta { get; set; }
        public string? Referencia { get; set; }
        public string? Estatus { get; set; }
        public string? Departamento { get; set; }
        public string? Cotizacion { get; set; }
        public decimal? CotizacionTotal { get; set; }
        public string? SubidoPor { get; set; }
        public string? ValidadoPor { get; set; }
        public string? RechazadoPor { get; set; }
        public string? UltimaActualizacionPor { get; set; }
        public string? Comentarios { get; set; }
        public string? Observaciones { get; set; }
    }

    private sealed class CadenaRow
    {
        public int RaizId { get; set; }
        public int PagoId { get; set; }
        public int Nivel { get; set; }
        public string? Folio { get; set; }
        public decimal Monto { get; set; }
        public DateTime? FechaRegistro { get; set; }
        public string? PagoOrigen { get; set; }
    }

    private sealed class AplicacionRow
    {
        public int PaymentId { get; set; }
        public string? FolioPago { get; set; }
        public int? QuoteId { get; set; }
        public int? WarehouseId { get; set; }
        public string? Cotizacion { get; set; }
        public bool EsPos { get; set; }
        public string? Venta { get; set; }
        public decimal Monto { get; set; }
        public DateTime? Fecha { get; set; }
    }

    private sealed class ReciboRow
    {
        public int Id { get; set; }
        public string EventType { get; set; } = string.Empty;
        public int Status { get; set; }
        public int Attempts { get; set; }
        public DateTime? CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public string? LastError { get; set; }
        public string? Payload { get; set; }
        public string? RequestBody { get; set; }
        public string? ResponseBody { get; set; }
    }

    /// <summary>Rango de fechas y búsqueda sobre los movimientos ya saldados.</summary>
    private static List<EstadoCuentaMovimientoResponse> ApplyFilter(
        List<EstadoCuentaMovimientoResponse> movimientos, EstadoCuentaFilter filter)
    {
        var result = movimientos.AsEnumerable();

        if (filter.Desde.HasValue)
            result = result.Where(m => m.Fecha >= filter.Desde.Value);

        if (filter.Hasta.HasValue)
            result = result.Where(m => m.Fecha <= filter.Hasta.Value);

        if (filter.Buscar != null)
            result = result.Where(m =>
                Contains(m.Documento, filter.Buscar)
                || Contains(m.Concepto, filter.Buscar)
                || Contains(m.Tipo, filter.Buscar)
                || Contains(m.Estatus, filter.Buscar));

        return result.ToList();
    }

    private static bool Contains(string? value, string search)
        => value != null && value.Contains(search, StringComparison.OrdinalIgnoreCase);

    private sealed class CustomerRow
    {
        public int CustomerId { get; set; }
        public string? Name { get; set; }
    }

    private sealed class KpisRow
    {
        public decimal? KpiTotal { get; set; }
        public decimal? KpiFavor { get; set; }
        public decimal? KpiCreditoUsado { get; set; }
        public decimal? KpiCreditoDispo { get; set; }
        public decimal? KpiCreditoLinea { get; set; }
        public decimal? KpiSaldoAct { get; set; }
    }

    private sealed class LedgerRow
    {
        public DateTime? Fecha { get; set; }
        public string Tipo { get; set; } = string.Empty;
        public string? Concepto { get; set; }
        public string? Documento { get; set; }
        public decimal Cargo { get; set; }
        public decimal Abono { get; set; }
        public decimal Saldo { get; set; }
        public string? Estatus { get; set; }
        public int SourceId { get; set; }
    }
}
