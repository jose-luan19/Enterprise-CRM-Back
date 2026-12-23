using Application.Models.Organizations;

namespace Application.Interfaces.Organizations;

public interface IOrganizationInvitationAcceptanceService
{
    Task<InvitationAcceptanceResult> AcceptAsync(
        InvitationAcceptanceRequest request,
        CancellationToken cancellationToken = default);
}
