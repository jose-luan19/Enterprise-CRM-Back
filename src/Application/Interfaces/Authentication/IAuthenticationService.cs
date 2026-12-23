namespace Application.Interfaces.Authentication;

public interface IAuthenticationService
{
    Task<bool> SignInAsync(
       string email,
       string password);

    Task SignOutAsync();
}
