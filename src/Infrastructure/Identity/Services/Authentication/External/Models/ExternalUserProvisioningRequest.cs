namespace Infrastructure.Identity.Services.Authentication.External.Models;

public sealed record ExternalUserProvisioningRequest(
    string Provider,
    string ProviderKey,
    string Email,
    string FirstName,
    string LastName);
