namespace Application.Interfaces.Services;

public interface IRegistrationCompletionService
{
    Task CompleteAsync(
        Guid userId,
        string organizationName,
        string document,
        CancellationToken cancellationToken = default);
}
