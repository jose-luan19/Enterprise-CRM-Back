using Application.Interfaces.Services;
using Domain.Entities;
using MediatR;

namespace Application.Features.OrganizationMembers.Commands.AcceptOrganizationInvitation;

public sealed class AcceptOrganizationInvitationCommandHandler
    : IRequestHandler<AcceptOrganizationInvitationCommand, OrganizationMember>
{
    private readonly IOrganizationOnboardingService _onboardingService;

    public AcceptOrganizationInvitationCommandHandler(IOrganizationOnboardingService onboardingService)
    {
        _onboardingService = onboardingService;
    }

    public Task<OrganizationMember> Handle(
        AcceptOrganizationInvitationCommand request,
        CancellationToken cancellationToken) =>
        _onboardingService.AcceptInvitationAsync(
            request.Token,
            request.FirstName,
            request.LastName,
            request.Password,
            cancellationToken);
}
