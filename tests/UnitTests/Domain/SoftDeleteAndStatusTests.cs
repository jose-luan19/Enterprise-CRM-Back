using Domain.Entities;
using Domain.Enums;

namespace UnitTests.Domain;

public class SoftDeleteAndStatusTests
{
    [Fact]
    public void Customer_SoftDelete_Captures_And_Restores_AuditData()
    {
        var customer = new Customer(
            Guid.NewGuid(), "Acme", "123", "acme@test.com", "555",
            Guid.NewGuid(), CustomerTypesEnum.Company, CustomerStatusEnum.Active);
        var deletedByUserId = Guid.NewGuid();

        customer.SoftDelete(deletedByUserId);

        Assert.True(customer.IsDeleted);
        Assert.Equal(DateTimeKind.Utc, customer.DeletedAt!.Value.Kind);
        Assert.Equal(deletedByUserId, customer.DeletedByUserId);

        customer.Restore();

        Assert.False(customer.IsDeleted);
        Assert.Null(customer.DeletedAt);
        Assert.Null(customer.DeletedByUserId);
    }

    [Fact]
    public void Organization_Status_Distinguishes_Suspension_And_Closure()
    {
        var organization = new Organization("Test Organization", "TEST-001", null);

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
    public void OrganizationInvitation_NormalizesEmail_HashesToken_AndEnforcesSingleUse()
    {
        var acceptedAtUtc = DateTime.UtcNow;
        const string plainTextToken = "one-time-invitation-token";
        var invitation = new OrganizationInvitation(
            Guid.NewGuid(), Guid.NewGuid(), OrganizationRoleTypeEnum.Viewer,
            " user@example.com ", plainTextToken, acceptedAtUtc.AddHours(1));

        Assert.Equal(InvitationStatusEnum.Pending, invitation.Status);
        Assert.Equal("user@example.com", invitation.Email);
        Assert.Equal("USER@EXAMPLE.COM", invitation.NormalizedEmail);
        Assert.NotEqual(plainTextToken, invitation.TokenHash);
        Assert.True(invitation.HasValidToken(plainTextToken, acceptedAtUtc));
        Assert.False(invitation.HasValidToken("different-token", acceptedAtUtc));
        Assert.False(invitation.AcceptedAt.HasValue);

        invitation.Accept(plainTextToken, acceptedAtUtc);

        Assert.Equal(InvitationStatusEnum.Accepted, invitation.Status);
        Assert.Equal(acceptedAtUtc, invitation.AcceptedAt);
        Assert.Throws<InvalidOperationException>(() => invitation.Accept(plainTextToken, acceptedAtUtc.AddSeconds(1)));
    }

    [Fact]
    public void OrganizationInvitation_RejectsExpiredAndRevokedAcceptance()
    {
        var now = DateTime.UtcNow;
        const string expiredToken = "expired-token";
        var expiredInvitation = new OrganizationInvitation(
            Guid.NewGuid(), Guid.NewGuid(), OrganizationRoleTypeEnum.Viewer,
            "expired@example.com", expiredToken, now.AddMinutes(1));
        Assert.Throws<InvalidOperationException>(() => expiredInvitation.Accept(expiredToken, now.AddMinutes(1)));
        expiredInvitation.Expire();
        Assert.Throws<InvalidOperationException>(() => expiredInvitation.Revoke());

        const string revokedToken = "revoked-token";
        var revokedInvitation = new OrganizationInvitation(
            Guid.NewGuid(), Guid.NewGuid(), OrganizationRoleTypeEnum.Viewer,
            "revoked@example.com", revokedToken, now.AddHours(1));
        revokedInvitation.Revoke();
        Assert.Throws<InvalidOperationException>(() => revokedInvitation.Accept(revokedToken, now));
    }
}
