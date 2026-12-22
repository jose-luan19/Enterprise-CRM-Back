
using Application.Exceptions;
using Application.Interfaces.Repositories;
using Application.Interfaces.Services;
using Domain.Entities;
using Domain.Enums;
using TaskThread = System.Threading.Tasks.Task;


namespace Infrastructure.Identity.Services.Authentication;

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
        var normalizedDocument = document.Trim();

        var documentExists = await organizationRepository.ExistsAsync(
            x => x.Document == normalizedDocument,
            cancellationToken);

        if (documentExists)
        {
            throw new BusinessConflictException(
                "An organization with this document already exists.");
        }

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
