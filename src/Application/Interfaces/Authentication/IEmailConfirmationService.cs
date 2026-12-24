namespace Application.Interfaces.Authentication;

public interface IEmailConfirmationService
{
    Task SendConfirmationAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    Task ConfirmAsync(
        Guid userId,
        string token,
        CancellationToken cancellationToken = default);

    Task ResendConfirmationAsync(string email, CancellationToken cancellationToken = default);
}
