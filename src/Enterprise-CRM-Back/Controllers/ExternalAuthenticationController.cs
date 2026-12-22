using Application.Features.Authentication.ExternalLogin.Commands;
using Enterprise_CRM_Back.Controllers.Base;
using Infrastructure.Identity.Models;
using MediatR;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;

namespace Enterprise_CRM_Back.Controllers;

public class ExternalAuthenticationController( ISender sender, IConfiguration configuration, SignInManager<ApplicationUser> signInManager) : BaseApiController(sender)
{
    [AllowAnonymous]
    [HttpGet("callback")]
    public async Task<IActionResult> Callback(
    [FromQuery] ExternalLoginCommand command)
    {
        var result = await Send(command);

        var frontendUrl = configuration["Frontend:BaseUrl"];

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
    [HttpGet("{provider}")]
    public IActionResult Login(string provider, [FromQuery] string returnUrl = "/")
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

        return Challenge(properties, provider);
    }
}
