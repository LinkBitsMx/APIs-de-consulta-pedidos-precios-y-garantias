using ApisConsulta.Application.Interfaces;
using ApisConsulta.Application.PreOrdenes.Exceptions;
using ApisConsulta.Application.PreOrdenes.Models;
using ApisConsulta.Application.PreOrdenes.Requests;
using ApisConsulta.Application.PreOrdenes.Response;
using MediatR;

namespace ApisConsulta.Application.PreOrdenes.Commands;

public class CrearPreOrdenCommand : IRequest<PreOrdenResponse>
{
    public CrearPreOrdenRequest Datos { get; set; } = new();
}

public class CrearPreOrdenCommandHandler : IRequestHandler<CrearPreOrdenCommand, PreOrdenResponse>
{
    /// <summary>Tolerancia al comparar la suma de pagos contra el monto a pagar.</summary>
    private const decimal ToleranciaCuadre = 0.01m;

    private readonly IPreOrdenRepository _repository;

    public CrearPreOrdenCommandHandler(IPreOrdenRepository repository) => _repository = repository;

    public async Task<PreOrdenResponse> Handle(CrearPreOrdenCommand request, CancellationToken cancellationToken)
    {
        var datos = request.Datos;

        var existeCustomer = await _repository.ExisteCustomerAsync(datos.CustomerCode);
        if (!existeCustomer)
            throw new CustomerNoEncontradoException(datos.CustomerCode);

        var resueltos = new PreOrdenDatosResueltos();

        await ResolverPedidoAsync(datos);
        await ResolverAlmacenesAsync(datos, resueltos);
        await ResolverEntregaAsync(datos, resueltos);
        await ResolverVendedorAsync(datos, resueltos);

        var total = datos.Items.Sum(i => i.Quantity * i.UnitPrice);
        await ResolverCuponesAsync(datos, total, resueltos);
        ResolverPagos(datos, total - (resueltos.CouponDiscount ?? 0), resueltos);

        return await _repository.CrearAsync(datos, resueltos);
    }

    private async Task ResolverEntregaAsync(CrearPreOrdenRequest datos, PreOrdenDatosResueltos resueltos)
    {
        if (!string.IsNullOrWhiteSpace(datos.DeliveryMethod))
        {
            var metodo = datos.DeliveryMethod.Trim().ToUpperInvariant();
            if (!PreOrdenCatalogos.MetodosEntrega.Contains(metodo))
                throw new PreOrdenValidationException(
                    $"deliveryMethod '{datos.DeliveryMethod}' no es válido. " +
                    $"Valores aceptados: {string.Join(", ", PreOrdenCatalogos.MetodosEntrega)}.");

            resueltos.DeliveryMethod = metodo;
        }

        var metodoEntrega = resueltos.DeliveryMethod;
        var esPaqueteria = metodoEntrega == PreOrdenCatalogos.Paqueteria;
        var esFletera = metodoEntrega == PreOrdenCatalogos.Fletera;

        // Recolección no lleva domicilio; paquetería y fletera sí, como en la cotización.
        var requiereDireccion = esPaqueteria || esFletera;
        if (requiereDireccion && datos.ShippingAddress == null)
            throw new PreOrdenValidationException(
                $"shippingAddress es obligatorio cuando deliveryMethod es {metodoEntrega}.");

        if (!requiereDireccion && datos.ShippingAddress != null)
            throw new PreOrdenValidationException(
                $"shippingAddress solo aplica cuando deliveryMethod es " +
                $"{PreOrdenCatalogos.Paqueteria} o {PreOrdenCatalogos.Fletera}.");

        if (!esPaqueteria && datos.DeliveryServiceId.HasValue)
            throw new PreOrdenValidationException(
                $"deliveryServiceId solo aplica cuando deliveryMethod es {PreOrdenCatalogos.Paqueteria}.");

        if (!esFletera && !string.IsNullOrWhiteSpace(datos.FleteraCode))
            throw new PreOrdenValidationException(
                $"fleteraCode solo aplica cuando deliveryMethod es {PreOrdenCatalogos.Fletera}.");

        if (esPaqueteria)
            await ResolverPaqueteriaAsync(datos, resueltos);

        if (esFletera)
            await ResolverFleteraAsync(datos, resueltos);

        if (string.IsNullOrWhiteSpace(datos.BranchCode))
        {
            // Recoger en CEDIS es para pedidos de una sucursal: sin sucursal no hay a quién cargarlo.
            if (!string.IsNullOrWhiteSpace(datos.PickupWarehouseCode))
                throw new PreOrdenValidationException(
                    "branchCode es obligatorio cuando se manda pickupWarehouseCode (sucursal que hace el pedido).");

            // La Tienda Online no tiene sucursal: su recolección es en la bodega del
            // grupo que eligió el cliente (warehouseGroup).
            if (metodoEntrega == PreOrdenCatalogos.Recoleccion && resueltos.WarehouseGroup == null)
                throw new PreOrdenValidationException(
                    $"branchCode o warehouseGroup es obligatorio cuando deliveryMethod es {PreOrdenCatalogos.Recoleccion}.");
            return;
        }

        var sucursal = await _repository.GetSucursalAsync(datos.BranchCode.Trim())
            ?? throw new PreOrdenValidationException(
                $"La sucursal '{datos.BranchCode}' no existe en el catálogo de departamentos.");

        resueltos.DepartmentId = sucursal.DepartmentId;
        resueltos.BranchCode = sucursal.Code;

        await ResolverRecoleccionCedisAsync(datos, resueltos);
    }

