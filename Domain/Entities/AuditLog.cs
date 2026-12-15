using Domain.Entities.AbstractEntities;

namespace Domain.Entities
{
    public class AuditLog : BaseEntity
    {
        public required Guid OrganizationId { get; set; }
        public virtual Organization Organization { get; set; } = null!;
        public required Guid UserId { get; set; }
        public virtual ApplicationUser User { get; set; } = null!;
        public required string EntityName { get; set; }
        public required Guid EntityId { get; set; }
        public required string Action { get; set; }
        public string? OldValues { get; set; }
        public string? NewValues { get; set; }
    }
}
