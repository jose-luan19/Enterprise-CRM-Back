using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Json.Serialization;
using Application.Interfaces.Services;
using Application.Models.Authentication;
using Infrastructure.Identity.Models;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;

namespace Infrastructure.Identity.Services.Authentication;

public sealed class ExternalAuthenticationService(
    SignInManager<ApplicationUser> signInManager,
    UserManager<ApplicationUser> userManager,
    IHttpClientFactory httpClientFactory,
    IHttpContextAccessor httpContextAccessor) : IExternalAuthenticationService
{
    private const string GoogleProvider = "Google";
    private const string GitHubProvider = "GitHub";

    public async Task<ExternalLoginResultDTO> CompleteLoginAsync(string? remoteError)
    {
        if (!string.IsNullOrWhiteSpace(remoteError))
        {
            await ClearExternalCookieAsync();

            return Failure("external_provider_error");
        }

        var externalInfo =
            await signInManager.GetExternalLoginInfoAsync();

        if (externalInfo is null)
        {
            await ClearExternalCookieAsync();

            return Failure("external_login_information_unavailable");
        }

        var returnUrl = GetReturnUrl(externalInfo);

        if (!IsSupportedProvider(externalInfo.LoginProvider))
        {
            await ClearExternalCookieAsync();

            return Failure("unsupported_provider");
        }

        // 1. Tenta autenticar uma conta já vinculada.
        var signInResult = await signInManager.ExternalLoginSignInAsync(
            externalInfo.LoginProvider,
            externalInfo.ProviderKey,
            isPersistent: false,
            bypassTwoFactor: false);

        if (signInResult.Succeeded)
        {
            await ClearExternalCookieAsync();

            return Success(returnUrl);
        }

        if (signInResult.IsLockedOut)
        {
            await ClearExternalCookieAsync();

            return Failure("account_locked");
        }

        if (signInResult.RequiresTwoFactor)
        {
            await ClearExternalCookieAsync();

            return Failure("two_factor_required");
        }

        if (signInResult.IsNotAllowed)
        {
            await ClearExternalCookieAsync();

            return Failure("account_not_allowed");
        }

        // 2. Recupera um e-mail comprovadamente verificado.
        var email = await GetVerifiedEmailAsync(externalInfo);

        if (string.IsNullOrWhiteSpace(email))
        {
            await ClearExternalCookieAsync();

            return Failure("verified_email_required");
        }

        // 3. Não vincula automaticamente contas pelo e-mail.
        var existingUser = await userManager.FindByEmailAsync(email);

        if (existingUser is not null)
        {
            await ClearExternalCookieAsync();

            return Failure("account_already_exists");
        }

        // 4. Recupera nome e sobrenome.
        var (firstName, lastName) = GetName(externalInfo);

        if (string.IsNullOrWhiteSpace(firstName) ||
            string.IsNullOrWhiteSpace(lastName))
        {
            // Preserva o cookie externo para a etapa de complementação.
            return new ExternalLoginResultDTO(
                Succeeded: false,
                RequiresProfileCompletion: true,
                ReturnUrl: returnUrl,
                Error: null);
        }

        // 5. Cria o usuário.
        var user = new ApplicationUser
        {
            UserName = $"{externalInfo.LoginProvider.ToLowerInvariant()}_{Guid.NewGuid():N}",
            Email = email,
            EmailConfirmed = true,
            FirstName = firstName,
            LastName = lastName
        };

        var createResult = await userManager.CreateAsync(user);

        if (!createResult.Succeeded)
        {
            await ClearExternalCookieAsync();

            return Failure("user_creation_failed");
        }

        // 6. Vincula o provedor ao usuário.
        var addLoginResult = await userManager.AddLoginAsync(
            user,
            externalInfo);

        if (!addLoginResult.Succeeded)
        {
            // Evita deixar uma conta criada sem o login externo.
            await userManager.DeleteAsync(user);

            await ClearExternalCookieAsync();

            return Failure("external_account_link_failed");
        }

        // 7. Estabelece o cookie Identity.
        await signInManager.SignInAsync(
            user,
            isPersistent: false,
            authenticationMethod: externalInfo.LoginProvider);

        await ClearExternalCookieAsync();

        return Success(returnUrl);
    }

    private async Task<string?> GetVerifiedEmailAsync(
        ExternalLoginInfo externalInfo)
    {
        if (externalInfo.LoginProvider == GitHubProvider)
        {
            return await GetGitHubVerifiedEmailAsync(externalInfo);
        }

        var email = externalInfo.Principal.FindFirstValue(
            ClaimTypes.Email);

        var verifiedClaim =
            externalInfo.Principal.FindFirstValue("email_verified");

        return bool.TryParse(verifiedClaim, out var verified) && verified
            ? email
            : null;
    }

    private async Task<string?> GetGitHubVerifiedEmailAsync(
        ExternalLoginInfo externalInfo)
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

        using var response = await client.SendAsync(request);

        if (!response.IsSuccessStatusCode)
            return null;

        var emails = await response.Content
            .ReadFromJsonAsync<List<GitHubEmail>>();

        return emails?
            .Where(email => email.Verified)
            .OrderByDescending(email => email.Primary)
            .Select(email => email.Email)
            .FirstOrDefault();
    }

    private static (string? FirstName, string? LastName) GetName(
        ExternalLoginInfo externalInfo)
    {
        var firstName = externalInfo.Principal.FindFirstValue(
            ClaimTypes.GivenName);

        var lastName = externalInfo.Principal.FindFirstValue(
            ClaimTypes.Surname);

        if (!string.IsNullOrWhiteSpace(firstName) &&
            !string.IsNullOrWhiteSpace(lastName))
        {
            return (firstName.Trim(), lastName.Trim());
        }

        var fullName = externalInfo.Principal.FindFirstValue(
            ClaimTypes.Name);

        if (string.IsNullOrWhiteSpace(fullName))
            return (null, null);

        var parts = fullName.Split(
            ' ',
            2,
            StringSplitOptions.RemoveEmptyEntries |
            StringSplitOptions.TrimEntries);

        return parts.Length == 2
            ? (parts[0], parts[1])
            : (null, null);
    }

    private static string GetReturnUrl(ExternalLoginInfo externalInfo)
    {
        var items = externalInfo.AuthenticationProperties?.Items;

        if (items is not null &&
            items.TryGetValue("returnUrl", out var returnUrl) &&
            !string.IsNullOrWhiteSpace(returnUrl) && IsLocalReturnUrl(returnUrl))
        {
            return returnUrl;
        }

        return "/";
    }

    private async Task ClearExternalCookieAsync()
    {
        var context = httpContextAccessor.HttpContext;

        if (context is not null)
        {
            await context.SignOutAsync(
                IdentityConstants.ExternalScheme);
        }
    }

    private static bool IsSupportedProvider(string provider)
    {
        return provider is GoogleProvider or GitHubProvider;
    }

    private static ExternalLoginResultDTO Success(string returnUrl)
    {
        return new ExternalLoginResultDTO(
            Succeeded: true,
            RequiresProfileCompletion: false,
            ReturnUrl: returnUrl,
            Error: null);
    }

    private static ExternalLoginResultDTO Failure(string error)
    {
        return new ExternalLoginResultDTO(
            Succeeded: false,
            RequiresProfileCompletion: false,
            ReturnUrl: null,
            Error: error);
    }

    private sealed record GitHubEmail(
        [property: JsonPropertyName("email")] string Email,
        [property: JsonPropertyName("primary")] bool Primary,
        [property: JsonPropertyName("verified")] bool Verified);

    private static bool IsLocalReturnUrl(string? returnUrl)
    {
        if (string.IsNullOrWhiteSpace(returnUrl))
            return false;

        return returnUrl[0] == '/' &&
               (returnUrl.Length == 1 ||
                (returnUrl[1] != '/' && returnUrl[1] != '\\'));
    }
}
