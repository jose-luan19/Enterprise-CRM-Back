using MediatR;

namespace Application.Features.Authentication.Register.Commands;

public sealed record RegisterCommand(
    string FirstName,
    string LastName,
    string Email,
    string Password,
    string OrganizationName,
    string Document) : IRequest;
