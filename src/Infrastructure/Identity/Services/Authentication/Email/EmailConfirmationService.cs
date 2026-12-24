using Application.Interfaces.Authentication;
using Application.Interfaces.Email;
using Infrastructure.Identity.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Configuration;
using System.Text;

namespace Infrastructure.Identity.Services.Authentication.Email;

public sealed class EmailConfirmationService(UserManager<ApplicationUser> userManager, IEmailSender emailSender, IConfiguration configuration) : IEmailConfirmationService
{
    public async Task SendConfirmationAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var user = await userManager.FindByIdAsync(userId.ToString()) ?? throw new InvalidOperationException("User not found.");

        if (user.EmailConfirmed)
            return;

        var email = await userManager.GetEmailAsync(user) ?? throw new InvalidOperationException("User email not found.");

        var token = await userManager.GenerateEmailConfirmationTokenAsync(user);
        var encodedToken = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(token));

        var confirmationUrl = configuration["Authentication:EmailConfirmationUrl"] ?? throw new InvalidOperationException("Email confirmation URL is not configured.");

        var confirmationLink = QueryHelpers.AddQueryString(confirmationUrl, new Dictionary<string, string?> { ["userId"] = userId.ToString(), ["token"] = encodedToken });

        var htmlBody = $"<p>Olá!</p><p>Para confirmar seu endereço de e-mail, clique no link abaixo:</p><p><a href=\"{confirmationLink}\">Confirmar e-mail</a></p>";

        await emailSender.SendAsync(email, "Confirmação de e-mail", htmlBody, cancellationToken);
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
            throw new InvalidOperationException("Invalid email confirmation token.");
        }

        var result = await userManager.ConfirmEmailAsync(user, decodedToken);

        if (!result.Succeeded)
            throw new InvalidOperationException(string.Join("; ", result.Errors.Select(error => error.Description)));
    }

    public async Task ResendConfirmationAsync(string email, CancellationToken cancellationToken = default)
    {
        var user = await userManager.FindByEmailAsync(email);

        if (user is null || user.EmailConfirmed)
            return;

        await SendConfirmationAsync(user.Id, cancellationToken);
    }
}
