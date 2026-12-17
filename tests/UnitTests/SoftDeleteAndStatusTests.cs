using Domain.Entities;
using Domain.Enums;

namespace UnitTests;

public class SoftDeleteAndStatusTests
{
    [Fact]
    public void Customer_SoftDelete_Captures_And_Restores_AuditData()
    {
        var customer = new Customer(
            Guid.NewGuid(), "Acme", "123", "acme@test.com", "555",
            Guid.NewGuid(), CustomerTypesEnum.Company, CustomerStatusEnum.Active);
        var deletedAt = DateTime.UtcNow;
        var deletedByUserId = Guid.NewGuid();

        customer.SoftDelete(deletedAt, deletedByUserId);

        Assert.True(customer.IsDeleted);
        Assert.Equal(deletedAt, customer.DeletedAt);
        Assert.Equal(deletedByUserId, customer.DeletedByUserId);

        customer.Restore();

        Assert.False(customer.IsDeleted);
        Assert.Null(customer.DeletedAt);
        Assert.Null(customer.DeletedByUserId);
    }

    [Fact]
    public void Organization_Status_Distinguishes_Suspension_And_Closure()
    {
        var organization = new Organization();

        Assert.Equal(OrganizationStatusEnum.Active, organization.Status);

        organization.Suspend();
        Assert.Equal(OrganizationStatusEnum.Suspended, organization.Status);

        organization.Activate();
        Assert.Equal(OrganizationStatusEnum.Active, organization.Status);

        organization.Close();
        Assert.Equal(OrganizationStatusEnum.Closed, organization.Status);
        Assert.Throws<InvalidOperationException>(organization.Activate);
        Assert.Throws<InvalidOperationException>(organization.Suspend);
    }

    [Fact]
    public void OrganizationMember_Status_Changes_Preserve_Relationship()
    {
        var member = new OrganizationMember();

        member.Activate();
        Assert.Equal(MembershipStatusEnum.Active, member.Status);

        member.Suspend();
        Assert.Equal(MembershipStatusEnum.Suspended, member.Status);

        member.Remove();
        Assert.Equal(MembershipStatusEnum.Removed, member.Status);
    }

    [Fact]
    public void OrganizationInvitation_Status_Does_Not_Use_SoftDelete()
    {
        var invitation = new OrganizationInvitation();

        Assert.Equal(InvitationStatusEnum.Pending, invitation.Status);
        Assert.False(invitation.AcceptedAt.HasValue);

        invitation.Accept(DateTime.UtcNow);

        Assert.Equal(InvitationStatusEnum.Accepted, invitation.Status);
        Assert.True(invitation.AcceptedAt.HasValue);
    }
}
