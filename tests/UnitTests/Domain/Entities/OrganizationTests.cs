using Domain.Entities;
using Domain.Enums;

namespace UnitTests.Domain.Entities;

public sealed class OrganizationTests
{
    [Fact]
    public void Status_DistinguishesSuspensionAndClosure()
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
}
