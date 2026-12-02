using ApisConsulta.Application.CompraAnticipada.Exceptions;
using ApisConsulta.Application.CompraAnticipada.Models;
using ApisConsulta.Application.CompraAnticipada.Requests;
using ApisConsulta.Application.CompraAnticipada.Response;
using ApisConsulta.Application.Interfaces;
using ApisConsulta.Application.PreOrdenes;
using MediatR;

namespace ApisConsulta.Application.CompraAnticipada.Commands;

public class CrearPreordenCedisCommand : IRequest<PreordenCompraResponse>
{
    public CrearPreordenCedisRequest Datos { get; set; } = new();
}

/// <summary>
/// Valida y resuelve todo contra el catálogo del ERP antes de insertar: así la pre-orden
/// queda igual que una capturada en ERP-MX y los tableros, el surtido y el envío a K3 la
/// procesan sin distinguir de dónde vino.
/// </summary>
public class CrearPreordenCedisCommandHandler : IRequestHandler<CrearPreordenCedisCommand, PreordenCompraResponse>
{
    private const string StatusCreada = "Creada";
    private const string StatusBorrador = "Borrador";

    private readonly ICompraAnticipadaRepository _repository;

    public CrearPreordenCedisCommandHandler(ICompraAnticipadaRepository repository) => _repository = repository;

    public async Task<PreordenCompraResponse> Handle(CrearPreordenCedisCommand request, CancellationToken cancellationToken)
    {
        var datos = request.Datos;
        var resuelta = new PreordenCedisResuelta
        {
            Status = ResolverStatus(datos.Status),
            Notes = string.IsNullOrWhiteSpace(datos.Notes) ? null : datos.Notes.Trim(),
            OrderNo = string.IsNullOrWhiteSpace(datos.OrderNo) ? null : datos.OrderNo.Trim()
        };

        // Un pedido de la Tienda Online solo entra una vez (igual que REGIONES).
        if (resuelta.OrderNo != null)
        {
            var folio = await _repository.GetFolioPorPedidoAsync(resuelta.OrderNo);
            if (folio != null)
                throw new CompraAnticipadaValidationException(
                    $"El pedido '{resuelta.OrderNo}' ya se recibió en la pre-orden {folio}.");
        }

        resuelta.Sucursal = await _repository.GetSucursalAsync(datos.BranchCode.Trim())
            ?? throw new CompraAnticipadaValidationException(
                $"branchCode '{datos.BranchCode}' no existe o no está ligada a una sucursal.");

        resuelta.Cedis = await _repository.GetCedisAsync(datos.CedisCode.Trim())
            ?? throw new CompraAnticipadaValidationException(
                $"cedisCode '{datos.CedisCode}' no es un almacén CEDIS. Consulta GET /api/compra-anticipada/cedis.");

        resuelta.Vendedor = await _repository.GetUsuarioActivoAsync(datos.SellerId)
            ?? throw new CompraAnticipadaValidationException(
                $"sellerId {datos.SellerId} no existe o está inactivo.");

        resuelta.Capturista = datos.CreatedBy is null || datos.CreatedBy == datos.SellerId
            ? resuelta.Vendedor
            : await _repository.GetUsuarioActivoAsync(datos.CreatedBy.Value)
              ?? throw new CompraAnticipadaValidationException(
                  $"createdBy {datos.CreatedBy} no existe o está inactivo.");

        resuelta.TerminalCode = datos.TerminalCode.Trim();
        if (!await _repository.TerminalEsDeSucursalAsync(resuelta.TerminalCode, resuelta.Sucursal.BranchId))
            throw new CompraAnticipadaValidationException(
                $"terminalCode '{datos.TerminalCode}' no es una terminal activa de {resuelta.Sucursal.BranchName}.");

        if (!string.IsNullOrWhiteSpace(datos.CustomerCode))
            resuelta.Cliente = await _repository.GetClienteAsync(datos.CustomerCode.Trim())
                ?? throw new CompraAnticipadaValidationException(
                    $"customerCode '{datos.CustomerCode}' no existe.");

        resuelta.Items = await ResolverItemsAsync(datos, resuelta);
        await ResolverAlmacenesAsync(datos, resuelta);
        await ResolverCuponesAsync(datos, resuelta);
        resuelta.ShippingAddress = datos.ShippingAddress;

        var orderId = await _repository.CrearPreordenCedisAsync(resuelta);

        return await _repository.GetByIdAsync(orderId)
            ?? throw new InvalidOperationException($"La pre-orden {orderId} se creó pero no se pudo leer.");
    }

    private static string ResolverStatus(string? status)
    {
        if (string.IsNullOrWhiteSpace(status))
            return StatusCreada;

        if (status.Trim().Equals(StatusCreada, StringComparison.OrdinalIgnoreCase))
            return StatusCreada;
        if (status.Trim().Equals(StatusBorrador, StringComparison.OrdinalIgnoreCase))
            return StatusBorrador;

        throw new CompraAnticipadaValidationException(
            $"status '{status}' no es válido. Valores aceptados: {StatusCreada}, {StatusBorrador}.");
    }

