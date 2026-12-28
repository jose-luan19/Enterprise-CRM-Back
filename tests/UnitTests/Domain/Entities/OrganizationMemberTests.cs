using Domain.Entities;
using Domain.Enums;

namespace UnitTests.Domain.Entities;

public sealed class OrganizationMemberTests
{
    [Fact]
    public void Status_ChangesPreserveRelationship()
    {
        var member = new OrganizationMember();

        member.Activate();
        Assert.Equal(MembershipStatusEnum.Active, member.Status);

        member.Suspend();
        Assert.Equal(MembershipStatusEnum.Suspended, member.Status);

        member.Remove();
        Assert.Equal(MembershipStatusEnum.Removed, member.Status);
    }
}
