namespace Application.Models.Authentication.External;

public sealed record ExternalLoginResult(
    bool Succeeded,
    bool RequiresProfileCompletion,
    string? ReturnUrl,
    string? Error);
