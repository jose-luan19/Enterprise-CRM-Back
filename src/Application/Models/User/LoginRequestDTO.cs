namespace Application.Models.User;

public sealed record LoginRequestDTO(string Email, string Password)
{
}
