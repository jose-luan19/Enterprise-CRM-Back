using System.Security.Claims;
using Application.Features.Authentication.ConfirmEmail.Commands;
using Application.Features.Authentication.Login.Commands;
using Application.Features.Authentication.Logout.Commands;
using Application.Features.Authentication.Register.Commands;
using Application.Features.Authentication.ResendEmail.Commands;
using Enterprise_CRM_Back.Controllers.Base;
using MediatR;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Enterprise_CRM_Back.Controllers;

public class AuthenticationController(ISender sender, IAntiforgery antiforgery) : BaseApiController(sender)
{
    [HttpGet("me")]
    public IActionResult GetCurrentUser()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? User.FindFirstValue("sub");

        if (string.IsNullOrWhiteSpace(userId))
        {
            return Unauthorized();
        }

        var roles = User.FindAll(ClaimTypes.Role)
            .Select(claim => claim.Value)
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        return Ok(new
        {
            id = userId,
            email = User.FindFirstValue(ClaimTypes.Email),
            name = User.Identity?.Name,
            roles,
            userType = roles.Contains("PlatformAdmin", StringComparer.Ordinal)
                ? "PlatformAdmin"
                : "Member"
        });
    }

    [AllowAnonymous]
    [HttpGet("antiforgery")]
    public IActionResult GetAntiforgeryToken()
    {
        var tokens = antiforgery.GetAndStoreTokens(HttpContext);

        return Ok(new
        {
            tokens.RequestToken
        });
    }

    [AllowAnonymous]
    [HttpPost("login")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login([FromBody] LoginCommand request)
    {
        var succeeded = await Send(request);
        if (!succeeded)
        {
            return Unauthorized(new
            {
                Message = "Invalid email or password."
            });
        }

        return NoContent();
    }

    [AllowAnonymous]
    [HttpPost("register")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(
    [FromBody] RegisterCommand request)
    {
        await Send(request);

        return NoContent();
    }

    [HttpPost("logout")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await Send(new LogoutCommand());

        return NoContent();
    }

    [AllowAnonymous]
    [HttpPost("confirm-email")]
    public async Task<IActionResult> ConfirmEmail([FromBody] ConfirmEmailCommand command, CancellationToken cancellationToken)
    {
        await Send(command, cancellationToken);
        return NoContent();
    }

    [AllowAnonymous]
    [HttpPost("resend-email-confirmation")]
    public async Task<IActionResult> ResendEmailConfirmation([FromBody] ResendEmailConfirmationCommand command, CancellationToken cancellationToken)
    {
        await Send(command, cancellationToken);
        return NoContent();
    }
}
