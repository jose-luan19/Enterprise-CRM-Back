using MediatR;

namespace Application.Features.Authentication.ConfirmEmail.Commands;

public sealed record ConfirmEmailCommand(Guid UserId, string Token, string? ExternalLinkToken = null) : IRequest;
