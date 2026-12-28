using Domain.Constants;
using Infrastructure.Authorization.Policies;

namespace UnitTests.Infrastructure.Authorization.Policies;

public sealed class OrganizationRoleGrantPolicyTests
{
    [Theory]
    [InlineData(OrganizationRoleCodes.Owner)]
    [InlineData(OrganizationRoleCodes.Admin)]
    [InlineData(OrganizationRoleCodes.Manager)]
    [InlineData(OrganizationRoleCodes.Sales)]
    [InlineData(OrganizationRoleCodes.Viewer)]
    [InlineData("UNKNOWN_ROLE")]
    public void CanGrant_WhenGrantorIsOwner_AllowsAnyRequestedRole(string requestedRole)
    {
        Assert.True(OrganizationRoleGrantPolicy.CanGrant(OrganizationRoleCodes.Owner, requestedRole));
    }

    [Theory]
    [InlineData(OrganizationRoleCodes.Manager, true)]
    [InlineData(OrganizationRoleCodes.Sales, true)]
    [InlineData(OrganizationRoleCodes.Viewer, true)]
    [InlineData(OrganizationRoleCodes.Owner, false)]
    [InlineData(OrganizationRoleCodes.Admin, false)]
    [InlineData("UNKNOWN_ROLE", false)]
    [InlineData("", false)]
    public void CanGrant_WhenGrantorIsAdmin_AllowsOnlyManagerAndBelow(string requestedRole, bool expected)
    {
        Assert.Equal(expected, OrganizationRoleGrantPolicy.CanGrant(OrganizationRoleCodes.Admin, requestedRole));
    }

    [Theory]
    [InlineData(OrganizationRoleCodes.Sales, true)]
    [InlineData(OrganizationRoleCodes.Viewer, true)]
    [InlineData(OrganizationRoleCodes.Owner, false)]
    [InlineData(OrganizationRoleCodes.Admin, false)]
    [InlineData(OrganizationRoleCodes.Manager, false)]
    [InlineData("UNKNOWN_ROLE", false)]
    public void CanGrant_WhenGrantorIsManager_AllowsOnlySalesAndViewer(string requestedRole, bool expected)
    {
        Assert.Equal(expected, OrganizationRoleGrantPolicy.CanGrant(OrganizationRoleCodes.Manager, requestedRole));
    }

    [Theory]
    [InlineData(OrganizationRoleCodes.Sales)]
    [InlineData(OrganizationRoleCodes.Viewer)]
    [InlineData("UNKNOWN_ROLE")]
    [InlineData("")]
    public void CanGrant_WhenGrantorIsSalesViewerOrUnknown_DeniesEveryRequestedRole(string grantorRole)
    {
        Assert.False(OrganizationRoleGrantPolicy.CanGrant(grantorRole, OrganizationRoleCodes.Sales));
        Assert.False(OrganizationRoleGrantPolicy.CanGrant(grantorRole, OrganizationRoleCodes.Viewer));
        Assert.False(OrganizationRoleGrantPolicy.CanGrant(grantorRole, OrganizationRoleCodes.Owner));
    }

    [Fact]
    public void CanGrant_IsCaseSensitiveOnRoleCodes()
    {
        Assert.False(OrganizationRoleGrantPolicy.CanGrant("owner", OrganizationRoleCodes.Sales));
        Assert.False(OrganizationRoleGrantPolicy.CanGrant(OrganizationRoleCodes.Admin, "manager"));
    }
}
