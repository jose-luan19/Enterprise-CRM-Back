using Microsoft.AspNetCore.Identity;

namespace Infrastructure.Identity.Services.Authentication.External.Interfaces;

public interface IExternalProviderEmailService
{
    Task<string?> GetVerifiedEmailAsync(
        ExternalLoginInfo externalInfo,
        CancellationToken cancellationToken = default);
}
