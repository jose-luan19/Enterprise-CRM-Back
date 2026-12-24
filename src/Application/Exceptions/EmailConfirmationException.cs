namespace Application.Exceptions;

public sealed class EmailConfirmationException(string message, int statusCode) : Exception(message)
{
    public int StatusCode { get; } = statusCode;
}
