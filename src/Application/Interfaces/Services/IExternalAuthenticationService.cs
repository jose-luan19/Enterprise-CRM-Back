using Application.Models.Authentication;

namespace Application.Interfaces.Services;

public interface IExternalAuthenticationService
{
    Task<ExternalLoginResultDTO> CompleteLoginAsync(
        string? remoteError, CancellationToken cancellationToken = default);
}
