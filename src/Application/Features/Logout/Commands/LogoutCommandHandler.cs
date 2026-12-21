using Application.Interfaces.Services;
using MediatR;

namespace Application.Features.Logout.Commands;

public sealed class LogoutCommandHandler(IAuthenticationService authenticationService) : IRequestHandler<LogoutCommand>
{
    public async Task Handle(LogoutCommand request, CancellationToken cancellationToken)
    {
        await authenticationService.SignOutAsync();
    }
}
