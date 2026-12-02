namespace ApisConsulta.Application.Consultas.EstadoCuenta.Response;

/// <summary>
/// Estado de cuenta del cliente: el resumen con los saldos de la cuenta y los
/// movimientos (cargos y abonos) con su saldo acumulado, tal como lo muestra la
/// pantalla del ERP. Los movimientos salen de <c>vw_customer_ledger</c> y las tarjetas
/// del resumen de <c>spGetKpisCustomer</c>, las mismas fuentes que usa el ERP.
/// </summary>
public class EstadoCuentaResponse
{
    public string CodigoCliente { get; set; } = string.Empty;
    public string? Cliente { get; set; }
    public EstadoCuentaResumenResponse Resumen { get; set; } = new();
    public int Pagina { get; set; }
    public int TamanoPagina { get; set; }
    public int TotalRegistros { get; set; }
    public int TotalPaginas { get; set; }
    public List<EstadoCuentaMovimientoResponse> Movimientos { get; set; } = [];
}

/// <summary>
/// Los saldos de la cuenta del cliente, las mismas tarjetas del resumen del ERP,
/// calculadas por <c>spGetKpisCustomer</c>. Cubren toda la historia del cliente,
/// no el rango de fechas del filtro.
/// </summary>
public class EstadoCuentaResumenResponse
{
    /// <summary>Total facturado al cliente (<c>kpi_total</c>).</summary>
    public decimal TotalCompras { get; set; }

    /// <summary>
    /// Saldo disponible a favor del cliente (<c>kpi_favor</c>): saldos de garantías sin
    /// aplicar, sobrantes de pedidos ya facturados, anticipos sin aplicar y cupones
    /// vigentes.
    /// </summary>
    public decimal SaldoAFavor { get; set; }

    /// <summary>Crédito usado según <c>vw_credits</c> (<c>kpi_credito_usado</c>). Cero si el cliente no tiene línea.</summary>
    public decimal CreditoUsado { get; set; }

    /// <summary>Línea de crédito menos crédito usado (<c>kpi_credito_dispo</c>).</summary>
    public decimal CreditoDisponible { get; set; }

    /// <summary>Línea de crédito autorizada (<c>kpi_credito_linea</c>). Cero si no tiene.</summary>
    public decimal LineaCredito { get; set; }

    /// <summary>
    /// Saldo corrido de la cuenta (<c>kpi_saldo_act</c>): positivo si el cliente debe,
    /// negativo si tiene pagos por encima de lo facturado.
    /// </summary>
    public decimal SaldoActual { get; set; }
}

/// <summary>
/// Un renglón del estado de cuenta tal como lo arma <c>vw_customer_ledger</c>: una
/// venta de contado o a crédito, un pago, una devolución, una venta POS o una
/// aplicación de garantía/cupón, con el saldo de la cuenta después del movimiento.
/// </summary>
public class EstadoCuentaMovimientoResponse
{
    /// <summary>Fecha del movimiento; nula en movimientos sin fecha (p. ej. saldos a favor aplicados).</summary>
    public DateTime? Fecha { get; set; }

    /// <summary>
    /// Tipo de movimiento de la vista del ERP: <c>Venta</c>, <c>Credito</c>, <c>Pago</c>,
    /// <c>Venta POS</c>, <c>Devolucion</c>, <c>Pago (sobrante)</c>,
    /// <c>Saldo a Favor. (Garantias)</c>, <c>Cupon. (Garantias)</c>,
    /// <c>Aplicacion Nota Garantia</c> o <c>Aplicacion Nota Garantia SF</c>.
    /// </summary>
    public string Tipo { get; set; } = string.Empty;

    /// <summary>Concepto del movimiento (p. ej. <c>Pago Anticipo.</c>, <c>Venta</c>).</summary>
    public string? Concepto { get; set; }

    /// <summary>Folio del documento: <c>bill_code</c>, folio del pago, ticket o cupón.</summary>
    public string? Documento { get; set; }

    /// <summary>Importe que carga saldo. Cero en abonos.</summary>
    public decimal Cargo { get; set; }

    /// <summary>Importe que abona saldo. Cero en cargos.</summary>
    public decimal Abono { get; set; }

    /// <summary>Saldo de la cuenta después de este movimiento, en orden cronológico.</summary>
    public decimal Saldo { get; set; }

    /// <summary>Estatus del movimiento según la vista del ERP.</summary>
    public string? Estatus { get; set; }

    /// <summary>
    /// Detalle del pago, los mismos datos de la pantalla "Información del Pago" del ERP.
    /// Solo en movimientos de tipo <c>Pago</c>; nulo en los demás.
    /// </summary>
    public EstadoCuentaPagoResponse? Pago { get; set; }

