
using Application.Exceptions;
using Application.Interfaces.Organizations;
using Application.Interfaces.Repositories;
using Domain.Entities;
using Domain.Enums;
using TaskThread = System.Threading.Tasks.Task;


namespace Infrastructure.Identity.Services.Authentication.Registration;

public sealed class RegistrationCompletionService(
    IBaseRepository<Organization> organizationRepository,
    IBaseRepository<OrganizationMember> organizationMemberRepository)
    : IRegistrationCompletionService
{
    public async TaskThread CompleteAsync(
        Guid userId,
        string organizationName,
        string document,
        CancellationToken cancellationToken = default)
    {
        var alreadyOwnsOrganization = await organizationMemberRepository.ExistsAsync(
            x => x.UserId == userId &&
                 x.OrganizationRoleId == OrganizationRoleTypeEnum.Owner &&
                 x.Status != MembershipStatusEnum.Removed,
            cancellationToken);

        if (alreadyOwnsOrganization)
            throw new BusinessConflictException(
                 "organization_already_owned",
                 "The user already owns an organization.");

        var normalizedDocument = document.Trim();

        var documentExists = await organizationRepository.ExistsAsync(
            x => x.Document == normalizedDocument,
            cancellationToken);

        if (documentExists)
            throw new BusinessConflictException(
                "organization_document_already_exists",
                "An organization with this document already exists.");

        var organization = new Organization(
            organizationName,
            normalizedDocument,
            slug: null);

        await organizationRepository.AddAsync(
            organization,
            cancellationToken);

        var organizationMember = new OrganizationMember(
            organization.Id,
            userId,
            OrganizationRoleTypeEnum.Owner,
            DateTime.UtcNow);

        await organizationMemberRepository.AddAsync(
            organizationMember,
            cancellationToken);
    }
}
