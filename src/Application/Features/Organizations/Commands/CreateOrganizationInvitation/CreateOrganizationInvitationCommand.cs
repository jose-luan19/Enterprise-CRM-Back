using Application.Models;
using Domain.Enums;
using MediatR;

namespace Application.Features.Organizations.Commands.CreateOrganizationInvitation;

public sealed record CreateOrganizationInvitationCommand(
    Guid CreatedByUserId,
    Guid OrganizationId,
    OrganizationRoleType OrganizationRoleType,
    string Email,
    DateTime ExpiresAtUtc) : IRequest<OrganizationInvitationTicketDTO>;
