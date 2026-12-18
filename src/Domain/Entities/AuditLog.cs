using Domain.Entities.AbstractEntities;
using Domain.Enums;

namespace Domain.Entities
{
    public class AuditLog : BaseEntity
    {
        public AuditLog(Guid organizationId, Guid? userId, AuditActorTypesEnum actorType,
            string entityName, Guid entityId, string action,
            string? oldValues = null, string? newValues = null, Guid? correlationId = null)
        {
            if (actorType is not AuditActorTypesEnum.User and not AuditActorTypesEnum.System)
            {
                throw new ArgumentOutOfRangeException(nameof(actorType), "Unsupported audit actor type.");
            }

            if (actorType == AuditActorTypesEnum.User && (!userId.HasValue || userId == Guid.Empty))
            {
                throw new ArgumentException("User audit entries require a valid user ID.", nameof(userId));
            }

            if (actorType == AuditActorTypesEnum.System && userId.HasValue)
            {
                throw new ArgumentException("System audit entries cannot have a user ID.", nameof(userId));
            }

            OrganizationId = organizationId;
            UserId = userId;
            ActorType = actorType;
            EntityName = entityName;
            EntityId = entityId;
            Action = action;
            OldValues = oldValues;
            NewValues = newValues;
            CorrelationId = correlationId;
        }

        public Guid OrganizationId { get; private set; }
        public virtual Organization Organization { get; private set; } = null!;
        public Guid? UserId { get; private set; }
        public AuditActorTypesEnum ActorType { get; private set; }
        public string EntityName { get; private set; } = null!;
        public Guid EntityId { get; private set; }
        public string Action { get; private set; } = null!;
        public string? OldValues { get; private set; }
        public string? NewValues { get; private set; }
        public Guid? CorrelationId { get; private set; }
    }
}
