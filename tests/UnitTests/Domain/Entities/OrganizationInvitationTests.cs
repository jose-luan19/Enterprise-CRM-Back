using Domain.Entities;
using Domain.Enums;

namespace UnitTests.Domain.Entities;

public sealed class OrganizationInvitationTests
{
    [Fact]
    public void NormalizesEmail_HashesToken_AndEnforcesSingleUse()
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
    public void RejectsExpiredAndRevokedAcceptance()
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