    private async Task<List<MaterialPrecioInfo>> ResolverItemsAsync(
        CrearPreordenCedisRequest datos, PreordenCedisResuelta resuelta)
    {
        var items = datos.Items
            .Select(i => (MaterialNumber: i.MaterialNumber.Trim(), i.Qty))
            .ToList();

        // El mismo SKU puede salir de varios almacenes (un renglón por almacén); solo se
        // rechaza repetido en el MISMO almacén. Sin warehouseCode, el almacén es el CEDIS.
        var cedis = datos.CedisCode.Trim();
        var repetidos = datos.Items
            .GroupBy(i => (
                    Material: i.MaterialNumber.Trim().ToUpperInvariant(),
                    Almacen: (string.IsNullOrWhiteSpace(i.WarehouseCode) ? cedis : i.WarehouseCode.Trim()).ToUpperInvariant()))
            .Where(g => g.Count() > 1)
            .Select(g => $"{g.Key.Material} en el almacén {g.Key.Almacen}")
            .ToList();
        if (repetidos.Count > 0)
            throw new CompraAnticipadaValidationException(
                $"Materiales repetidos: {string.Join(", ", repetidos)}. Suma la cantidad en un solo renglón por almacén.");

        var materiales = await _repository.GetMaterialesAsync(
            resuelta.Sucursal.BranchId, resuelta.Cliente?.PriceType, items);

        var sinCatalogo = materiales.Where(m => m.MaterialName is null).Select(m => m.MaterialNumber)
            .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (sinCatalogo.Count > 0)
            throw new CompraAnticipadaValidationException(
                $"Materiales que no existen en el catálogo de {resuelta.Sucursal.BranchName}: {string.Join(", ", sinCatalogo)}.");

        var sinPrecio = materiales.Where(m => m.Price is null or <= 0).Select(m => m.MaterialNumber)
            .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (sinPrecio.Count > 0)
            throw new CompraAnticipadaValidationException(
                $"Materiales sin precio para este cliente: {string.Join(", ", sinPrecio)}.");

        return materiales;
    }

    /// <summary>
    /// Almacén de cada SKU: el de <c>items[].warehouseCode</c> o, si no viene, el CEDIS de la
    /// orden. Se acepta cualquier almacén del catálogo, como en REGIONES.
    /// </summary>
    private async Task ResolverAlmacenesAsync(CrearPreordenCedisRequest datos, PreordenCedisResuelta resuelta)
    {
        var codigos = datos.Items
            .Where(i => !string.IsNullOrWhiteSpace(i.WarehouseCode))
            .Select(i => i.WarehouseCode!.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        var almacenes = codigos.Count == 0
            ? []
            : await _repository.GetAlmacenesAsync(codigos);

        var faltantes = codigos
            .Where(c => !almacenes.Any(a => a.Code.Equals(c, StringComparison.OrdinalIgnoreCase)))
            .ToList();
        if (faltantes.Count > 0)
            throw new CompraAnticipadaValidationException(
                $"Almacenes que no existen en el catálogo: {string.Join(", ", faltantes)}.");

        // Por posición: con el mismo SKU en varios almacenes, el código no identifica el renglón.
        for (var idx = 0; idx < datos.Items.Count; idx++)
        {
            var item = datos.Items[idx];
            var material = resuelta.Items.First(m => m.Idx == idx);

            material.WarehouseId = string.IsNullOrWhiteSpace(item.WarehouseCode)
                ? resuelta.Cedis.WarehouseId
                : almacenes.First(a => a.Code.Equals(item.WarehouseCode.Trim(), StringComparison.OrdinalIgnoreCase)).WarehouseId;
        }
    }

    /// <summary>Mismas reglas que REGIONES; el total es el de los precios ya calculados.</summary>
    private async Task ResolverCuponesAsync(CrearPreordenCedisRequest datos, PreordenCedisResuelta resuelta)
    {
        var total = resuelta.Items.Sum(i => i.Qty * (i.Price ?? 0));
        var fechaUso = (datos.OrderDate ?? DateTime.Today).Date;

        var error = CuponesPreorden.Validar(datos.Coupons, datos.CouponDiscount, total, fechaUso, out var descuento);
        if (error != null)
            throw new CompraAnticipadaValidationException(error);

        if (datos.Coupons.Count == 0)
            return;

        foreach (var codigo in datos.Coupons.Select(c => c.Code.Trim()))
        {
            if (await _repository.CuponEnUsoAsync(codigo))
                throw new CompraAnticipadaValidationException(
                    $"El cupón '{codigo}' ya está en otra pre-orden que no se ha cancelado.");
        }

        resuelta.Coupons = datos.Coupons;
        resuelta.CouponDiscount = descuento;
    }
}
