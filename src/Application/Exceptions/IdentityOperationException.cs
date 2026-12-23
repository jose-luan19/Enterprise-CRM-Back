namespace Application.Exceptions;

public sealed class IdentityOperationException : Exception
{
    public IReadOnlyCollection<string> Errors { get; }

    public IdentityOperationException(IEnumerable<string> errors)
        : base("An Identity operation failed.")
    {
        Errors = [.. errors];
    }
}
