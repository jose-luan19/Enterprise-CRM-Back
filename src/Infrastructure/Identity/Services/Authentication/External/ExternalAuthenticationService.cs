using System.Security.Claims;
using Application.Interfaces.Authentication;
using Application.Interfaces.Store;
using Application.Models.Authentication.External;
using Infrastructure.Identity.Models;
using Infrastructure.Identity.Services.Authentication.External.Interfaces;
using Infrastructure.Identity.Services.Authentication.External.Models;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;

namespace Infrastructure.Identity.Services.Authentication.External;

public sealed class ExternalAuthenticationService(
    SignInManager<ApplicationUser> signInManager,
    UserManager<ApplicationUser> userManager,
    IHttpContextAccessor httpContextAccessor,
    IExternalRegistrationStore registrationStore,
    IExternalProviderEmailService providerEmailService,
    IEmailConfirmationService emailConfirmationService,
    IExternalRegistrationService externalRegistrationService) : IExternalAuthenticationService
{
    private const string GoogleProvider = "Google";
    private const string GitHubProvider = "GitHub";
    private const string RegistrationIdKey = "registrationId";

    public async Task<ExternalLoginResult> CompleteLoginAsync(
        string? remoteError,
        CancellationToken cancellationToken = default)
    {
        if (!string.IsNullOrWhiteSpace(remoteError))
        {
            await ClearExternalCookieAsync();
            return Failure("external_provider_error");
        }

        var externalInfo = await signInManager.GetExternalLoginInfoAsync();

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

        var authenticationProperties = externalInfo.AuthenticationProperties;

        string? registrationId = null;

        authenticationProperties?.Items.TryGetValue(
            RegistrationIdKey,
            out registrationId);

        var existingLoginUser = await userManager.FindByLoginAsync(
            externalInfo.LoginProvider,
            externalInfo.ProviderKey);

        // 1. Tenta autenticar uma conta já vinculada.
        var signInResult = await signInManager.ExternalLoginSignInAsync(
            externalInfo.LoginProvider,
            externalInfo.ProviderKey,
            isPersistent: false,
            bypassTwoFactor: false);

        if (signInResult.Succeeded)
        {
            if (!string.IsNullOrWhiteSpace(registrationId))
            {
                if (existingLoginUser is null)
                {
                    await signInManager.SignOutAsync();
                    await ClearExternalCookieAsync();

                    return Failure("external_login_information_unavailable");
                }

                return await CompleteRegistrationAndSignInAsync(
                    externalInfo,
                    registrationId,
                    existingLoginUser.FirstName,
                    existingLoginUser.LastName,
                    existingLoginUser.Email ?? string.Empty,
                    returnUrl,
                    existingLoginUser,
                    cancellationToken);
            }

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

        // 2. Recupera um e-mail comprovadamente verificado.
        var email = await providerEmailService.GetVerifiedEmailAsync(
            externalInfo,
            cancellationToken);

        if (string.IsNullOrWhiteSpace(email))
        {
            await ClearExternalCookieAsync();
            return Failure("verified_email_required");
        }

        // 3. Contas locais sem e-mail confirmado exigem confirmação antes do vínculo.
        var existingUser = await userManager.FindByEmailAsync(email);

        if (existingUser is not null)
        {
            if (signInResult.IsNotAllowed && existingUser.EmailConfirmed)
            {
                await ClearExternalCookieAsync();
                return Failure("account_not_allowed");
            }

            if (await userManager.IsLockedOutAsync(existingUser))
            {
                await ClearExternalCookieAsync();
                return Failure("account_locked");
            }

            if (await userManager.GetTwoFactorEnabledAsync(existingUser))
            {
                await ClearExternalCookieAsync();
                return Failure("two_factor_required");
            }

            if (!existingUser.EmailConfirmed)
            {
                try
                {
                    await emailConfirmationService.SendExternalAccountLinkConfirmationAsync(
                        existingUser.Id,
                        externalInfo.LoginProvider,
                        externalInfo.ProviderKey,
                        email,
                        cancellationToken);
                }
                finally
                {
                    await ClearExternalCookieAsync();
                }

                return Failure("email_confirmation_required");
            }

            var linkedUser = await userManager.FindByLoginAsync(
                externalInfo.LoginProvider,
                externalInfo.ProviderKey);

            if (linkedUser is not null && linkedUser.Id != existingUser.Id)
            {
                await ClearExternalCookieAsync();
                return Failure("external_account_link_failed");
            }

            if (linkedUser is null)
            {
                var addLoginResult = await userManager.AddLoginAsync(
                    existingUser,
                    new UserLoginInfo(
                        externalInfo.LoginProvider,
                        externalInfo.ProviderKey,
                        externalInfo.LoginProvider));

                if (!addLoginResult.Succeeded)
                {
                    await ClearExternalCookieAsync();
                    return Failure("external_account_link_failed");
                }
            }

            if (!string.IsNullOrWhiteSpace(registrationId))
            {
                var registrationResult = await CompleteRegistrationAndSignInAsync(
                    externalInfo,
                    registrationId,
                    existingUser.FirstName,
                    existingUser.LastName,
                    existingUser.Email ?? email,
                    returnUrl,
                    existingUser,
                    cancellationToken);

                if (!registrationResult.Succeeded)
                    return registrationResult;
            }

            await signInManager.SignInAsync(
                existingUser,
                isPersistent: false,
                authenticationMethod: externalInfo.LoginProvider);
            await ClearExternalCookieAsync();
            return Success(returnUrl);
        }

        if (signInResult.IsNotAllowed)
        {
            await ClearExternalCookieAsync();
            return Failure("account_not_allowed");
        }

        // 4. Cadastro de novos usuários exige um fluxo de registro.
        if (string.IsNullOrWhiteSpace(registrationId))
        {
            await ClearExternalCookieAsync();
            return Failure("registration_required");
        }

        // 5. Recupera nome e sobrenome.
        var (firstName, lastName) = GetName(externalInfo);

        if (string.IsNullOrWhiteSpace(firstName) ||
            string.IsNullOrWhiteSpace(lastName))
        {
            return new ExternalLoginResult(
                Succeeded: false,
                RequiresProfileCompletion: true,
                ReturnUrl: returnUrl,
                Error: null);
        }

        return await CompleteRegistrationAndSignInAsync(
            externalInfo,
            registrationId,
            firstName,
            lastName,
            email,
            returnUrl,
            existingUser: null,
            cancellationToken);
    }

    public async Task<ExternalLoginResult> CompleteProfileAsync(
        string firstName,
        string lastName,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(firstName) ||
            string.IsNullOrWhiteSpace(lastName))
        {
            return Failure("invalid_profile");
        }

        var externalInfo = await signInManager.GetExternalLoginInfoAsync();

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

        var authenticationProperties = externalInfo.AuthenticationProperties;

        if (authenticationProperties is null ||
            !authenticationProperties.Items.TryGetValue(
                RegistrationIdKey,
                out var registrationId) ||
            string.IsNullOrWhiteSpace(registrationId))
        {
            await ClearExternalCookieAsync();
            return Failure("registration_required");
        }

        var email = await providerEmailService.GetVerifiedEmailAsync(
            externalInfo,
            cancellationToken);

        if (string.IsNullOrWhiteSpace(email))
        {
            await ClearExternalCookieAsync();
            return Failure("verified_email_required");
        }

        // Não vincula automaticamente um provedor a uma conta existente.
        var existingUser = await userManager.FindByEmailAsync(email);

        if (existingUser is not null)
        {
            await ClearExternalCookieAsync();
            return Failure("account_already_exists");
        }

        return await CompleteRegistrationAndSignInAsync(
            externalInfo,
            registrationId,
            firstName,
            lastName,
            email,
            returnUrl,
            existingUser: null,
            cancellationToken);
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

    private static ExternalLoginResult Success(string returnUrl)
    {
        return new ExternalLoginResult(
            Succeeded: true,
            RequiresProfileCompletion: false,
            ReturnUrl: returnUrl,
            Error: null);
    }

    private static ExternalLoginResult Failure(string error)
    {
        return new ExternalLoginResult(
            Succeeded: false,
            RequiresProfileCompletion: false,
            ReturnUrl: null,
            Error: error);
    }

    private static bool IsLocalReturnUrl(string? returnUrl)
    {
        if (string.IsNullOrWhiteSpace(returnUrl))
            return false;

        return returnUrl[0] == '/' &&
               (returnUrl.Length == 1 ||
                (returnUrl[1] != '/' && returnUrl[1] != '\\'));
    }

    private async Task<ExternalLoginResult> CompleteRegistrationAndSignInAsync(
        ExternalLoginInfo externalInfo,
        string registrationId,
        string firstName,
        string lastName,
        string email,
        string returnUrl,
        ApplicationUser? existingUser,
        CancellationToken cancellationToken)
    {
        try
        {
            var registrationData = await registrationStore.ConsumeAsync(
            registrationId,
            cancellationToken);

            if (registrationData is null)
            {
                if (existingUser is not null)
                    await signInManager.SignOutAsync();

                await ClearExternalCookieAsync();

                return Failure("registration_expired");
            }

            var registrationResult = await externalRegistrationService.RegisterAsync(
                new ExternalRegistrationRequest(
                    ExistingUserId: existingUser?.Id,
                    Provider: externalInfo.LoginProvider,
                    ProviderKey: externalInfo.ProviderKey,
                    Email: email,
                    FirstName: existingUser?.FirstName ?? firstName,
                    LastName: existingUser?.LastName ?? lastName,
                    OrganizationName: registrationData.OrganizationName,
                    Document: registrationData.Document),
                cancellationToken);

            if (existingUser is null)
            {
                var user = await userManager.FindByIdAsync(
                    registrationResult.UserId.ToString()) ?? throw new InvalidOperationException(
                        "The newly registered user could not be found.");

                await signInManager.SignInAsync(
                    user,
                    isPersistent: false,
                    authenticationMethod: externalInfo.LoginProvider);
            }

            await ClearExternalCookieAsync();

            return Success(returnUrl);
        }
        catch
        {
            if (existingUser is not null)
                await signInManager.SignOutAsync();

            await ClearExternalCookieAsync();

            throw;
        }
    }
       
}
