using Application.Interfaces;
using Application.UseCases;
using Domain.Entities;
using Domain.Enums;

namespace UnitTests;

public class JoinOrganizationMemberUseCaseTests
{
    [Fact]
    public async System.Threading.Tasks.Task FirstJoin_CreatesActiveMemberWithJoinTimestamp()
    {
        var repository = new InMemoryOrganizationMemberRepository();
        var useCase = new JoinOrganizationMemberUseCase(repository);
        var organizationId = Guid.NewGuid();
        var userId = Guid.NewGuid();

        var member = await useCase.ExecuteAsync(organizationId, userId, RolesEnum.Sales);

        Assert.Equal(organizationId, member.OrganizationId);
        Assert.Equal(userId, member.UserId);
        Assert.Equal(RolesEnum.Sales, member.Role);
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
            Guid.NewGuid(), Guid.NewGuid(), RolesEnum.Sales, originalJoinedAt);
        member.Remove();
        repository.Seed(member);
        var useCase = new JoinOrganizationMemberUseCase(repository);

        var rejoined = await useCase.ExecuteAsync(
            member.OrganizationId, member.UserId, RolesEnum.Admin);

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
        var useCase = new JoinOrganizationMemberUseCase(repository);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            useCase.ExecuteAsync(member.OrganizationId, member.UserId, RolesEnum.Sales));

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
        var useCase = new JoinOrganizationMemberUseCase(repository);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            useCase.ExecuteAsync(member.OrganizationId, member.UserId, RolesEnum.Sales));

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
        var useCase = new JoinOrganizationMemberUseCase(repository);

        await useCase.ExecuteAsync(member.OrganizationId, member.UserId, RolesEnum.Sales);

        Assert.Equal(1, repository.Members.Count(existing =>
            existing.OrganizationId == member.OrganizationId && existing.UserId == member.UserId));
        Assert.Equal(0, repository.AddCount);
    }

    private static OrganizationMember CreateMember() => new(
        Guid.NewGuid(), Guid.NewGuid(), RolesEnum.Sales, DateTime.UtcNow);

    private sealed class InMemoryOrganizationMemberRepository : IOrganizationMemberRepository
    {
        private readonly List<OrganizationMember> _members = [];

        public IReadOnlyCollection<OrganizationMember> Members => _members;
        public int AddCount { get; private set; }
        public int SaveCount { get; private set; }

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

        public void Add(OrganizationMember member)
        {
            AddCount++;
            _members.Add(member);
        }

        public System.Threading.Tasks.Task SaveChangesAsync(CancellationToken cancellationToken)
        {
            SaveCount++;
            return System.Threading.Tasks.Task.CompletedTask;
        }
    }
}
