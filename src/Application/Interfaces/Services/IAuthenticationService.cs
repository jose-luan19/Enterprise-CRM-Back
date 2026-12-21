namespace Application.Interfaces.Services;

public interface IAuthenticationService
{
    Task<bool> SignInAsync(
       string email,
       string password);

    Task SignOutAsync();
}
