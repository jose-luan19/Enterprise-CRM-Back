using Domain.Entities;
using MediatR;

namespace Application.Features.OrganizationMembers.Commands.AcceptOrganizationInvitation;

public sealed record AcceptOrganizationInvitationCommand(
    string Token,
    string? FirstName,
    string? LastName,
    string? Password) : IRequest<OrganizationMember>;
