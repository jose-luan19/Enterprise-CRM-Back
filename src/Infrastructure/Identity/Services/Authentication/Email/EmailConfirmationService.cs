using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using Application.Exceptions;
using Application.Interfaces.Authentication;
using Application.Interfaces.Email;
using Application.Models.Authentication.External;
using Infrastructure.Identity.Models;
using Infrastructure.Options.Email;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;

namespace Infrastructure.Identity.Services.Authentication.Email;

public sealed class EmailConfirmationService(
    UserManager<ApplicationUser> userManager,
    SignInManager<ApplicationUser> signInManager,
    IEmailSender emailSender,
    IConfiguration configuration,
    IOptions<EmailOptions> emailOptions,
    IDataProtectionProvider dataProtectionProvider) : IEmailConfirmationService
{
    private static readonly TimeSpan ExternalLinkLifetime = TimeSpan.FromHours(24);
    private readonly EmailOptions _emailOptions = emailOptions.Value;
    private readonly ITimeLimitedDataProtector _externalLinkProtector = dataProtectionProvider
        .CreateProtector("EnterpriseCRM.ExternalAccountLink.v1")
        .ToTimeLimitedDataProtector();

    public Task SendConfirmationAsync(
        Guid userId,
        CancellationToken cancellationToken = default) =>
        SendConfirmationCoreAsync(userId, null, cancellationToken);

    public Task SendExternalAccountLinkConfirmationAsync(
        Guid userId,
        string provider,
        string providerKey,
        string email,
        CancellationToken cancellationToken = default)
    {
        if (provider is not ("Google" or "GitHub"))
        {
            throw new EmailConfirmationException(
                "The external sign-in provider is not supported.",
                StatusCodes.Status400BadRequest);
        }

        if (string.IsNullOrWhiteSpace(providerKey) || string.IsNullOrWhiteSpace(email))
        {
            throw new EmailConfirmationException(
                "The external account information is invalid.",
                StatusCodes.Status400BadRequest);
        }

        return SendConfirmationCoreAsync(
            userId,
            new PendingExternalAccountLink(provider, providerKey, email),
            cancellationToken);
    }

    public async Task ConfirmAsync(
        Guid userId,
        string token,
        string? externalLinkToken,
        CancellationToken cancellationToken = default)
    {
        var user = await userManager.FindByIdAsync(userId.ToString())
            ?? throw new InvalidOperationException("User not found.");

        var pendingLink = externalLinkToken is null
            ? null
            : UnprotectExternalLink(externalLinkToken);

        if (pendingLink is not null &&
            (pendingLink.UserId != userId ||
             pendingLink.Provider is not ("Google" or "GitHub") ||
             !string.Equals(pendingLink.Email, user.Email, StringComparison.OrdinalIgnoreCase)))
        {
            throw new EmailConfirmationException(
                "The external account confirmation link is invalid.",
                StatusCodes.Status400BadRequest);
        }

        if (!user.EmailConfirmed)
        {
            string decodedToken;
            try
            {
                decodedToken = Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(token));
            }
            catch (FormatException)
            {
                throw new EmailConfirmationException(
                    "Invalid email confirmation token.",
                    StatusCodes.Status400BadRequest);
            }

            var confirmationResult = await userManager.ConfirmEmailAsync(user, decodedToken);
            if (!confirmationResult.Succeeded)
            {
                throw new EmailConfirmationException(
                    "Email confirmation failed. The token may be invalid or expired.",
                    StatusCodes.Status400BadRequest);
            }
        }

        if (pendingLink is null)
        {
            return;
        }

        if (await userManager.IsLockedOutAsync(user))
        {
            throw new EmailConfirmationException(
                "The account is locked and cannot be signed in right now.",
                StatusCodes.Status403Forbidden);
        }

        if (await userManager.GetTwoFactorEnabledAsync(user))
        {
            throw new EmailConfirmationException(
                "The account requires a second verification step that is not available in this flow.",
                StatusCodes.Status403Forbidden);
        }

        var linkedUser = await userManager.FindByLoginAsync(
            pendingLink.Provider,
            pendingLink.ProviderKey);

        if (linkedUser is not null && linkedUser.Id != user.Id)
        {
            throw new EmailConfirmationException(
                "This external account is already linked to another user.",
                StatusCodes.Status409Conflict);
        }

        if (linkedUser is null)
        {
            var linkResult = await userManager.AddLoginAsync(
                user,
                new UserLoginInfo(
                    pendingLink.Provider,
                    pendingLink.ProviderKey,
                    pendingLink.Provider));

            if (!linkResult.Succeeded)
            {
                throw new EmailConfirmationException(
                    "The external account could not be linked. Try signing in with the provider again.",
                    StatusCodes.Status409Conflict);
            }
        }

        await signInManager.SignInAsync(
            user,
            isPersistent: false,
            authenticationMethod: pendingLink.Provider);
    }

    public async Task ResendConfirmationAsync(
        string email,
        CancellationToken cancellationToken = default)
    {
        var user = await userManager.FindByEmailAsync(email);
        if (user is null || user.EmailConfirmed)
        {
            return;
        }

        await SendConfirmationAsync(user.Id, cancellationToken);
    }

    private async Task SendConfirmationCoreAsync(
        Guid userId,
        PendingExternalAccountLink? pendingLink,
        CancellationToken cancellationToken)
    {
        var user = await userManager.FindByIdAsync(userId.ToString())
            ?? throw new EmailConfirmationException("User not found.", StatusCodes.Status404NotFound);

        if (user.EmailConfirmed)
        {
            return;
        }

        var email = await userManager.GetEmailAsync(user)
            ?? throw new InvalidOperationException("User email not found.");

        if (pendingLink is not null &&
            !string.Equals(pendingLink.Email, email, StringComparison.OrdinalIgnoreCase))
        {
            throw new EmailConfirmationException(
                "The external account email does not match the existing account.",
                StatusCodes.Status400BadRequest);
        }

        var token = await userManager.GenerateEmailConfirmationTokenAsync(user);
        var encodedToken = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(token));
        var confirmationUrl = configuration["Authentication:EmailConfirmationUrl"]
            ?? throw new InvalidOperationException("Email confirmation URL is not configured.");

        var query = new Dictionary<string, string?>
        {
            ["userId"] = userId.ToString(),
            ["token"] = encodedToken
        };

        if (pendingLink is not null)
        {
            var payload = JsonSerializer.Serialize(new ProtectedExternalAccountLink(
                userId,
                pendingLink.Email,
                pendingLink.Provider,
                pendingLink.ProviderKey));

            query["externalLinkToken"] = _externalLinkProtector.Protect(
                payload,
                ExternalLinkLifetime);
        }

        var confirmationLink = QueryHelpers.AddQueryString(confirmationUrl, query);
        var applicationName = HtmlEncoder.Default.Encode(_emailOptions.ApplicationName);
        var safeLink = HtmlEncoder.Default.Encode(confirmationLink);
        var content = pendingLink is null
            ? $"<p>We received a request to create an account with {applicationName}.</p>" +
              "<p>Confirm your email address by selecting the button below.</p>"
            : $"<p>A sign-in attempt with {HtmlEncoder.Default.Encode(pendingLink.Provider)} was made for an existing {applicationName} account.</p>" +
              "<p>This account's email address has not been confirmed. Confirm it to link the external sign-in provider to your account.</p>";

        var htmlBody = $"<h2>Confirm your email address</h2>{content}" +
                       $"<p><a href=\"{safeLink}\">Confirm email address</a></p>" +
                       "<p>If you did not request this, you can ignore this message.</p>";

        var subject = pendingLink is null
            ? $"[{_emailOptions.ApplicationName}] Confirm your email address"
            : $"[{_emailOptions.ApplicationName}] Confirm your email to link {pendingLink.Provider}";

        await emailSender.SendAsync(email, subject, htmlBody, cancellationToken);
    }

    private ProtectedExternalAccountLink UnprotectExternalLink(string token)
    {
        try
        {
            var payload = _externalLinkProtector.Unprotect(token, out _);
            return JsonSerializer.Deserialize<ProtectedExternalAccountLink>(payload)
                ?? throw new JsonException("External account link payload is empty.");
        }
        catch (Exception exception) when (
            exception is CryptographicException or JsonException or FormatException)
        {
            throw new EmailConfirmationException(
                "The external account confirmation link is invalid or expired.",
                StatusCodes.Status400BadRequest);
        }
    }

    private sealed record ProtectedExternalAccountLink(
        Guid UserId,
        string Email,
        string Provider,
        string ProviderKey);
}
