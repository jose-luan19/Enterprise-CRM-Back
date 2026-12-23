namespace Infrastructure.Identity.Services.Authentication.External.Models;

public sealed record ExternalRegistrationResult(
    Guid UserId,
    bool UserCreated);
