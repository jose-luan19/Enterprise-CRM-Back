using MediatR;

namespace Application.Features.Authentication.ResendEmail.Commands;

public sealed record ResendEmailConfirmationCommand(string Email) : IRequest;
