using System.Security.Cryptography;
using Application.Exceptions;
using Application.Features.Authentication.ExternalLogin.Commands;
using Application.Interfaces.Store;
using Application.Models.Authentication.External;
using Enterprise_CRM_Back.Controllers.Base;
using Infrastructure.Identity.Models;
using MediatR;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;

namespace Enterprise_CRM_Back.Controllers;

public class ExternalAuthenticationController(
    ISender sender,
    IConfiguration configuration,
    SignInManager<ApplicationUser> signInManager,
    IExternalRegistrationStore registrationStore,
    IDataProtectionProvider dataProtectionProvider) : BaseApiController(sender)
{
    private const string RegistrationIdKey = "registrationId";

    private readonly ITimeLimitedDataProtector _registrationProtector =
        dataProtectionProvider
            .CreateProtector("EnterpriseCRM.ExternalRegistration.v1")
            .ToTimeLimitedDataProtector();

    [AllowAnonymous]
    [HttpGet("callback")]
    public async Task<IActionResult> Callback(
    [FromQuery] ExternalLoginCommand command)
    {
        ExternalLoginResult result;
        var frontendUrl = configuration["Frontend:BaseUrl"];


        try
        {
            result = await Send(command);
        }
        catch (BusinessConflictException)
        {
            await HttpContext.SignOutAsync(IdentityConstants.ExternalScheme);

            var registrationErrorUrl = QueryHelpers.AddQueryString(
                $"{frontendUrl}/register",
                "error",
                "organization_document_already_exists");

            return Redirect(registrationErrorUrl);
        }

        if (!Uri.TryCreate(frontendUrl, UriKind.Absolute, out var frontendUri) ||
            (frontendUri.Scheme != Uri.UriSchemeHttp &&
             frontendUri.Scheme != Uri.UriSchemeHttps))
        {
            throw new InvalidOperationException(
                $"{frontendUrl} must be a valid HTTP or HTTPS URL.");
        }

        frontendUrl = frontendUri.ToString().TrimEnd('/');

        if (!result.Succeeded)
        {
            if (result.RequiresProfileCompletion)
            {
                var completionUrl = QueryHelpers.AddQueryString(
                    $"{frontendUrl}/complete-profile",
                    "returnUrl",
                    result.ReturnUrl ?? "/");

                return Redirect(completionUrl);
            }

            var loginUrl = QueryHelpers.AddQueryString(
                $"{frontendUrl}/login",
                "error",
                result.Error ?? "external_login_failed");

            return Redirect(loginUrl);
        }

        var returnUrl = result.ReturnUrl;

        if (string.IsNullOrWhiteSpace(returnUrl) ||
            returnUrl[0] != '/' ||
            (returnUrl.Length > 1 &&
             (returnUrl[1] == '/' || returnUrl[1] == '\\')))
        {
            returnUrl = "/";
        }

        return Redirect($"{frontendUrl}{returnUrl}");
    }

    [AllowAnonymous]
    [HttpPost("register/{provider}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> StartRegistration(
        string provider,
        [FromBody] ExternalRegistrationData data,
        [FromQuery] string returnUrl = "/",
        CancellationToken cancellationToken = default)
    {
        if (provider is not ("Google" or "GitHub"))
            return BadRequest(new { error = "unsupported_provider" });

        if (!Url.IsLocalUrl(returnUrl))
            return BadRequest(new { error = "invalid_return_url" });

        if (string.IsNullOrWhiteSpace(data.OrganizationName) ||
            data.OrganizationName.Trim().Length > 200 ||
            string.IsNullOrWhiteSpace(data.Document) ||
            data.Document.Trim().Length > 32)
        {
            return BadRequest(new { error = "invalid_registration_data" });
        }

        var registrationId = await registrationStore.CreateAsync(
            new ExternalRegistrationData(
                data.OrganizationName.Trim(),
                data.Document.Trim()),
            cancellationToken);

        var protectedRegistrationId = _registrationProtector.Protect(
            registrationId,
            TimeSpan.FromMinutes(10));

        var authorizationUrl = Url.Action(
            nameof(Login),
            "ExternalAuthentication",
            new
            {
                provider,
                returnUrl,
                registrationToken = protectedRegistrationId
            },
            Request.Scheme);

        if (authorizationUrl is null)
            throw new InvalidOperationException(
                "Unable to generate external authorization URL.");

        return Ok(new
        {
            AuthorizationUrl = authorizationUrl
        });
    }


    [AllowAnonymous]
    [HttpGet("{provider}")]
    public IActionResult Login(string provider, [FromQuery] string returnUrl = "/", [FromQuery] string? registrationToken = null)
    {
        if (provider is not ("Google" or "GitHub"))
            return BadRequest();

        if (!Url.IsLocalUrl(returnUrl))
            return BadRequest();

        var callbackUrl = Url.Action(
            nameof(Callback),
            "ExternalAuthentication",
            values: null,
            protocol: Request.Scheme) ?? throw new InvalidOperationException(
                "Unable to generate external authentication callback URL.");
        var properties =
            signInManager.ConfigureExternalAuthenticationProperties(
                provider,
                callbackUrl);

        properties.Items["returnUrl"] = returnUrl;

        if (!string.IsNullOrWhiteSpace(registrationToken))
        {
            try
            {
                var registrationId = _registrationProtector.Unprotect(
                    registrationToken,
                    out var expiration);

                if (expiration <= DateTimeOffset.UtcNow)
                    return BadRequest();

                properties.Items[RegistrationIdKey] = registrationId;
            }
            catch (CryptographicException)
            {
                return BadRequest();
            }
        }

        return Challenge(properties, provider);
    }
}
