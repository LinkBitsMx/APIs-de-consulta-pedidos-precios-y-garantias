namespace ApisConsulta.Application.Replenishments.Exceptions;

/// <summary>
/// The request cannot be served as it came: it is answered with 400 and the message,
/// never with an empty page that would read as "there are no replenishments".
/// </summary>
public class ReplenishmentValidationException : Exception
{
    public ReplenishmentValidationException(string message) : base(message) { }
}
