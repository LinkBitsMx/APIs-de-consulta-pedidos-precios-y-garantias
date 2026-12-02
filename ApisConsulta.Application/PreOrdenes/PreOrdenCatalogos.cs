namespace ApisConsulta.Application.PreOrdenes;

/// <summary>
/// Valores aceptados en la pre-orden para método de entrega y forma de pago, alineados
/// con los catálogos que ya usa ERP-MX al trabajar la cotización.
/// </summary>
public static class PreOrdenCatalogos
{
    public const string Recoleccion = "RECOLECCION";
    public const string Paqueteria = "PAQUETERIA";
    public const string Fletera = "FLETERA";

    /// <summary>
    /// Métodos de entrega. Son las tres "Formas de Entrega" de la cotización en ERP-MX:
    /// RECOLECCION = 1 (recoge en sucursal), PAQUETERIA = 2 (un servicio de
    /// <c>delivery_services_config</c>, incluida nuestra "Entrega a Domicilio") y
    /// FLETERA = 3 (fletera de la categoría de envíos de <c>starnet_products</c>).
    /// </summary>
    public static readonly IReadOnlySet<string> MetodosEntrega =
        new HashSet<string>(StringComparer.OrdinalIgnoreCase) { Recoleccion, Paqueteria, Fletera };

    /// <summary>Grupos de almacenes que ofrece la Tienda Online (REGIONES).</summary>
    public static readonly IReadOnlySet<string> GruposAlmacen =
        new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "CDMX", "GDL", "CDMX+GDL" };

    /// <summary>Máximo de cupones por pedido: uno general y uno de productos designados.</summary>
    public const int MaxCupones = 2;

    /// <summary>
    /// Formas de pago del catálogo y su <c>sat_FormaPago.ID</c>, el mismo que guarda
    /// <c>Payments.PaymentFormId</c> en ERP-MX.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, int> FormasPago =
        new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
        {
            ["EFECTIVO"] = 1,          // 01 Efectivo
            ["TRANSFERENCIA"] = 3,     // 03 Transferencia
            ["TARJETA_CREDITO"] = 4,   // 04 Tarjeta de crédito
            ["TARJETA_DEBITO"] = 18,   // 28 Tarjeta de débito
            ["DEPOSITO"] = 23,         // 01 Depósito en efectivo
        };
}
