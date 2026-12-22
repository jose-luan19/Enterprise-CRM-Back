using Application.Models.Authentication;

namespace Application.Interfaces.Services;

public interface IUserRegistrationService
{
    Task<UserRegistrationResultDTO> CreateUserAsync(
        string firstName,
        string lastName,
        string email,
        string password);
}
