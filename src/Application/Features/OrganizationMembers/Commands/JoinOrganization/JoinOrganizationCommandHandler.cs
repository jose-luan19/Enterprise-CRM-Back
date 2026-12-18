using Application.Exceptions;
using Application.Interfaces;
using Domain.Entities;
using Domain.Enums;
using MediatR;

namespace Application.Features.OrganizationMembers.Commands.JoinOrganization;

public sealed class JoinOrganizationCommandHandler
    : IRequestHandler<JoinOrganizationCommand, OrganizationMember>
{
    private readonly IOrganizationMemberRepository _memberRepository;

    public JoinOrganizationCommandHandler(IOrganizationMemberRepository memberRepository)
    {
        _memberRepository = memberRepository;
    }

    public async Task<OrganizationMember> Handle(
        JoinOrganizationCommand request,
        CancellationToken cancellationToken)
    {
        if (request.OrganizationId == Guid.Empty)
        {
            throw new ArgumentException("Organization ID must not be empty.", nameof(request.OrganizationId));
        }

        if (request.UserId == Guid.Empty)
        {
            throw new ArgumentException("User ID must not be empty.", nameof(request.UserId));
        }

        var existingMember = await _memberRepository.GetByOrganizationAndUserAsync(
            request.OrganizationId,
            request.UserId,
            cancellationToken);

        if (existingMember is null)
        {
            var newMember = new OrganizationMember(
                request.OrganizationId,
                request.UserId,
                request.Role,
                DateTime.UtcNow);

            if (!await _memberRepository.TryAddAsync(newMember, cancellationToken))
            {
                throw new BusinessConflictException(
                    "The user is already a member of this organization.");
            }

            return newMember;
        }

        switch (existingMember.Status)
        {
            case MembershipStatusEnum.Active:
                throw new BusinessConflictException("The user is already an active member of this organization.");
            case MembershipStatusEnum.Suspended:
                throw new BusinessConflictException("A suspended member cannot rejoin automatically.");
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
