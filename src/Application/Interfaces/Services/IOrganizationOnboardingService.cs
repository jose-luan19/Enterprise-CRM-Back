using Application.Models;
using Domain.Entities;
using Domain.Enums;

namespace Application.Interfaces.Services;

public interface IOrganizationOnboardingService
{
    Task<Organization> CreateOrganizationAsync(
        Guid ownerUserId,
        string name,
        string document,
        string? slug,
        CancellationToken cancellationToken);

    Task<OrganizationInvitationTicketDTO> CreateInvitationAsync(
        Guid createdByUserId,
        Guid organizationId,
        OrganizationRoleType organizationRoleType,
        string email,
        DateTime expiresAtUtc,
        CancellationToken cancellationToken);

    Task<OrganizationMember> AcceptInvitationAsync(
        string token,
        string? firstName,
        string? lastName,
        string? password,
        CancellationToken cancellationToken);
}
