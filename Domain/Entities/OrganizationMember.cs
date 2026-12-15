using Domain.Entities.AbstractEntities;
using Domain.Enums;

namespace Domain.Entities
{
    public class OrganizationMember : BaseEntity
    {
        public required Guid OrganizationId { get; set; }
        public virtual Organization Organization { get; set; } = null!;
        public required Guid UserId { get; set; }
        public required MembershipStatusEnum Status { get; set; }
        public required RolesEnum Role { get; set; }
        public DateTime JoinedAt { get; set; }

    }
}
