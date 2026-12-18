using Application.Exceptions;
using Application.Features.OrganizationMembers.Commands.JoinOrganization;
using Application.Interfaces;
using Domain.Entities;
using Domain.Enums;

namespace UnitTests;

public class JoinOrganizationCommandHandlerTests
{
    [Fact]
    public async System.Threading.Tasks.Task FirstJoin_CreatesActiveMemberWithJoinTimestamp()
    {
        var repository = new InMemoryOrganizationMemberRepository();
        var handler = new JoinOrganizationCommandHandler(repository);
        var organizationId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var role = RolesEnum.Sales;

        var member = await handler.Handle(
            new JoinOrganizationCommand(organizationId, userId, role),
            CancellationToken.None);

        Assert.Equal(organizationId, member.OrganizationId);
        Assert.Equal(userId, member.UserId);
        Assert.Equal(role, member.Role);
        Assert.Equal(MembershipStatusEnum.Active, member.Status);
        Assert.Equal(DateTimeKind.Utc, member.JoinedAt!.Value.Kind);
        Assert.Single(repository.Members);
        Assert.Equal(1, repository.SaveCount);
    }

    [Fact]
    public async System.Threading.Tasks.Task RemovedMember_RejoinsExistingRecord_AndPreservesOriginalJoinedAt()
    {
        var repository = new InMemoryOrganizationMemberRepository();
        var originalJoinedAt = new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var member = new OrganizationMember(
            Guid.NewGuid(), Guid.NewGuid(), RolesEnum.Viewer, originalJoinedAt);
        member.Remove();
        repository.Seed(member);
        var handler = new JoinOrganizationCommandHandler(repository);

        var rejoined = await handler.Handle(
            new JoinOrganizationCommand(member.OrganizationId, member.UserId, RolesEnum.Viewer),
            CancellationToken.None);

        Assert.Same(member, rejoined);
        Assert.Equal(MembershipStatusEnum.Active, rejoined.Status);
        Assert.Equal(originalJoinedAt, rejoined.JoinedAt);
        Assert.Single(repository.Members);
        Assert.Equal(0, repository.AddCount);
        Assert.Equal(1, repository.SaveCount);
    }

    [Fact]
    public async System.Threading.Tasks.Task ActiveMember_CannotJoinAgain()
    {
        var repository = new InMemoryOrganizationMemberRepository();
        var member = CreateMember();
        repository.Seed(member);
        var handler = new JoinOrganizationCommandHandler(repository);

        await Assert.ThrowsAsync<BusinessConflictException>(() =>
            handler.Handle(new JoinOrganizationCommand(member.OrganizationId, member.UserId, RolesEnum.Viewer), CancellationToken.None));

        Assert.Single(repository.Members);
        Assert.Equal(0, repository.AddCount);
        Assert.Equal(0, repository.SaveCount);
    }

    [Fact]
    public async System.Threading.Tasks.Task SuspendedMember_CannotRejoinAutomatically()
    {
        var repository = new InMemoryOrganizationMemberRepository();
        var member = CreateMember();
        member.Suspend();
        repository.Seed(member);
        var handler = new JoinOrganizationCommandHandler(repository);

        await Assert.ThrowsAsync<BusinessConflictException>(() =>
            handler.Handle(new JoinOrganizationCommand(member.OrganizationId, member.UserId, RolesEnum.Viewer), CancellationToken.None));

        Assert.Equal(MembershipStatusEnum.Suspended, member.Status);
        Assert.Equal(0, repository.AddCount);
        Assert.Equal(0, repository.SaveCount);
    }

    [Fact]
    public async System.Threading.Tasks.Task Rejoin_ReusesExistingUniqueOrganizationUserPair()
    {
        var repository = new InMemoryOrganizationMemberRepository();
        var member = CreateMember();
        member.Remove();
        repository.Seed(member);
        var handler = new JoinOrganizationCommandHandler(repository);

        await handler.Handle(
            new JoinOrganizationCommand(member.OrganizationId, member.UserId, RolesEnum.Viewer),
            CancellationToken.None);

        Assert.Equal(1, repository.Members.Count(existing =>
            existing.OrganizationId == member.OrganizationId && existing.UserId == member.UserId));
        Assert.Equal(0, repository.AddCount);
    }

    [Fact]
    public async System.Threading.Tasks.Task DuplicateMembershipInsert_ReturnsBusinessConflict()
    {
        var repository = new InMemoryOrganizationMemberRepository
        {
            RejectNewMembershipAsDuplicate = true
        };
        var handler = new JoinOrganizationCommandHandler(repository);

        await Assert.ThrowsAsync<BusinessConflictException>(() =>
            handler.Handle(
                new JoinOrganizationCommand(Guid.NewGuid(), Guid.NewGuid(), RolesEnum.Viewer),
                CancellationToken.None));

        Assert.Empty(repository.Members);
        Assert.Equal(1, repository.AddCount);
    }

    private static OrganizationMember CreateMember() => new(
        Guid.NewGuid(), Guid.NewGuid(), RolesEnum.Viewer, DateTime.UtcNow);

    private sealed class InMemoryOrganizationMemberRepository : IOrganizationMemberRepository
    {
        private readonly List<OrganizationMember> _members = [];

        public IReadOnlyCollection<OrganizationMember> Members => _members;
        public int AddCount { get; private set; }
        public int SaveCount { get; private set; }
        public bool RejectNewMembershipAsDuplicate { get; init; }

        public void Seed(OrganizationMember member) => _members.Add(member);

        public System.Threading.Tasks.Task<OrganizationMember?> GetByOrganizationAndUserAsync(
            Guid organizationId,
            Guid userId,
            CancellationToken cancellationToken)
        {
            var member = _members.SingleOrDefault(existing =>
                existing.OrganizationId == organizationId && existing.UserId == userId);
            return System.Threading.Tasks.Task.FromResult(member);
        }

        public System.Threading.Tasks.Task<bool> TryAddAsync(
            OrganizationMember member,
            CancellationToken cancellationToken)
        {
            AddCount++;
            if (RejectNewMembershipAsDuplicate)
            {
                SaveCount++;
                return System.Threading.Tasks.Task.FromResult(false);
            }

            _members.Add(member);
            SaveCount++;
            return System.Threading.Tasks.Task.FromResult(true);
        }

        public System.Threading.Tasks.Task SaveChangesAsync(CancellationToken cancellationToken)
        {
            SaveCount++;
            return System.Threading.Tasks.Task.CompletedTask;
        }
    }
}
