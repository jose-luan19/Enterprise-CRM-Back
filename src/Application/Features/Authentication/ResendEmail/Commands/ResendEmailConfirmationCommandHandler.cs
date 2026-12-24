using Application.Interfaces.Authentication;
using MediatR;

namespace Application.Features.Authentication.ResendEmail.Commands;

public sealed class ResendEmailConfirmationCommandHandler(IEmailConfirmationService emailConfirmationService) : IRequestHandler<ResendEmailConfirmationCommand>
{
    public async Task Handle(ResendEmailConfirmationCommand request, CancellationToken cancellationToken)
    {
        await emailConfirmationService.ResendConfirmationAsync(request.Email, cancellationToken);
    }
}
