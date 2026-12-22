using Application.Models.Authentication;
using MediatR;

namespace Application.Features.Authentication.ExternalLogin.Commands;

public sealed record ExternalLoginCommand(string? RemoteError) : IRequest<ExternalLoginResultDTO>;

