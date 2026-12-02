namespace ApisConsulta.Application.CompraAnticipada.Exceptions;

/// <summary>
/// Los datos de la pre-orden de Compra Anticipada no son válidos (sucursal, CEDIS,
/// vendedor, terminal, cliente o materiales inexistentes) o el ERP la rechazó.
/// </summary>
public class CompraAnticipadaValidationException : Exception
{
    public CompraAnticipadaValidationException(string message) : base(message) { }
}
