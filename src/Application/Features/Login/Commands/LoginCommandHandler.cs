using Application.Interfaces.Services;
using MediatR;

namespace Application.Features.Login.Commands;

public sealed class LoginCommandHandler(IAuthenticationService authenticationService) : IRequestHandler<LoginCommand, bool>
{
    public async Task<bool> Handle(LoginCommand request, CancellationToken cancellationToken)
    {
        return await authenticationService.SignInAsync(
           request.Email,
           request.Password);
    }
}
