using Domain.Entities;
using Domain.Enums;
using MediatR;

namespace Application.Features.OrganizationMembers.Commands.JoinOrganization;

public sealed record JoinOrganizationCommand(Guid OrganizationId, Guid UserId, RolesEnum Role)
    : IRequest<OrganizationMember>;
