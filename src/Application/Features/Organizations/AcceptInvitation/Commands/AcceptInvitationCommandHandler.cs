using Application.Interfaces.Organizations;
using Application.Models.Organizations;
using MediatR;

namespace Application.Features.Organizations.AcceptInvitation.Commands;

public sealed class AcceptInvitationCommandHandler(
    IOrganizationInvitationAcceptanceService invitationAcceptanceService)
    : IRequestHandler<AcceptInvitationCommand, InvitationAcceptanceResult>
{
    public async Task<InvitationAcceptanceResult> Handle(
        AcceptInvitationCommand request,
        CancellationToken cancellationToken)
    {
        var acceptanceRequest = new InvitationAcceptanceRequest(
            request.Token,
            request.FirstName,
            request.LastName,
            request.Password);

        return await invitationAcceptanceService.AcceptAsync(
            acceptanceRequest,
            cancellationToken);
    }
}
