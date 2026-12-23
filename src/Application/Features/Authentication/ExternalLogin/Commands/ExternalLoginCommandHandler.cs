using Application.Interfaces.Authentication;
using Application.Models.Authentication.External;
using MediatR;

namespace Application.Features.Authentication.ExternalLogin.Commands;

public sealed class ExternalLoginCommandHandler(IExternalAuthenticationService externalAuthenticationService) : IRequestHandler<ExternalLoginCommand, ExternalLoginResult>
{
    public async Task<ExternalLoginResult> Handle(ExternalLoginCommand request, CancellationToken cancellationToken)
    {
        return await externalAuthenticationService.CompleteLoginAsync(
           request.RemoteError, cancellationToken);
    }
}
