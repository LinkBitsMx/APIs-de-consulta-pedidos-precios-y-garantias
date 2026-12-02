using ApisConsulta.Application.Consultas.EstadoCuenta.Queries;
using ApisConsulta.Application.Consultas.EstadoCuenta.Response;

namespace ApisConsulta.Application.Interfaces;

public interface IEstadoCuentaRepository
{
    /// <summary>
    /// Estado de cuenta del cliente: resumen de saldos y página de movimientos con su
    /// saldo acumulado. <c>null</c> cuando el cliente no existe.
    /// </summary>
    Task<EstadoCuentaResponse?> GetEstadoCuentaAsync(string customerCode, EstadoCuentaFilter filter);
}