    /// <summary>
    /// Recibos de cobro (收款单) que el ERP mandó a Kingdee por este movimiento. En una
    /// venta, los recibos amarrados a su folio; en un pago, los recibos donde viajó ese
    /// pago o alguno de sus sobrantes, con solo los renglones de ese pago. Vacío cuando
    /// no se mandó ninguno.
    /// </summary>
    public List<EstadoCuentaReciboKingdeeResponse> RecibosKingdee { get; set; } = [];
}

/// <summary>
/// Un pago tal como lo muestra la pantalla "Información del Pago" del ERP
/// (<c>Payments</c> con su banco, cuenta, forma de pago, cotización y usuarios), más a
/// dónde se aplicó y los sobrantes que generó.
/// </summary>
public class EstadoCuentaPagoResponse
{
    public int Id { get; set; }
    public string? Folio { get; set; }
    public decimal Monto { get; set; }

    /// <summary>Fecha del depósito o transferencia según el comprobante.</summary>
    public DateTime? FechaPago { get; set; }

    /// <summary>Cuándo se subió el pago al ERP.</summary>
    public DateTime? FechaRegistro { get; set; }

    /// <summary>Cuándo lo revisó finanzas. Nulo si no se ha revisado.</summary>
    public DateTime? FechaRevision { get; set; }

    public DateTime? FechaCancelacion { get; set; }

    /// <summary>Tipo de pago del ERP (<c>Payments.PaymentType</c>), p. ej. anticipo o cuenta.</summary>
    public string? TipoPago { get; set; }

    /// <summary>Código SAT de la forma de pago (<c>sat_FormaPago.vchCode</c>), p. ej. <c>01</c>.</summary>
    public string? FormaPagoCodigo { get; set; }

    /// <summary>Forma de pago, p. ej. <c>Deposito en efectivo</c>.</summary>
    public string? FormaPago { get; set; }

    /// <summary>
    /// Código de la forma de pago en el recibo de Kingdee (<c>sat_FormaPago.kingdeeCode</c>),
    /// el que viaja en <c>SettleType_code</c>. Es el catálogo de hoy: lo que se mandó en su
    /// momento está en los renglones de <c>recibosKingdee</c>.
    /// </summary>
    public string? FormaPagoCodigoKingdee { get; set; }

    public string? Banco { get; set; }
    public string? NumeroCuenta { get; set; }
    public string? Clabe { get; set; }

    /// <summary>Razón social que recibe el dinero (<c>origen_cuenta.cuenta</c>), p. ej. <c>MASSIVE HOME SA DE CV</c>.</summary>
    public string? Cuenta { get; set; }

    public string? Referencia { get; set; }
    public string? Estatus { get; set; }
    public string? Departamento { get; set; }

    /// <summary>Folio de la cotización a la que se subió el pago, p. ej. <c>2609-02728</c>.</summary>
    public string? Cotizacion { get; set; }

    public decimal? CotizacionTotal { get; set; }
    public string? SubidoPor { get; set; }
    public string? ValidadoPor { get; set; }
    public string? RechazadoPor { get; set; }
    public string? UltimaActualizacionPor { get; set; }
    public string? Comentarios { get; set; }
    public string? Observaciones { get; set; }

    /// <summary>
    /// Pagos de sobrante que nacieron de este pago (<c>Payments.OriginPaymentId</c>), de
    /// todos los niveles de la cadena. El estado de cuenta no los lista como
    /// movimientos, pero son los que aparecen en el <c>memo</c> de los recibos cuando el
    /// remanente se aplicó a otra venta.
    /// </summary>
    public List<EstadoCuentaSobranteResponse> Sobrantes { get; set; } = [];

    /// <summary>A qué ventas se aplicó el dinero, de este pago y de sus sobrantes.</summary>
    public List<EstadoCuentaAplicacionResponse> Aplicaciones { get; set; } = [];
}

/// <summary>Un pago de sobrante de la cadena de un pago.</summary>
public class EstadoCuentaSobranteResponse
{
    public int Id { get; set; }
    public string? Folio { get; set; }
    public decimal Monto { get; set; }
    public DateTime? FechaRegistro { get; set; }

    /// <summary>Folio del pago del que nació.</summary>
    public string? PagoOrigen { get; set; }
}

/// <summary>Una aplicación del pago a una venta (<c>PaymentApplications</c>).</summary>
public class EstadoCuentaAplicacionResponse
{
    /// <summary>Folio del pago que se aplicó: el pago mismo o uno de sus sobrantes.</summary>
    public string? FolioPago { get; set; }

    /// <summary>Folio de la cotización en el ERP.</summary>
    public string? Cotizacion { get; set; }

    /// <summary>
    /// Folio de la venta en Kingdee: <c>XSCKD...</c> o el ticket POS. Nulo si la venta
    /// todavía no se genera en Kingdee.
    /// </summary>
    public string? Venta { get; set; }

