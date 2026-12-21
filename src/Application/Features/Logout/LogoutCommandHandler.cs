using Application.Features.Logout.Commands;
using Application.Interfaces.Services;
using MediatR;

namespace Application.Features.Logout;

public sealed class LogoutCommandHandler(IAuthenticationService authenticationService) : IRequestHandler<LogoutCommand>
{
    public async Task Handle(LogoutCommand request, CancellationToken cancellationToken)
    {
        await authenticationService.SignOutAsync();
    }
}
