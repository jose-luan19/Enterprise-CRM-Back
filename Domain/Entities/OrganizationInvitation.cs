using Domain.Entities.AbstractEntities;
using Domain.Enums;

namespace Domain.Entities
{
    public class OrganizationInvitation : BaseEntity
    {
        public required Guid OrganizationId { get; set; }
        public virtual Organization Organization { get; set; } = null!;
        public required Guid CreatedByUserId { get; set; }
        public required RolesEnum Role { get; set; }
        public required string Email { get; set; }
        public required string TokenHash { get; set; }
        public required DateTime ExpiresAt { get; set; }
        public DateTime AcceptedAt { get; set; }
    }
}