    public bool EsPos { get; set; }
    public decimal Monto { get; set; }
    public DateTime? Fecha { get; set; }
}

/// <summary>
/// Un recibo de cobro (收款单, <c>CreateARReceiveBill</c>) tal como el ERP lo mandó a
/// Kingdee, leído de la cola de envíos (<c>ApiOutbox</c>). Los datos son los que se
/// mandaron, no los que el ERP armaría hoy.
/// </summary>
public class EstadoCuentaReciboKingdeeResponse
{
    /// <summary>Folio del recibo en Kingdee (<c>SKD...</c>). Nulo si Kingdee no lo creó.</summary>
    public string? Folio { get; set; }

    /// <summary>
    /// Origen del recibo: <c>Venta</c> (cobro de una cotización), <c>Venta POS</c>
    /// (pagos vinculados a un ticket de mostrador) o <c>Credito</c> (abono a una venta a
    /// crédito).
    /// </summary>
    public string Origen { get; set; } = string.Empty;

    /// <summary>
    /// Estatus del envío: <c>Pendiente</c>, <c>Procesando</c>, <c>Enviado</c>,
    /// <c>Fallido</c> o <c>Inconsistente</c>.
    /// </summary>
    public string EstatusEnvio { get; set; } = string.Empty;

    /// <summary>Motivo del último rechazo de Kingdee, si lo hubo.</summary>
    public string? Error { get; set; }

    public int Intentos { get; set; }
    public DateTime? FechaRegistro { get; set; }
    public DateTime? FechaEnvio { get; set; }

    /// <summary>Folio de la venta a la que se amarra el recibo (<c>verify_no</c>).</summary>
    public string? Venta { get; set; }

    /// <summary>
    /// <c>false</c> en los recibos anteriores a que la cola guardara el documento: de
    /// esos solo se conocen el folio, la venta y el estatus, y los demás campos llegan
    /// nulos.
    /// </summary>
    public bool TieneDetalle { get; set; }

    /// <summary><c>bill_date</c> del recibo.</summary>
    public string? FechaDocumento { get; set; }

    /// <summary><c>value_date</c> del recibo.</summary>
    public string? FechaValor { get; set; }

    /// <summary>Organización de Kingdee (<c>branch_code</c>), p. ej. <c>801</c>.</summary>
    public string? Organizacion { get; set; }

    /// <summary>Sucursal de cobro (<c>settle_branch_code</c>), p. ej. <c>801.01.01</c>.</summary>
    public string? Sucursal { get; set; }

    /// <summary><c>dept_code</c> del recibo.</summary>
    public string? Departamento { get; set; }

    /// <summary><c>currency_code</c> del recibo.</summary>
    public string? Moneda { get; set; }

    /// <summary><c>customer_code</c>: el cliente, o la sucursal en las tiendas.</summary>
    public string? CodigoCliente { get; set; }

    /// <summary><c>member_card_no</c>: el código del cliente del ERP.</summary>
    public string? Socio { get; set; }

    /// <summary><c>member_name</c> del recibo.</summary>
    public string? NombreSocio { get; set; }

    /// <summary><c>remark</c>: los folios de los pagos del recibo.</summary>
    public string? Comentario { get; set; }

    /// <summary>Suma de los renglones que trae esta respuesta.</summary>
    public decimal Total { get; set; }

    public List<EstadoCuentaReciboRenglonResponse> Renglones { get; set; } = [];
}

/// <summary>Un renglón (<c>carts[]</c>) del recibo de cobro: un pago aplicado.</summary>
public class EstadoCuentaReciboRenglonResponse
{
    /// <summary>Folio del pago (<c>memo</c>).</summary>
    public string? FolioPago { get; set; }

    /// <summary>Forma de liquidación (<c>SettleType_code</c>), p. ej. <c>JSFS04_SYS</c>.</summary>
    public string? FormaLiquidacion { get; set; }

    /// <summary><c>receive_bank_account</c>: CLABE o cuenta fija de la sucursal. Vacío en efectivo.</summary>
    public string? CuentaBancaria { get; set; }

    /// <summary><c>receive_cash_account</c>: cuenta de efectivo del departamento. Vacío si hay banco.</summary>
    public string? CuentaEfectivo { get; set; }

    /// <summary><c>inner_account_no</c>: cuenta interna del departamento.</summary>
    public string? CuentaInterna { get; set; }

    /// <summary><c>Amount</c>.</summary>
    public decimal Monto { get; set; }

    /// <summary><c>handling_charge_fee</c>.</summary>
    public decimal Comision { get; set; }

    /// <summary><c>over_under_amount</c>.</summary>
    public decimal Diferencia { get; set; }

    /// <summary><c>reference</c>: la referencia bancaria del pago.</summary>
    public string? Referencia { get; set; }
}
