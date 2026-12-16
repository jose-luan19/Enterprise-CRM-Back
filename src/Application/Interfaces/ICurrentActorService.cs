using Domain.Enums;

namespace Application.Interfaces;

public sealed record OperationActor
{
    public OperationActor(AuditActorType type, Guid? userId)
    {
        if (type == AuditActorType.User && (!userId.HasValue || userId == Guid.Empty))
        {
            throw new ArgumentException("A user actor must have a valid user ID.", nameof(userId));
        }

        if (type == AuditActorType.System && userId.HasValue)
        {
            throw new ArgumentException("A system actor cannot have a user ID.", nameof(userId));
        }

        Type = type;
        UserId = userId;
    }

    public AuditActorType Type { get; }
    public Guid? UserId { get; }
}

public interface ICurrentActorService
{
    OperationActor GetRequiredActor();
    IDisposable UseSystemActor();
}
