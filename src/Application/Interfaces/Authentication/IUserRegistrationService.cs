using Application.Models.Authentication;

namespace Application.Interfaces.Authentication;

public interface IUserRegistrationService
{
    Task<UserRegistrationResult> CreateUserAsync(
        string firstName,
        string lastName,
        string email,
        string password);
}
