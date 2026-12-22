using MediatR;

namespace Application.Features.Authentication.Login.Commands;

public sealed record LoginCommand(string Email, string Password) : IRequest<bool>;