    /// <summary>
    /// Pedido de una sucursal que el cliente recoge en un CEDIS: la pre-orden (y la
    /// cotización) es de la sucursal, y el CEDIS solo indica dónde se entrega.
    /// </summary>
    private async Task ResolverRecoleccionCedisAsync(CrearPreOrdenRequest datos, PreOrdenDatosResueltos resueltos)
    {
        if (string.IsNullOrWhiteSpace(datos.PickupWarehouseCode))
            return;

        if (resueltos.DeliveryMethod != PreOrdenCatalogos.Recoleccion)
            throw new PreOrdenValidationException(
                $"pickupWarehouseCode solo aplica cuando deliveryMethod es {PreOrdenCatalogos.Recoleccion}.");

        var codigo = datos.PickupWarehouseCode.Trim();
        var cedis = await _repository.GetCedisAsync(resueltos.DepartmentId);
        var elegido = cedis.FirstOrDefault(c => string.Equals(c.Code, codigo, StringComparison.OrdinalIgnoreCase))
            ?? throw new PreOrdenValidationException(
                $"pickupWarehouseCode '{codigo}' no es un punto de recolección de la sucursal '{resueltos.BranchCode}'. " +
                $"Consulta GET /api/PreOrdenes/opciones-entrega?branchCode={resueltos.BranchCode}.");

        resueltos.PickupWarehouseCode = elegido.Code;
    }

    /// <summary>
    /// El servicio tiene que estar activo y cubrir el C.P. del domicilio: ERP-MX solo le
    /// ofrece al vendedor las paqueterías con cobertura en ese código postal.
    /// </summary>
    private async Task ResolverPaqueteriaAsync(CrearPreOrdenRequest datos, PreOrdenDatosResueltos resueltos)
    {
        if (!datos.DeliveryServiceId.HasValue)
            throw new PreOrdenValidationException(
                $"deliveryServiceId es obligatorio cuando deliveryMethod es {PreOrdenCatalogos.Paqueteria}.");

        var postalCode = datos.ShippingAddress!.PostalCode?.Trim();
        if (string.IsNullOrEmpty(postalCode))
            throw new PreOrdenValidationException(
                $"shippingAddress.postalCode es obligatorio cuando deliveryMethod es {PreOrdenCatalogos.Paqueteria}.");

        var paqueterias = await _repository.GetPaqueteriasAsync(postalCode);
        if (!paqueterias.Any(p => p.Id == datos.DeliveryServiceId.Value))
            throw new PreOrdenValidationException(
                $"La paquetería {datos.DeliveryServiceId} no está activa o no tiene cobertura en el C.P. {postalCode}.");

        resueltos.DeliveryServiceId = datos.DeliveryServiceId.Value;
    }

    private async Task ResolverFleteraAsync(CrearPreOrdenRequest datos, PreOrdenDatosResueltos resueltos)
    {
        if (string.IsNullOrWhiteSpace(datos.FleteraCode))
            throw new PreOrdenValidationException(
                $"fleteraCode es obligatorio cuando deliveryMethod es {PreOrdenCatalogos.Fletera}.");

        var codigo = datos.FleteraCode.Trim();
        var fleteras = await _repository.GetFleterasAsync();
        var fletera = fleteras.FirstOrDefault(f => string.Equals(f.Code, codigo, StringComparison.OrdinalIgnoreCase))
            ?? throw new PreOrdenValidationException($"La fletera '{codigo}' no existe en el catálogo de fleteras.");

        resueltos.FleteraCode = fletera.Code;
    }

    /// <summary>El vendedor tiene que existir en ERP-MX con ese código y estar activo.</summary>
    private async Task ResolverVendedorAsync(CrearPreOrdenRequest datos, PreOrdenDatosResueltos resueltos)
    {
        if (string.IsNullOrWhiteSpace(datos.SellerCode))
            return;

        var codigo = datos.SellerCode.Trim();
        var vendedor = await _repository.GetVendedorAsync(codigo)
            ?? throw new PreOrdenValidationException(
                $"sellerCode '{codigo}' no corresponde a ningún vendedor activo en ERP-MX.");

        resueltos.SellerId = vendedor.Id;
    }

    /// <summary>Un pedido de la Tienda Online solo entra una vez.</summary>
    private async Task ResolverPedidoAsync(CrearPreOrdenRequest datos)
    {
        if (string.IsNullOrWhiteSpace(datos.OrderNo))
            return;

        var folio = await _repository.GetFolioPorPedidoAsync(datos.OrderNo.Trim());
        if (folio != null)
            throw new PreOrdenValidationException(
                $"El pedido '{datos.OrderNo.Trim()}' ya se recibió en la pre-orden {folio}.");
    }

