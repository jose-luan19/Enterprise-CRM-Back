using Application.Interfaces.Services;
using Application.Models.Authentication;
using MediatR;

namespace Application.Features.Authentication.ExternalLogin.Commands;

public sealed class ExternalLoginCommandHandler(IExternalAuthenticationService externalAuthenticationService) : IRequestHandler<ExternalLoginCommand, ExternalLoginResultDTO>
{
    public async Task<ExternalLoginResultDTO> Handle(ExternalLoginCommand request, CancellationToken cancellationToken)
    {
        return await externalAuthenticationService.CompleteLoginAsync(
           request.RemoteError, cancellationToken);
    }
}
