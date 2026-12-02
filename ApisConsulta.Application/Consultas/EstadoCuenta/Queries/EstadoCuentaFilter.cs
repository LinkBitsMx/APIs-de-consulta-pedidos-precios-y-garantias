namespace ApisConsulta.Application.Consultas.EstadoCuenta.Queries;

/// <summary>
/// Filtros del estado de cuenta del cliente, los mismos que ofrece la pantalla del ERP:
/// rango de fechas sobre los movimientos (<c>desde</c>/<c>hasta</c>), texto libre
/// (<c>buscar</c>) y paginación (<c>mostrar</c>).
/// </summary>
public class EstadoCuentaFilter
{
    public const int MaxPageSize = 200;

    /// <summary>Movimientos con fecha en o después de este día.</summary>
    public DateTime? Desde { get; set; }

    /// <summary>Movimientos con fecha en o antes de este día. Incluye el día completo.</summary>
    public DateTime? Hasta { get; set; }

    /// <summary>
    /// Coincidencia parcial sobre el folio/documento, el folio de la venta en BambooERP,
    /// el tipo de movimiento o su estatus.
    /// </summary>
    public string? Buscar { get; set; }

    public int Pagina { get; set; } = 1;
    public int TamanoPagina { get; set; } = 50;

    public EstadoCuentaFilter Normalized() => new()
    {
        Desde = Desde?.Date,
        // Hasta se recibe como día y se compara contra un datetime: toma el día completo
        // cuando no se manda la hora.
        Hasta = Hasta.HasValue && Hasta.Value.TimeOfDay == TimeSpan.Zero
            ? Hasta.Value.AddDays(1).AddTicks(-1)
            : Hasta,
        Buscar = string.IsNullOrWhiteSpace(Buscar) ? null : Buscar.Trim(),
        Pagina = Pagina < 1 ? 1 : Pagina,
        TamanoPagina = TamanoPagina switch
        {
            < 1 => 50,
            > MaxPageSize => MaxPageSize,
            _ => TamanoPagina
        }
    };
}
