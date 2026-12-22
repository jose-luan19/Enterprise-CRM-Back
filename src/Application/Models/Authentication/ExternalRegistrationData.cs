namespace Application.Models.Authentication;

public sealed record ExternalRegistrationData(
    string OrganizationName,
    string Document);
