namespace Application.Models.Authentication.External;

public sealed record PendingExternalAccountLink(
    string Provider,
    string ProviderKey,
    string Email);
