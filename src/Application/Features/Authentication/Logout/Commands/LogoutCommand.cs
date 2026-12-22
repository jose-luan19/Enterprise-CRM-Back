using MediatR;

namespace Application.Features.Authentication.Logout.Commands;

public sealed record LogoutCommand : IRequest;
