using Application.Models.Authentication.External;

namespace Application.Interfaces.Authentication;

public interface IExternalAuthenticationService
{
    Task<ExternalLoginResult> CompleteLoginAsync(
        string? remoteError, CancellationToken cancellationToken = default);
    Task<ExternalLoginResult> CompleteProfileAsync(
        string firstName,
        string lastName,
        CancellationToken cancellationToken = default);
}
