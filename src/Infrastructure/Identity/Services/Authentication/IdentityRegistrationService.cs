using Application.Interfaces.Services;
using Application.Models.Authentication;
using Infrastructure.Identity.Models;
using Microsoft.AspNetCore.Identity;

namespace Infrastructure.Identity.Services.Authentication;

public sealed class IdentityRegistrationService(
    UserManager<ApplicationUser> userManager) : IUserRegistrationService
{
    public async Task<UserRegistrationResultDTO> CreateUserAsync(
        string firstName,
        string lastName,
        string email,
        string password)
    {
        var user = new ApplicationUser
        {
            UserName = email,
            Email = email,
            FirstName = firstName.Trim(),
            LastName = lastName.Trim(),
            EmailConfirmed = false
        };

        var result = await userManager.CreateAsync(user, password);

        return new UserRegistrationResultDTO(
            result.Succeeded,
            result.Succeeded ? user.Id : null,
            result.Errors.Select(error => error.Description));
    }
}