    /// <summary>
    /// Grupo y almacenes de la Tienda Online: los códigos tienen que existir en el
    /// catálogo de almacenes, y los de cada producto tienen que ser del grupo.
    /// </summary>
    private async Task ResolverAlmacenesAsync(CrearPreOrdenRequest datos, PreOrdenDatosResueltos resueltos)
    {
        if (!string.IsNullOrWhiteSpace(datos.WarehouseGroup))
        {
            var grupo = datos.WarehouseGroup.Trim().ToUpperInvariant();
            if (!PreOrdenCatalogos.GruposAlmacen.Contains(grupo))
                throw new PreOrdenValidationException(
                    $"warehouseGroup '{datos.WarehouseGroup}' no es válido. " +
                    $"Valores aceptados: {string.Join(", ", PreOrdenCatalogos.GruposAlmacen)}.");
            resueltos.WarehouseGroup = grupo;
        }

        var delGrupo = datos.Warehouses
            .Where(w => !string.IsNullOrWhiteSpace(w.Code))
            .Select(w => w.Code.Trim())
            .ToHashSet();
        var porProducto = datos.Items
            .SelectMany(i => i.WarehouseCodes ?? [])
            .Where(c => !string.IsNullOrWhiteSpace(c))
            .Select(c => c.Trim())
            .ToHashSet();

        var todos = delGrupo.Union(porProducto).ToList();
        if (todos.Count == 0)
            return;

        var existentes = (await _repository.GetAlmacenesExistentesAsync(string.Join(",", todos))).ToHashSet();
        var desconocidos = todos.Where(c => !existentes.Contains(c)).ToList();
        if (desconocidos.Count > 0)
            throw new PreOrdenValidationException(
                $"Almacenes que no existen en el catálogo: {string.Join(", ", desconocidos)}.");

        if (delGrupo.Count > 0)
        {
            var fuera = porProducto.Where(c => !delGrupo.Contains(c)).ToList();
            if (fuera.Count > 0)
                throw new PreOrdenValidationException(
                    $"items.warehouseCodes trae almacenes que no están en warehouses: {string.Join(", ", fuera)}.");
        }
    }

    /// <summary>
    /// El cupón ya viene restado de payments: couponDiscount tiene que ser la suma de
    /// los faceValue y cada folio solo se puede usar una vez. Se revisan también las
    /// reglas del cupón (máximo uno general y uno de productos designados, vigencia y
    /// monto mínimo).
    /// </summary>
    private async Task ResolverCuponesAsync(
        CrearPreOrdenRequest datos, decimal total, PreOrdenDatosResueltos resueltos)
    {
        // La vigencia se revisa contra la fecha del pedido: si llega a Bamboo un día
        // después, el cupón ya se usó cuando era válido.
        var fechaUso = (datos.OrderDate ?? DateTime.Today).Date;
        var error = CuponesPreorden.Validar(datos.Coupons, datos.CouponDiscount, total, fechaUso, out var descuento);
        if (error != null)
            throw new PreOrdenValidationException(error);

        if (datos.Coupons.Count == 0)
            return;

        foreach (var codigo in datos.Coupons.Select(c => c.Code.Trim()))
        {
            if (await _repository.ExisteCuponAsync(codigo))
                throw new PreOrdenValidationException($"El cupón '{codigo}' ya está en otra pre-orden que no se ha cancelado.");
        }

        resueltos.CouponDiscount = descuento;
    }

    /// <summary>
    /// <paramref name="total"/> es el monto a pagar: el total de los items menos el
    /// descuento por cupones.
    /// </summary>
    private static void ResolverPagos(
        CrearPreOrdenRequest datos, decimal total, PreOrdenDatosResueltos resueltos)
    {
        if (datos.Payments.Count == 0)
            return;

        foreach (var pago in datos.Payments)
        {
            var metodo = pago.Method.Trim().ToUpperInvariant();
            if (!PreOrdenCatalogos.FormasPago.TryGetValue(metodo, out var formaPagoId))
                throw new PreOrdenValidationException(
                    $"payments.method '{pago.Method}' no es válido. " +
                    $"Valores aceptados: {string.Join(", ", PreOrdenCatalogos.FormasPago.Keys)}.");

            resueltos.Payments.Add(new PreOrdenPagoResuelto
            {
                Method = metodo,
                PaymentFormId = formaPagoId,
                Amount = pago.Amount,
                PaymentDate = pago.PaymentDate?.Date
            });
        }

        var asignado = resueltos.Payments.Sum(p => p.Amount);
        if (Math.Abs(asignado - total) > ToleranciaCuadre)
            throw new PreOrdenValidationException(
                resueltos.CouponDiscount.HasValue
                    ? $"La suma de payments ({asignado:0.00}) no cuadra con el total de la pre-orden menos el cupón ({total:0.00})."
                    : $"La suma de payments ({asignado:0.00}) no cuadra con el total de la pre-orden ({total:0.00}).");
    }
}
