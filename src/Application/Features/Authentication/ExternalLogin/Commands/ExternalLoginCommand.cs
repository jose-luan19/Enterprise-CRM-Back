using Application.Models.Authentication.External;
using MediatR;

namespace Application.Features.Authentication.ExternalLogin.Commands;

public sealed record ExternalLoginCommand(string? RemoteError) : IRequest<ExternalLoginResult>;

