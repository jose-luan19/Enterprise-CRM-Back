using Domain.Entities;
using MediatR;

namespace Application.Features.OrganizationMembers.Commands.JoinOrganization;

public sealed record JoinOrganizationCommand(Guid OrganizationId, Guid UserId)
    : IRequest<OrganizationMember>;
