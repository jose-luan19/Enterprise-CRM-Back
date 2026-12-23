namespace Application.Models.Organizations;

public sealed record InvitationAcceptanceRequest(
    string Token,
    string? FirstName,
    string? LastName,
    string? Password);
