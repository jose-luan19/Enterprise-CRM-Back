using Domain.Entities.AbstractEntities;
using Domain.Enums;

namespace Domain.Entities
{
    public class OrganizationInvitation : BaseEntity
    {
        public Guid OrganizationId { get; private set; }
        public virtual Organization Organization { get; private set; } = null!;
        public Guid CreatedByUserId { get; private set; }
        public RolesEnum Role { get; private set; }
        public string Email { get; private set; } = null!;
        public string TokenHash { get; private set; } = null!;
        public DateTime ExpiresAt { get; private set; }
        public DateTime? AcceptedAt { get; private set; }
        public InvitationStatusEnum Status { get; private set; } = InvitationStatusEnum.Pending;

        public void Accept(DateTime acceptedAtUtc)
        {
            Status = InvitationStatusEnum.Accepted;
            AcceptedAt = acceptedAtUtc;
        }

        public void Expire()
        {
            Status = InvitationStatusEnum.Expired;
        }

        public void Revoke()
        {
            Status = InvitationStatusEnum.Revoked;
        }
    }
}
