using Domain.Entities.AbstractEntities;
using Domain.Enums;

namespace Domain.Entities
{
    public class OrganizationMember : BaseEntity
    {
        public OrganizationMember()
        {
        }

        public OrganizationMember(Guid organizationId, Guid userId, RolesEnum role, DateTime joinedAtUtc)
        {
            OrganizationId = organizationId;
            UserId = userId;
            Role = role;
            Status = MembershipStatusEnum.Active;
            JoinedAt = joinedAtUtc;
        }

        public Guid OrganizationId { get; private set; }
        public virtual Organization Organization { get; private set; } = null!;
        public Guid UserId { get; private set; }
        public MembershipStatusEnum Status { get; private set; }
        public RolesEnum Role { get; private set; }
        public DateTime? JoinedAt { get; private set; }

        public void Activate()
        {
            JoinedAt ??= DateTime.UtcNow;
            Status = MembershipStatusEnum.Active;
        }

        public void Suspend()
        {
            Status = MembershipStatusEnum.Suspended;
        }

        public void Remove()
        {
            Status = MembershipStatusEnum.Removed;
        }

    }
}
