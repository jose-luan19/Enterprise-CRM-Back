namespace Application.Models.Authentication;

public sealed record ExternalLoginResultDTO(
    bool Succeeded,
    bool RequiresProfileCompletion,
    string? ReturnUrl,
    string? Error);
