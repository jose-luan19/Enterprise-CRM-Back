using Infrastructure.Identity.Services.Authentication.External.Models;

namespace Infrastructure.Identity.Services.Authentication.External.Interfaces;

public interface IExternalUserProvisioningService
{
    Task<Guid> ProvisionAsync(
        ExternalUserProvisioningRequest request,
        CancellationToken cancellationToken = default);
}
