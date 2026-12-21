using System.Security.Claims;
using Infrastructure.Identity.Models;
using Microsoft.AspNetCore;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using OpenIddict.Abstractions;
using OpenIddict.Server.AspNetCore;

namespace Enterprise_CRM_Back.Controllers;

[ApiController]
public class AuthorizationController(IConfiguration configuration, SignInManager<ApplicationUser> signInManager) : ControllerBase
{
    [AllowAnonymous]
    [HttpGet("~/connect/authorize")]
    public async Task<IActionResult> Authorize()
    {
        var request = HttpContext.GetOpenIddictServerRequest()
            ?? throw new InvalidOperationException(
                "The OpenID Connect request cannot be retrieved.");

        if (User.Identity?.IsAuthenticated != true)
        {
            var frontendUrl = configuration["Frontend:BaseUrl"];

            if (!Uri.TryCreate(frontendUrl, UriKind.Absolute, out var frontendUri) ||
                (frontendUri.Scheme != Uri.UriSchemeHttp &&
                 frontendUri.Scheme != Uri.UriSchemeHttps))
            {
                throw new InvalidOperationException(
                    "Frontend:BaseUrl must be a valid HTTP or HTTPS URL.");
            }

            var returnUrl =
                $"{Request.PathBase}{Request.Path}{Request.QueryString}";

            var loginUrl = Microsoft.AspNetCore.WebUtilities.QueryHelpers.AddQueryString(
                $"{frontendUrl.TrimEnd('/')}/login",
                "returnUrl",
                returnUrl);

            return Redirect(loginUrl);
        }

        var user = await signInManager.UserManager.GetUserAsync(User);

        if (user is null)
        {
            return Forbid(OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
        }

        var principal = await signInManager.CreateUserPrincipalAsync(user);

        principal.SetClaim(
            OpenIddictConstants.Claims.Subject,
            await signInManager.UserManager.GetUserIdAsync(user));

        principal.SetClaim(
            OpenIddictConstants.Claims.Name,
            await signInManager.UserManager.GetUserNameAsync(user));

        var email = await signInManager.UserManager.GetEmailAsync(user);

        if (!string.IsNullOrWhiteSpace(email))
        {
            principal.SetClaim(
                OpenIddictConstants.Claims.Email,
                email);
        }

        principal.SetScopes(request.GetScopes());

        if (principal.HasScope("crm_api"))
        {
            principal.SetResources("crm_api");
        }

        principal.SetDestinations(claim => claim.Type switch
        {
            OpenIddictConstants.Claims.Subject =>
            [
                OpenIddictConstants.Destinations.AccessToken,
        OpenIddictConstants.Destinations.IdentityToken
            ],

            OpenIddictConstants.Claims.Name when principal.HasScope(
                OpenIddictConstants.Scopes.Profile) =>
            [
                OpenIddictConstants.Destinations.AccessToken,
        OpenIddictConstants.Destinations.IdentityToken
            ],

            OpenIddictConstants.Claims.Email when principal.HasScope(
                OpenIddictConstants.Scopes.Email) =>
            [
                OpenIddictConstants.Destinations.AccessToken,
        OpenIddictConstants.Destinations.IdentityToken
            ],

            _ => []
        });

        return SignIn(
            principal,
            OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
    }

    [AllowAnonymous]
    [HttpGet("~/connect/logout")]
    public IActionResult Logout()
    {
        _ = HttpContext.GetOpenIddictServerRequest()
            ?? throw new InvalidOperationException(
                "The OpenID Connect request cannot be retrieved.");

        var frontendUrl = configuration["Frontend:BaseUrl"];

        if (!Uri.TryCreate(frontendUrl, UriKind.Absolute, out var frontendUri) ||
            (frontendUri.Scheme != Uri.UriSchemeHttp &&
             frontendUri.Scheme != Uri.UriSchemeHttps))
        {
            throw new InvalidOperationException(
                "Frontend:BaseUrl must be a valid HTTP or HTTPS URL.");
        }

        var returnUrl =
            $"{Request.PathBase}{Request.Path}{Request.QueryString}";

        var logoutUrl = Microsoft.AspNetCore.WebUtilities.QueryHelpers.AddQueryString(
            $"{frontendUrl.TrimEnd('/')}/logout",
            "returnUrl",
            returnUrl);

        return Redirect(logoutUrl);
    }

    [AllowAnonymous]
    [ActionName(nameof(Logout))]
    [HttpPost("~/connect/logout")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> LogoutPost()
    {
        _ = HttpContext.GetOpenIddictServerRequest()
            ?? throw new InvalidOperationException(
                "The OpenID Connect request cannot be retrieved.");

        await signInManager.SignOutAsync();

        return SignOut(
            OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
    }
}
