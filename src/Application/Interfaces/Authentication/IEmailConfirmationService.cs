namespace Application.Interfaces.Authentication;

public interface IEmailConfirmationService
{
    Task SendConfirmationAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    Task SendExternalAccountLinkConfirmationAsync(
        Guid userId,
        string provider,
        string providerKey,
        string email,
        CancellationToken cancellationToken = default);

    Task ConfirmAsync(
        Guid userId,
        string token,
        string? externalLinkToken,
        CancellationToken cancellationToken = default);

    Task ResendConfirmationAsync(string email, CancellationToken cancellationToken = default);
}
