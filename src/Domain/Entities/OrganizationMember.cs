using Domain.Entities.AbstractEntities;
using Domain.Enums;

namespace Domain.Entities;

public class OrganizationMember : BaseEntity
{
    public OrganizationMember()
    {
    }

    public OrganizationMember(
        Guid organizationId,
        Guid userId,
        OrganizationRoleTypeEnum organizationRoleId,
        DateTime joinedAtUtc)
    {
        if (!Enum.IsDefined(organizationRoleId))
        {
            throw new ArgumentOutOfRangeException(nameof(organizationRoleId));
        }

        OrganizationId = organizationId;
        UserId = userId;
        OrganizationRoleId = organizationRoleId;
        Status = MembershipStatusEnum.Active;
        JoinedAt = joinedAtUtc;
    }

    public Guid OrganizationId { get; private set; }
    public virtual Organization Organization { get; private set; } = null!;
    public Guid UserId { get; private set; }
    public OrganizationRoleTypeEnum OrganizationRoleId { get; private set; }
    public virtual OrganizationRole OrganizationRole { get; private set; } = null!;
    public MembershipStatusEnum Status { get; private set; }
    public DateTime? JoinedAt { get; private set; }

    public void Activate()
    {
        JoinedAt ??= DateTime.UtcNow;
        Status = MembershipStatusEnum.Active;
    }

    public void ChangeRole(OrganizationRoleTypeEnum organizationRoleId)
    {
        if (!Enum.IsDefined(organizationRoleId))
        {
            throw new ArgumentOutOfRangeException(nameof(organizationRoleId));
        }

        OrganizationRoleId = organizationRoleId;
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
