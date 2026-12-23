namespace Application.Interfaces.Organizations;

public interface IRegistrationCompletionService
{
    Task CompleteAsync(
        Guid userId,
        string organizationName,
        string document,
        CancellationToken cancellationToken = default);
}
