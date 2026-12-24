using System.Text;
using Application.Exceptions;
using Application.Interfaces.Authentication;
using Application.Interfaces.Email;
using Infrastructure.Identity.Models;
using Infrastructure.Options.Email;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;

namespace Infrastructure.Identity.Services.Authentication.Email;

public sealed class EmailConfirmationService(UserManager<ApplicationUser> userManager, IEmailSender emailSender, IConfiguration configuration, IOptions<EmailOptions> emailOptions) : IEmailConfirmationService
{
    private readonly EmailOptions _emailOptions = emailOptions.Value;
    public async Task SendConfirmationAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var user = await userManager.FindByIdAsync(userId.ToString()) ?? throw new EmailConfirmationException("User not found.", StatusCodes.Status404NotFound);

        if (user.EmailConfirmed)
            return;

        var email = await userManager.GetEmailAsync(user) ?? throw new InvalidOperationException("User email not found.");

        var token = await userManager.GenerateEmailConfirmationTokenAsync(user);
        var encodedToken = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(token));

        var confirmationUrl = configuration["Authentication:EmailConfirmationUrl"] ?? throw new InvalidOperationException("Email confirmation URL is not configured.");

        var confirmationLink = QueryHelpers.AddQueryString(confirmationUrl, new Dictionary<string, string?> { ["userId"] = userId.ToString(), ["token"] = encodedToken });

        var htmlBody = $"<h2>Bem-vindo ao {_emailOptions.ApplicationName}!</h2><p>Olá!</p><p>Recebemos seu cadastro no {_emailOptions.ApplicationName}." +
            $"</p><p>Para ativar sua conta, confirme seu endereço de e-mail clicando no botão abaixo:</p><p><a href=\"{confirmationLink}\">" +
            $"Confirmar meu e-mail</a></p><p>Se você não realizou esse cadastro, ignore esta mensagem.</p><hr/><p><small>{_emailOptions.ApplicationName} " +
            $"| Plataforma desenvolvida por Portfólio Luan</small></p>";

        await emailSender.SendAsync(email, $"[{_emailOptions.ApplicationName}] Confirme seu endereço de e-mail", htmlBody, cancellationToken);
    }

    public async Task ConfirmAsync(Guid userId, string token, CancellationToken cancellationToken = default)
    {
        var user = await userManager.FindByIdAsync(userId.ToString()) ?? throw new InvalidOperationException("User not found.");

        if (user.EmailConfirmed)
            return;

        string decodedToken;

        try
        {
            decodedToken = Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(token));
        }
        catch (FormatException)
        {
            throw new EmailConfirmationException("Invalid email confirmation token.", StatusCodes.Status400BadRequest);
        }

        var result = await userManager.ConfirmEmailAsync(user, decodedToken);

        if (!result.Succeeded)
            throw new EmailConfirmationException("Email confirmation failed. The token may be invalid or expired.", StatusCodes.Status400BadRequest);
    }

    public async Task ResendConfirmationAsync(string email, CancellationToken cancellationToken = default)
    {
        var user = await userManager.FindByEmailAsync(email);

        if (user is null || user.EmailConfirmed)
            return;

        await SendConfirmationAsync(user.Id, cancellationToken);
    }
}
