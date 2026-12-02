using ApisConsulta.Application.PreOrdenes.Requests;

namespace ApisConsulta.Application.CompraAnticipada.Models;

/// <summary>Sucursal que vende, resuelta desde <c>departments.code</c>.</summary>
public class SucursalCompraInfo
{
    /// <summary><c>starnet_branches.id</c> (= <c>PreorderPurchases.BranchId</c>).</summary>
    public int BranchId { get; set; }
    public string BranchName { get; set; } = string.Empty;

    /// <summary>Prefijo del folio: <c>prefijoCode</c> o, si no hay, <c>code</c> de la sucursal.</summary>
    public string FolioPrefix { get; set; } = string.Empty;
}

/// <summary>Almacén CEDIS resuelto desde <c>starnet_warehouses.code</c>.</summary>
public class CedisInfo
{
    public int WarehouseId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
}

public class UsuarioInfo
{
    public int UserId { get; set; }
    public string Name { get; set; } = string.Empty;
}

public class ClienteCompraInfo
{
    public int CustomerId { get; set; }
    public string Name { get; set; } = string.Empty;

    /// <summary><c>Customer_categories.id</c>: lista de precios del cliente.</summary>
    public int? PriceType { get; set; }
}

/// <summary>Material con su nombre y el precio que le toca hoy según la regla del ERP.</summary>
public class MaterialPrecioInfo
{
    /// <summary>Posición del renglón en <c>items[]</c> (0..N-1); el SKU puede repetirse.</summary>
    public int Idx { get; set; }

    public string MaterialNumber { get; set; } = string.Empty;
    public decimal Qty { get; set; }
    public string? MaterialName { get; set; }
    public decimal? Price { get; set; }

    /// <summary>Almacén del que sale el renglón (se llena después de resolverlo).</summary>
    public int? WarehouseId { get; set; }
}

/// <summary>Almacén resuelto desde <c>starnet_warehouses.code</c>.</summary>
public class AlmacenInfo
{
    public int WarehouseId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
}

/// <summary>Todo lo necesario para insertar la pre-orden, ya validado.</summary>
public class PreordenCedisResuelta
{
    public SucursalCompraInfo Sucursal { get; set; } = new();
    public CedisInfo Cedis { get; set; } = new();
    public UsuarioInfo Vendedor { get; set; } = new();
    public UsuarioInfo Capturista { get; set; } = new();
    public ClienteCompraInfo? Cliente { get; set; }
    public string TerminalCode { get; set; } = string.Empty;
    public string? Notes { get; set; }

    /// <summary>Número de pedido de la Tienda Online; null si no viene.</summary>
    public string? OrderNo { get; set; }

    /// <summary>Creada o Borrador.</summary>
    public string Status { get; set; } = "Creada";

    public List<MaterialPrecioInfo> Items { get; set; } = [];

    /// <summary>Suma de los cupones; null si no trae.</summary>
    public decimal? CouponDiscount { get; set; }

    public List<CrearPreOrdenCuponRequest> Coupons { get; set; } = [];
    public CrearPreOrdenDireccionRequest? ShippingAddress { get; set; }
}
