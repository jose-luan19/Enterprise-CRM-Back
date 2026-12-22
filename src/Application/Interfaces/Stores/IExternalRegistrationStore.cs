using Application.Models.Authentication;

namespace Application.Interfaces.Store;

public interface IExternalRegistrationStore
{
    Task<string> CreateAsync(
        ExternalRegistrationData data,
        CancellationToken cancellationToken = default);

    Task<ExternalRegistrationData?> ConsumeAsync(
        string registrationId,
        CancellationToken cancellationToken = default);
}
