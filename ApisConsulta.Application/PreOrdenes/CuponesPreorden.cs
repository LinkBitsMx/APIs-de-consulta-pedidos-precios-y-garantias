using ApisConsulta.Application.PreOrdenes.Requests;

namespace ApisConsulta.Application.PreOrdenes;

/// <summary>
/// Reglas de los cupones que manda el sistema de origen. Las comparten las pre-órdenes de
/// la Tienda Online (REGIONES, <c>/api/preordenes</c>) y las de Compra Anticipada surtidas
/// en CEDIS (<c>/api/compra-anticipada/preordenes</c>). Solo revisa el contenido; que el
/// folio no esté en otra pre-orden viva lo revisa cada repositorio.
/// </summary>
public static class CuponesPreorden
{
    /// <summary>Tolerancia al comparar montos.</summary>
    public const decimal Tolerancia = 0.01m;

    /// <summary>
    /// Valida los cupones contra el <paramref name="total"/> de los items en la fecha
    /// <paramref name="fechaUso"/>. Devuelve el mensaje de error, o <c>null</c> si todo
    /// cuadra; en ese caso <paramref name="descuento"/> es el descuento total.
    /// </summary>
    public static string? Validar(
        IReadOnlyList<CrearPreOrdenCuponRequest> cupones,
        decimal? couponDiscount,
        decimal total,
        DateTime fechaUso,
        out decimal descuento)
    {
        descuento = 0;

        if (cupones.Count == 0)
            return couponDiscount.GetValueOrDefault() != 0 ? "couponDiscount viene sin coupons." : null;

        if (cupones.Count > PreOrdenCatalogos.MaxCupones)
            return $"Se permiten máximo {PreOrdenCatalogos.MaxCupones} cupones por pedido.";

        var generales = cupones.Count(c => c.ScopeCount.GetValueOrDefault() == 0);
        if (generales > 1 || cupones.Count - generales > 1)
            return "Se permite un cupón general y uno de productos designados, no dos del mismo tipo.";

        // La vigencia se revisa contra la fecha del pedido: si llega a Bamboo un día
        // después, el cupón ya se usó cuando era válido.
        var dia = fechaUso.Date;
        foreach (var cupon in cupones)
        {
            var code = cupon.Code.Trim();

            if (cupon.ValidFrom.HasValue && cupon.ValidUntil.HasValue && cupon.ValidFrom.Value.Date > cupon.ValidUntil.Value.Date)
                return $"El cupón '{code}' tiene validFrom posterior a validUntil.";

            if (cupon.ValidFrom.HasValue && dia < cupon.ValidFrom.Value.Date)
                return $"El cupón '{code}' todavía no era válido el {dia:yyyy-MM-dd} (vigente desde {cupon.ValidFrom:yyyy-MM-dd}).";

            if (cupon.ValidUntil.HasValue && dia > cupon.ValidUntil.Value.Date)
                return $"El cupón '{code}' ya había vencido el {dia:yyyy-MM-dd} (vigente hasta {cupon.ValidUntil:yyyy-MM-dd}).";

            // Base sobre la que aplica: la que manda el origen o, si no viene, el total.
            var baseCupon = cupon.ScopeTotal ?? total;
            if (cupon.MinTotal.HasValue && baseCupon + Tolerancia < cupon.MinTotal.Value)
                return $"El cupón '{code}' pide un mínimo de {cupon.MinTotal:0.00} y la compra es de {baseCupon:0.00}.";

            if (cupon.FaceValue > baseCupon + Tolerancia)
                return $"El cupón '{code}' ({cupon.FaceValue:0.00}) es mayor que el monto sobre el que aplica ({baseCupon:0.00}).";
        }

        var codigos = cupones.Select(c => c.Code.Trim()).ToList();
        if (codigos.Distinct(StringComparer.OrdinalIgnoreCase).Count() != codigos.Count)
            return "coupons trae el mismo código más de una vez.";

        var sumaCupones = cupones.Sum(c => c.FaceValue);
        var monto = couponDiscount ?? sumaCupones;
        if (Math.Abs(monto - sumaCupones) > Tolerancia)
            return $"couponDiscount ({monto:0.00}) no cuadra con la suma de coupons.faceValue ({sumaCupones:0.00}).";

        if (monto > total)
            return $"couponDiscount ({monto:0.00}) es mayor que el total de la pre-orden ({total:0.00}).";

        descuento = monto;
        return null;
    }
}
