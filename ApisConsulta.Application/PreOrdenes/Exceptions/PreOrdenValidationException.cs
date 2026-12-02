namespace ApisConsulta.Application.PreOrdenes.Exceptions;

/// <summary>
/// Los datos de entrega, cupón o pago de la pre-orden no son válidos (sucursal
/// inexistente, cupón no disponible, pagos que no cuadran, etc.).
/// </summary>
public class PreOrdenValidationException : Exception
{
    public PreOrdenValidationException(string message) : base(message) { }
}
