namespace Application.Interfaces.Context;

public interface ICurrentUserContext
{
    Guid? UserId { get; }
    string? Email { get; }
}
