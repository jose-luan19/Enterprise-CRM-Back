using Application.Interfaces;
using Domain.Entities;
using Domain.Enums;

namespace Application.UseCases;

public sealed class JoinOrganizationMemberUseCase
{
    private readonly IOrganizationMemberRepository _memberRepository;

    public JoinOrganizationMemberUseCase(IOrganizationMemberRepository memberRepository)
    {
        _memberRepository = memberRepository;
    }

    public async System.Threading.Tasks.Task<OrganizationMember> ExecuteAsync(
        Guid organizationId,
        Guid userId,
        RolesEnum role,
        CancellationToken cancellationToken = default)
    {
        if (organizationId == Guid.Empty)
        {
            throw new ArgumentException("Organization ID must not be empty.", nameof(organizationId));
        }

        if (userId == Guid.Empty)
        {
            throw new ArgumentException("User ID must not be empty.", nameof(userId));
        }

        var existingMember = await _memberRepository.GetByOrganizationAndUserAsync(
            organizationId,
            userId,
            cancellationToken);

        if (existingMember is null)
        {
            var newMember = new OrganizationMember(
                organizationId,
                userId,
                role,
                DateTime.UtcNow);

            _memberRepository.Add(newMember);
            await _memberRepository.SaveChangesAsync(cancellationToken);
            return newMember;
        }

        switch (existingMember.Status)
        {
            case MembershipStatusEnum.Active:
                throw new InvalidOperationException("The user is already an active member of this organization.");
            case MembershipStatusEnum.Suspended:
                throw new InvalidOperationException("A suspended member cannot rejoin automatically.");
            case MembershipStatusEnum.Removed:
            case MembershipStatusEnum.Pending:
                existingMember.Activate();
                await _memberRepository.SaveChangesAsync(cancellationToken);
                return existingMember;
            default:
                throw new InvalidOperationException(
                    $"Membership status '{existingMember.Status}' cannot join the organization.");
        }
    }
}
