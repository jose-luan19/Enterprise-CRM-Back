namespace Application.Models.Organizations;

public sealed record InvitationAcceptanceResult(
    Guid UserId,
    Guid OrganizationId,
    bool UserCreated);
