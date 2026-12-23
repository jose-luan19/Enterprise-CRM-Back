using Infrastructure.Identity.Models;
using Infrastructure.Identity.Services.Authentication.External.Exceptions;
using Infrastructure.Identity.Services.Authentication.External.Interfaces;
using Infrastructure.Identity.Services.Authentication.External.Models;
using Microsoft.AspNetCore.Identity;

namespace Infrastructure.Identity.Services.Authentication.External;

public sealed class ExternalUserProvisioningService(UserManager<ApplicationUser> userManager) : IExternalUserProvisioningService
{
    public async Task<Guid> ProvisionAsync(
       ExternalUserProvisioningRequest request,
       CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var user = new ApplicationUser
        {
            UserName = $"{request.Provider.ToLowerInvariant()}_{Guid.NewGuid():N}",
            Email = request.Email,
            EmailConfirmed = true,
            FirstName = request.FirstName,
            LastName = request.LastName
        };

        var createResult = await userManager.CreateAsync(user);

        if (!createResult.Succeeded)
        {
            throw new ExternalUserProvisioningException(
                "user_creation_failed",
                createResult.Errors);
        }

        var addLoginResult = await userManager.AddLoginAsync(
            user,
            new UserLoginInfo(
                request.Provider,
                request.ProviderKey,
                request.Provider));

        if (!addLoginResult.Succeeded)
        {
            throw new ExternalUserProvisioningException(
                "external_account_link_failed",
                addLoginResult.Errors);
        }

        return user.Id;
    }
}
