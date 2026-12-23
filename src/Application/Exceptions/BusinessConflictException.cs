namespace Application.Exceptions;

public sealed class BusinessConflictException : InvalidOperationException
{
    public string Code { get; }

    public BusinessConflictException(string message)
        : this("business_conflict", message)
    {
    }

    public BusinessConflictException(string code, string message)
        : base(message)
    {
        Code = code;
    }
}
