using MediatR;

namespace Application.Features.Authentication.ConfirmEmail.Commands;

public sealed record ConfirmEmailCommand : IRequest;
