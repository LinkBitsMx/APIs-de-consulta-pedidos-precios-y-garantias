namespace ApisConsulta.Application.Shipping.Exceptions;

/// <summary>
/// The request cannot be quoted as it came: answered with 400 and the message, never
/// with a cost of 0 that would read as "free shipping".
/// </summary>
public class ShippingValidationException : Exception
{
    public ShippingValidationException(string message) : base(message) { }
}
