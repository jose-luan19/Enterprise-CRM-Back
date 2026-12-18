using Application.Interfaces;
using Application.Models;
using MediatR;

namespace Application.Features.Organizations.Commands.CreateOrganizationInvitation;

public sealed class CreateOrganizationInvitationCommandHandler
    : IRequestHandler<CreateOrganizationInvitationCommand, OrganizationInvitationTicket>
{
    private readonly IOrganizationOnboardingService _onboardingService;

    public CreateOrganizationInvitationCommandHandler(IOrganizationOnboardingService onboardingService)
    {
        _onboardingService = onboardingService;
    }

    public Task<OrganizationInvitationTicket> Handle(
        CreateOrganizationInvitationCommand request,
        CancellationToken cancellationToken) =>
        _onboardingService.CreateInvitationAsync(
            request.CreatedByUserId,
            request.OrganizationId,
            request.OrganizationRoleType,
            request.Email,
            request.ExpiresAtUtc,
            cancellationToken);
}
