using Application.Interfaces.Authentication;
using MediatR;

namespace Application.Features.Authentication.ConfirmEmail.Commands;

public sealed class ConfirmEmailCommandHandler(IEmailConfirmationService emailConfirmationService) : IRequestHandler<ConfirmEmailCommand>
{
    public Task Handle(
        ConfirmEmailCommand request,
        CancellationToken cancellationToken)
    {
        return emailConfirmationService.ConfirmAsync(
            request.UserId,
            request.Token,
            request.ExternalLinkToken,
            cancellationToken);
    }
}
