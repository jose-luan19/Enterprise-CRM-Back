namespace Application.Models.Authentication;

public sealed record UserRegistrationResultDTO(
    bool Succeeded,
    Guid? UserId,
    IEnumerable<string> Errors);
