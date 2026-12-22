using Application.Features.Authentication.Login.Commands;
using Application.Features.Authentication.Logout.Commands;
using Application.Features.Authentication.Register.Commands;
using Enterprise_CRM_Back.Controllers.Base;
using MediatR;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Enterprise_CRM_Back.Controllers;

public class AuthenticationController(ISender sender, IAntiforgery antiforgery) : BaseApiController(sender)
{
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
}
