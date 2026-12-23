using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Json.Serialization;
using Infrastructure.Identity.Services.Authentication.External.Interfaces;
using Microsoft.AspNetCore.Identity;

namespace Infrastructure.Identity.Services.Authentication.External;

public sealed class ExternalProviderEmailService(
    IHttpClientFactory httpClientFactory)
    : IExternalProviderEmailService
{
    private const string GoogleProvider = "Google";
    private const string GitHubProvider = "GitHub";

    public async Task<string?> GetVerifiedEmailAsync(
        ExternalLoginInfo externalInfo,
        CancellationToken cancellationToken = default)
    {
        return externalInfo.LoginProvider switch
        {
            GoogleProvider => GetGoogleVerifiedEmail(externalInfo),
            GitHubProvider => await GetGitHubVerifiedEmailAsync(
                externalInfo,
                cancellationToken),
            _ => null
        };
    }

    private static string? GetGoogleVerifiedEmail(
        ExternalLoginInfo externalInfo)
    {
        var email = externalInfo.Principal.FindFirstValue(
            ClaimTypes.Email);

        var verifiedClaim = externalInfo.Principal.FindFirstValue(
            "email_verified");

        return bool.TryParse(verifiedClaim, out var verified) && verified
            ? email
            : null;
    }

    private async Task<string?> GetGitHubVerifiedEmailAsync(
        ExternalLoginInfo externalInfo,
        CancellationToken cancellationToken)
    {
        var accessToken = externalInfo.AuthenticationTokens?
            .FirstOrDefault(token => token.Name == "access_token")
            ?.Value;

        if (string.IsNullOrWhiteSpace(accessToken))
            return null;

        var client = httpClientFactory.CreateClient("GitHub");

        using var request = new HttpRequestMessage(
            HttpMethod.Get,
            "user/emails");

        request.Headers.Authorization =
            new AuthenticationHeaderValue("Bearer", accessToken);

        request.Headers.Accept.ParseAdd("application/vnd.github+json");
        request.Headers.Add("X-GitHub-Api-Version", "2022-11-28");

        using var response = await client.SendAsync(
            request,
            cancellationToken);

        if (!response.IsSuccessStatusCode)
            return null;

        var emails = await response.Content.ReadFromJsonAsync<List<GitHubEmail>>(
            cancellationToken);

        return emails?
            .Where(email => email.Verified)
            .OrderByDescending(email => email.Primary)
            .Select(email => email.Email)
            .FirstOrDefault();
    }

    private sealed record GitHubEmail(
        [property: JsonPropertyName("email")] string Email,
        [property: JsonPropertyName("primary")] bool Primary,
        [property: JsonPropertyName("verified")] bool Verified);
}
