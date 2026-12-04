namespace DhanJagrati.Domain.Common;

/// <summary>Business-rule failure that should reach the client as a 400/409 with a readable message.</summary>
public sealed class DomainException(string message, int statusCode = 400) : Exception(message)
{
    public int StatusCode { get; } = statusCode;
}
