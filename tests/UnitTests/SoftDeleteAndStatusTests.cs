using Domain.Entities;
using Domain.Enums;

namespace UnitTests;

public class SoftDeleteAndStatusTests
{
    [Fact]
    public void Customer_SoftDelete_Preserves_IsActive_Separately()
    {
        var customer = new Customer(
            Guid.NewGuid(), "Acme", "123", "acme@test.com", "555",
            Guid.NewGuid(), CustomerTypesEnum.Company, CustomerStatusEnum.Active);

        customer.Deactivate();

        Assert.False(customer.IsActive);
        Assert.False(customer.IsDeleted);

        customer.SoftDelete(DateTime.UtcNow, Guid.NewGuid());

        Assert.True(customer.IsDeleted);
        Assert.False(customer.IsActive);

        customer.Restore();

        Assert.False(customer.IsDeleted);
        Assert.Null(customer.DeletedAt);
        Assert.Null(customer.DeletedByUserId);
        Assert.False(customer.IsActive);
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
