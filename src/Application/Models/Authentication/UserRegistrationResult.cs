namespace Application.Models.Authentication;

public sealed record UserRegistrationResult(
    bool Succeeded,
    Guid? UserId,
    IEnumerable<string> Errors);
