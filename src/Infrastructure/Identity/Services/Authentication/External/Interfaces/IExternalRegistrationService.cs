using Infrastructure.Identity.Services.Authentication.External.Models;

namespace Infrastructure.Identity.Services.Authentication.External.Interfaces;

public interface IExternalRegistrationService
{
    Task<ExternalRegistrationResult> RegisterAsync(
        ExternalRegistrationRequest request,
        CancellationToken cancellationToken = default);
}
