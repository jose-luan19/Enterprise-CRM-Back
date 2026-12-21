using Domain.Enums;

namespace Application.Models.User;

public sealed record OperationActorDTO
{
    public OperationActorDTO(AuditActorTypesEnum type, Guid? userId)
    {
        if (type == AuditActorTypesEnum.User && (!userId.HasValue || userId == Guid.Empty))
            throw new ArgumentException("A user actor must have a valid user ID.", nameof(userId));

        if (type == AuditActorTypesEnum.System && userId.HasValue)
            throw new ArgumentException("A system actor cannot have a user ID.", nameof(userId));

        Type = type;
        UserId = userId;
    }

    public AuditActorTypesEnum Type { get; }
    public Guid? UserId { get; }
}
