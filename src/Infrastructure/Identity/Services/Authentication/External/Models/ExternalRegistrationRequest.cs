namespace Infrastructure.Identity.Services.Authentication.External.Models;

public sealed record ExternalRegistrationRequest(
    Guid? ExistingUserId,
    string Provider,
    string ProviderKey,
    string Email,
    string FirstName,
    string LastName,
    string OrganizationName,
    string Document);
